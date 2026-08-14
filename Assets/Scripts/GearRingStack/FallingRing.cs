using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class FallingRing : MonoBehaviour
{
    public int teethCount = 6;
    public float dutyCycle = 0.5f;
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

    // hoverWorldY: 하강을 멈추고 탭을 기다리며 계속 회전할 목표 높이(현재 타워 꼭대기 바로 위).
    public void Init(int teeth, float duty, float speedDegPerSec, int dir, GearRingMeshBuilder.RingParams ringParams, float hoverWorldY, float descendSeconds)
    {
        teethCount = teeth;
        dutyCycle = duty;
        angularSpeedDegPerSec = speedDegPerSec;
        direction = dir;
        accumulatedRotation = 0f;
        transform.localRotation = Quaternion.identity;

        startY = transform.position.y;
        hoverY = hoverWorldY;
        descendDuration = Mathf.Max(0.01f, descendSeconds);
        descendElapsed = 0f;
        descending = true;

        basePattern = RingSlotUtil.BuildGearPattern(teethCount, dutyCycle);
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
