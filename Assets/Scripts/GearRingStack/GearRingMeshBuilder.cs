using System.Collections.Generic;
using UnityEngine;

// 슬롯 패턴(bool[])의 연속된 "살" 구간마다 도넛 단면의 진짜 쐐기(부채꼴) 지오메트리를 만든다.
// 이웃한 조각과 정점을 공유하도록 이어붙이기 때문에(각진 큐브를 붙이는 방식이 아님)
// 이음매에 삼각형 틈/겹침이 생기지 않고 매끈하게 이어진다.
public static class GearRingMeshBuilder
{
    public struct RingParams
    {
        public float outerRadius;
        public float innerRadius;
        public float height;
    }

    const float MaxSegmentDegrees = 4f;

    struct Run
    {
        public int start;
        public int length;
        public bool wrapsFull;
    }

    public static Mesh BuildMesh(bool[] slotPattern, RingParams p)
    {
        var mesh = new Mesh { name = "GearRingSegment" };
        var runs = FindRuns(slotPattern);
        if (runs.Count == 0) return mesh;

        float degPerSlot = 360f / slotPattern.Length;
        var verts = new List<Vector3>();
        var tris = new List<int>();

        foreach (var run in runs)
        {
            BuildRunGeometry(run, degPerSlot, p, verts, tris);
        }

        mesh.indexFormat = verts.Count > 65000
            ? UnityEngine.Rendering.IndexFormat.UInt32
            : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // 정점 4개(바깥위/바깥아래/안쪽위/안쪽아래)를 각도 분할마다 하나씩 만들고,
    // 이웃 분할과 정점을 공유하며 사각형으로 이어 붙인다 — 진짜 쐐기 형태라 이음매가 없다.
    static void BuildRunGeometry(Run run, float degPerSlot, RingParams p, List<Vector3> verts, List<int> tris)
    {
        float runLengthDeg = run.wrapsFull ? 360f : run.length * degPerSlot;
        int segments = Mathf.Max(run.wrapsFull ? 3 : 1, Mathf.CeilToInt(runLengthDeg / MaxSegmentDegrees));
        float segDeg = runLengthDeg / segments;
        float runStartDeg = run.start * degPerSlot;

        int baseIndex = verts.Count;
        for (int d = 0; d <= segments; d++)
        {
            float angleDeg = runStartDeg + segDeg * d;
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            verts.Add(new Vector3(cos * p.outerRadius, p.height * 0.5f, sin * p.outerRadius));  // 0: outerTop
            verts.Add(new Vector3(cos * p.outerRadius, -p.height * 0.5f, sin * p.outerRadius)); // 1: outerBottom
            verts.Add(new Vector3(cos * p.innerRadius, p.height * 0.5f, sin * p.innerRadius));  // 2: innerTop
            verts.Add(new Vector3(cos * p.innerRadius, -p.height * 0.5f, sin * p.innerRadius)); // 3: innerBottom
        }

        for (int d = 0; d < segments; d++)
        {
            int i0 = baseIndex + d * 4;
            int i1 = baseIndex + (d + 1) * 4;

            AddQuad(tris, i0 + 0, i0 + 1, i1 + 1, i1 + 0); // 바깥벽 (바깥을 향함)
            AddQuad(tris, i0 + 2, i1 + 2, i1 + 3, i0 + 3); // 안쪽벽 (구멍 쪽을 향함, 바깥벽과 반대 와인딩)
            AddQuad(tris, i0 + 0, i1 + 0, i1 + 2, i0 + 2); // 윗면
            AddQuad(tris, i0 + 1, i0 + 3, i1 + 3, i1 + 1); // 아랫면 (윗면과 반대 와인딩)
        }

        if (!run.wrapsFull)
        {
            int s = baseIndex;
            AddQuad(tris, s + 1, s + 0, s + 2, s + 3); // 시작 마감면

            int e = baseIndex + segments * 4;
            AddQuad(tris, e + 0, e + 1, e + 3, e + 2); // 끝 마감면
        }
    }

    static void AddQuad(List<int> tris, int a, int b, int c, int d)
    {
        tris.Add(a); tris.Add(b); tris.Add(c);
        tris.Add(a); tris.Add(c); tris.Add(d);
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
            runs.Add(new Run { start = 0, length = n, wrapsFull = true });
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
                runs.Add(new Run { start = runStart, length = length, wrapsFull = false });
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
