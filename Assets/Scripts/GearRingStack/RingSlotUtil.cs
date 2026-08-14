using UnityEngine;

// 원둘레를 720개 각도 슬롯(0.5도 간격)으로 표현하고 겹침 판정에 필요한 연산을 제공한다.
public static class RingSlotUtil
{
    public const int SlotCount = 720;
    public const float DegreesPerSlot = 360f / SlotCount;

    public static bool[] BuildFullCircle()
    {
        var slots = new bool[SlotCount];
        for (int i = 0; i < SlotCount; i++) slots[i] = true;
        return slots;
    }

    // teethCount개의 이빨을 균등 배치하고, dutyCycle(0~1)로 각 칸에서 이빨이 차지하는 비율을 조절한다.
    public static bool[] BuildGearPattern(int teethCount, float dutyCycle)
    {
        var slots = new bool[SlotCount];
        float cellDeg = 360f / teethCount;
        float toothDeg = cellDeg * Mathf.Clamp01(dutyCycle);
        for (int i = 0; i < SlotCount; i++)
        {
            float posInCell = (i * DegreesPerSlot) % cellDeg;
            slots[i] = posInCell < toothDeg;
        }
        return slots;
    }

    // rotationDegrees는 FallingRing의 transform.Rotate(Vector3.up, delta)에 누적된 각도와 동일한 부호를 사용해야
    // 시각적 회전과 논리적 겹침 패턴이 어긋나지 않는다.
    public static bool[] Rotate(bool[] basePattern, float rotationDegrees)
    {
        int n = basePattern.Length;
        int offset = Mathf.RoundToInt(rotationDegrees / DegreesPerSlot);
        offset = ((offset % n) + n) % n;

        var result = new bool[n];
        for (int k = 0; k < n; k++)
        {
            result[k] = basePattern[(k + offset) % n];
        }
        return result;
    }

    public static bool[] And(bool[] a, bool[] b)
    {
        var result = new bool[a.Length];
        for (int i = 0; i < a.Length; i++) result[i] = a[i] && b[i];
        return result;
    }

    public static int CountFilled(bool[] pattern)
    {
        int count = 0;
        for (int i = 0; i < pattern.Length; i++) if (pattern[i]) count++;
        return count;
    }

    public static bool SequenceEqual(bool[] a, bool[] b)
    {
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }
}
