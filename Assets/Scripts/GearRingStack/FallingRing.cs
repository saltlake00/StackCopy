using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FallingRing : MonoBehaviour
{
    public float angularSpeedDegPerSec = 60f;
    public int direction = 1; // 1 = 시계방향, -1 = 반시계방향

    bool[] basePattern;
    float accumulatedRotation;
    MeshFilter meshFilter;

    float startY;
    float hoverY;
    float descendDuration;
    float descendElapsed;
    bool descending;

    void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
    }

    // localPattern: 이 링의 로컬(회전 0도) 기준 슬롯 패턴 — 이미 현재 타워의 살아남은 영역과
    // 교집합된 패턴이 넘어올 수 있다(TowerManager 참고).
    // hoverWorldY: 하강을 멈추고 탭을 기다리며 계속 회전할 목표 높이(현재 타워 꼭대기 바로 위).
    public void Init(bool[] localPattern, float speedDegPerSec, int dir, GearRingMeshBuilder.RingParams ringParams, float hoverWorldY, float descendSeconds)
    {
        angularSpeedDegPerSec = speedDegPerSec;
        direction = dir;
        accumulatedRotation = 0f;
        transform.localRotation = Quaternion.identity;

        startY = transform.position.y;
        hoverY = hoverWorldY;
        descendDuration = Mathf.Max(0.01f, descendSeconds);
        descendElapsed = 0f;
        descending = true;

        basePattern = localPattern;
        meshFilter.sharedMesh = GearRingMeshBuilder.BuildMesh(basePattern, ringParams);
    }

    void Update()
    {
        float delta = direction * angularSpeedDegPerSec * Time.deltaTime;
        accumulatedRotation = Mathf.Repeat(accumulatedRotation + delta, 360f);
        transform.Rotate(Vector3.up, delta, Space.Self);

        if (descending)
        {
            descendElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(descendElapsed / descendDuration);
            var pos = transform.position;
            pos.y = Mathf.Lerp(startY, hoverY, t);
            transform.position = pos;
            if (t >= 1f) descending = false;
        }
    }

    public bool[] GetWorldPattern()
    {
        return RingSlotUtil.Rotate(basePattern, accumulatedRotation);
    }
}
