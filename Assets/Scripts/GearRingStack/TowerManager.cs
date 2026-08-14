using System;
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

    [Header("References")]
    public GameObject fallingRingPrefab;
    public Transform spawnAnchor;
    public Transform layerParent;
    public Material ringMaterial;

    public int CurrentLayer { get; private set; }

    public event Action<int, JudgementResult> OnLayerPlaced;
    public event Action OnGameOver;

    bool[] currentPattern;
    FallingRing activeRing;
    bool isGameOver;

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

        var go = Instantiate(fallingRingPrefab, spawnAnchor.position, Quaternion.identity, transform);
        activeRing = go.GetComponent<FallingRing>();
        activeRing.Init(teeth, duty, speed, direction, new GearRingMeshBuilder.RingParams
        {
            outerRadius = outerRadius,
            innerRadius = innerRadius,
            height = layerHeight * 0.9f
        });

        if (ringMaterial != null && go.TryGetComponent<MeshRenderer>(out var mr))
        {
            mr.sharedMaterial = ringMaterial;
        }
    }
}
