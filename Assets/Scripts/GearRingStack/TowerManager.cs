using System;
using System.Collections;
using UnityEngine;

public class TowerManager : MonoBehaviour
{
    public enum JudgementResult { Perfect, Good }

    [Header("Ring Geometry")]
    public float outerRadius = 1.2f;
    public float innerRadius = 0.55f;
    public float layerHeight = 0.35f;

    [Header("Difficulty")]
    public float baseAngularSpeed = 60f;
    public float speedIncreasePerLayer = 3f;
    public int baseTeethCount = 6;
    public int teethIncreaseEveryLayers = 15;
    public float dutyCycleStart = 0.6f;
    public float dutyCycleEnd = 0.4f;
    public int dutyCycleRampLayers = 60;

    [Header("Spawn / Descend")]
    public float hoverGap = 0.5f; // 타워 꼭대기 위, 링이 멈춰서 계속 회전하며 탭을 기다리는 여유 높이
    public float spawnDropHeight = 1.2f; // 호버 위치보다 이만큼 더 위에서 하강을 시작 (초반 층에만 적용)
    public float descendDuration = 0.35f; // 초반 층의 하강 시간 (초반 층에만 적용)
    public int roofModeStartLayer = 10; // 이 층수에 도달하면 하강 대기 없이 지붕링 바로 밑에서 즉시 생성
    public float roofRingGap = 0.6f; // 지붕링이 현재 스폰 위치보다 떠 있는 여유 높이

    [Header("References")]
    public GameObject fallingRingPrefab;
    public Transform spawnAnchor;
    public Transform layerParent;
    public Material ringMaterial;
    public Material capMaterial;

    public int CurrentLayer { get; private set; }

    public event Action<int, JudgementResult> OnLayerPlaced;
    public event Action OnGameOver;

    bool[] currentPattern;
    FallingRing activeRing;
    bool isGameOver;
    GameObject roofRingObject;

    void Start()
    {
        currentPattern = RingSlotUtil.BuildFullCircle();
        CurrentLayer = 0;
        SpawnNextRing();
    }

    public void TryDrop()
    {
        if (isGameOver || activeRing == null) return;

        var worldPattern = activeRing.GetWorldPattern();
        var merged = RingSlotUtil.And(currentPattern, worldPattern);

        Destroy(activeRing.gameObject);
        activeRing = null;

        if (RingSlotUtil.CountFilled(merged) <= 0)
        {
            isGameOver = true;
            CapRoof();
            OnGameOver?.Invoke();
            return;
        }

        bool perfect = RingSlotUtil.SequenceEqual(merged, currentPattern);
        currentPattern = merged;
        PlaceLayerMesh(currentPattern, CurrentLayer);

        CurrentLayer++;
        OnLayerPlaced?.Invoke(CurrentLayer, perfect ? JudgementResult.Perfect : JudgementResult.Good);
        SpawnNextRing();
    }

    void PlaceLayerMesh(bool[] pattern, int layerIndex)
    {
        var go = new GameObject($"Layer_{layerIndex}");
        go.transform.SetParent(layerParent, false);
        go.transform.localPosition = new Vector3(0f, layerIndex * layerHeight, 0f);

        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = GearRingMeshBuilder.BuildMesh(pattern, new GearRingMeshBuilder.RingParams
        {
            outerRadius = outerRadius,
            innerRadius = innerRadius,
            height = layerHeight
        });
        mr.sharedMaterial = ringMaterial;
    }

    void SpawnNextRing()
    {
        int direction = (CurrentLayer % 2 == 0) ? 1 : -1;
        float speed = baseAngularSpeed + speedIncreasePerLayer * CurrentLayer;
        int teeth = baseTeethCount + CurrentLayer / teethIncreaseEveryLayers;
        float rampT = dutyCycleRampLayers > 0 ? Mathf.Clamp01((float)CurrentLayer / dutyCycleRampLayers) : 1f;
        float duty = Mathf.Lerp(dutyCycleStart, dutyCycleEnd, rampT);

        float hoverY = CurrentLayer * layerHeight + layerHeight + hoverGap;

        // 층이 쌓일수록 하강 거리/시간을 0에 가깝게 줄여, roofModeStartLayer에 도달하면
        // 대기 없이 지붕링 바로 밑에서 즉시 생성되는 것처럼 느껴지게 한다.
        float t = roofModeStartLayer > 0 ? Mathf.Clamp01((float)CurrentLayer / roofModeStartLayer) : 1f;
        float effectiveDropHeight = Mathf.Lerp(spawnDropHeight, 0f, t);
        float effectiveDescendDuration = Mathf.Lerp(descendDuration, 0.01f, t);

        UpdateRoofRing(hoverY + roofRingGap);

        var spawnPos = new Vector3(spawnAnchor.position.x, hoverY + effectiveDropHeight, spawnAnchor.position.z);

        var go = Instantiate(fallingRingPrefab, spawnPos, Quaternion.identity, transform);
        activeRing = go.GetComponent<FallingRing>();
        activeRing.Init(teeth, duty, speed, direction, new GearRingMeshBuilder.RingParams
        {
            outerRadius = outerRadius,
            innerRadius = innerRadius,
            height = layerHeight * 0.9f
        }, hoverY, effectiveDescendDuration);

        if (ringMaterial != null && go.TryGetComponent<MeshRenderer>(out var mr))
        {
            mr.sharedMaterial = ringMaterial;
        }
    }

    void UpdateRoofRing(float y)
    {
        if (roofRingObject == null)
        {
            roofRingObject = new GameObject("RoofRing");
            roofRingObject.transform.SetParent(transform, false);
            var mf = roofRingObject.AddComponent<MeshFilter>();
            var mr = roofRingObject.AddComponent<MeshRenderer>();
            mf.sharedMesh = GearRingMeshBuilder.BuildMesh(RingSlotUtil.BuildFullCircle(), new GearRingMeshBuilder.RingParams
            {
                outerRadius = outerRadius,
                innerRadius = innerRadius,
                height = layerHeight
            });
            mr.sharedMaterial = capMaterial != null ? capMaterial : ringMaterial;
        }
        roofRingObject.transform.localPosition = new Vector3(0f, y, 0f);
    }

    // 게임오버 시 지붕링을 타워 꼭대기로 내려 앉혀, 바닥과 짝을 이루는 "뚜껑"으로 마무리한다.
    void CapRoof()
    {
        float targetY = CurrentLayer * layerHeight;
        if (roofRingObject == null)
        {
            UpdateRoofRing(targetY);
            return;
        }
        StartCoroutine(CapRoofRoutine(targetY));
    }

    IEnumerator CapRoofRoutine(float targetY)
    {
        const float duration = 0.35f;
        float startY = roofRingObject.transform.localPosition.y;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            var pos = roofRingObject.transform.localPosition;
            pos.y = Mathf.Lerp(startY, targetY, t);
            roofRingObject.transform.localPosition = pos;
            yield return null;
        }
        var finalPos = roofRingObject.transform.localPosition;
        finalPos.y = targetY;
        roofRingObject.transform.localPosition = finalPos;
    }
}
