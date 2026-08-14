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

    void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
    }

    public void Init(int teeth, float duty, float speedDegPerSec, int dir, GearRingMeshBuilder.RingParams ringParams)
    {
        teethCount = teeth;
        dutyCycle = duty;
        angularSpeedDegPerSec = speedDegPerSec;
        direction = dir;
        accumulatedRotation = 0f;
        transform.localRotation = Quaternion.identity;

        basePattern = RingSlotUtil.BuildGearPattern(teethCount, dutyCycle);
        meshFilter.sharedMesh = GearRingMeshBuilder.BuildMesh(basePattern, ringParams);
    }

    void Update()
    {
        float delta = direction * angularSpeedDegPerSec * Time.deltaTime;
        accumulatedRotation = Mathf.Repeat(accumulatedRotation + delta, 360f);
        transform.Rotate(Vector3.up, delta, Space.Self);
    }

    public bool[] GetWorldPattern()
    {
        return RingSlotUtil.Rotate(basePattern, accumulatedRotation);
    }
}
