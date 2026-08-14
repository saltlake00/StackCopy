using System.Collections.Generic;
using UnityEngine;

// 슬롯 패턴(bool[])의 연속된 "살" 구간마다 단위 큐브를 각도에 맞춰 배치/결합해
// 도넛 단면의 톱니 링(혹은 쌓인 층) 메시를 만든다.
public static class GearRingMeshBuilder
{
    public struct RingParams
    {
        public float outerRadius;
        public float innerRadius;
        public float height;
    }

    const float MaxSegmentDegrees = 6f;
    const float SegmentOverlapFactor = 1.06f; // 세그먼트 사이 이음매가 보이지 않도록 살짝 겹침

    struct Run
    {
        public int start;
        public int length;
    }

    public static Mesh BuildMesh(bool[] slotPattern, RingParams p)
    {
        var mesh = new Mesh { name = "GearRingSegment" };
        var runs = FindRuns(slotPattern);
        if (runs.Count == 0) return mesh;

        float degPerSlot = 360f / slotPattern.Length;
        float midRadius = (p.outerRadius + p.innerRadius) * 0.5f;
        float radialThickness = p.outerRadius - p.innerRadius;

        var combines = new List<CombineInstance>();
        foreach (var run in runs)
        {
            float runStartDeg = run.start * degPerSlot;
            float runLengthDeg = run.length * degPerSlot;
            int segmentCount = Mathf.Max(1, Mathf.CeilToInt(runLengthDeg / MaxSegmentDegrees));
            float segDeg = runLengthDeg / segmentCount;

            for (int s = 0; s < segmentCount; s++)
            {
                float centerDeg = runStartDeg + segDeg * (s + 0.5f);
                float rad = centerDeg * Mathf.Deg2Rad;
                var center = new Vector3(Mathf.Cos(rad) * midRadius, 0f, Mathf.Sin(rad) * midRadius);
                // 큐브의 로컬 Z축이 반지름 방향, 로컬 X축이 접선 방향을 향하도록 회전
                var rotation = Quaternion.Euler(0f, 90f - centerDeg, 0f);
                float chordLength = 2f * midRadius * Mathf.Sin(segDeg * Mathf.Deg2Rad * 0.5f) * SegmentOverlapFactor;
                var scale = new Vector3(chordLength, p.height, radialThickness);

                combines.Add(new CombineInstance
                {
                    mesh = UnitCubeMesh.Instance,
                    transform = Matrix4x4.TRS(center, rotation, scale)
                });
            }
        }

        mesh.indexFormat = combines.Count * 24 > 65000
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.CombineMeshes(combines.ToArray(), true, true);
        // 각 조각의 스케일이 축마다 달라서(비균등 스케일) CombineMeshes가 그대로 옮긴 노멀은
        // 실제 면과 어긋나 조명이 밋밋/뿌옇게 보일 수 있다 — 결합된 형태 기준으로 다시 계산한다.
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static List<Run> FindRuns(bool[] pattern)
    {
        int n = pattern.Length;
        var runs = new List<Run>();

        bool allTrue = true;
        for (int i = 0; i < n; i++)
        {
            if (!pattern[i]) { allTrue = false; break; }
        }
        if (allTrue)
        {
            runs.Add(new Run { start = 0, length = n });
            return runs;
        }

        int firstGap = 0;
        for (int i = 0; i < n; i++)
        {
            if (!pattern[i]) { firstGap = i; break; }
        }

        int cursor = (firstGap + 1) % n;
        int scanned = 0;
        while (scanned < n)
        {
            if (pattern[cursor])
            {
                int runStart = cursor;
                int length = 0;
                while (scanned < n && pattern[cursor])
                {
                    length++;
                    cursor = (cursor + 1) % n;
                    scanned++;
                }
                runs.Add(new Run { start = runStart, length = length });
            }
            else
            {
                cursor = (cursor + 1) % n;
                scanned++;
            }
        }
        return runs;
    }
}
