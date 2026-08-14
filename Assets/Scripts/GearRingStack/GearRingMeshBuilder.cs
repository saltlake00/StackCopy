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

    // 면(바깥벽/안쪽벽/윗면/아랫면)마다 독립된 정점 스트립을 따로 만든다. 정점을 공유하면
    // RecalculateNormals가 서로 다른 방향을 향하는 인접 면의 노멀을 평균 내어 섞어버려서
    // 모서리 부근이 얼룩덜룩하게 보인다 — 같은 면 안의 이웃 분할끼리만 정점을 공유해
    // 곡면 이음매는 매끈하게, 면과 면 사이 모서리는 하드 엣지로 유지한다.
    static void BuildRunGeometry(Run run, float degPerSlot, RingParams p, List<Vector3> verts, List<int> tris)
    {
        float runLengthDeg = run.wrapsFull ? 360f : run.length * degPerSlot;
        int segments = Mathf.Max(run.wrapsFull ? 3 : 1, Mathf.CeilToInt(runLengthDeg / MaxSegmentDegrees));
        float segDeg = runLengthDeg / segments;
        float runStartDeg = run.start * degPerSlot;
        int divisions = segments + 1;

        int outerWallBase = AddWallStrip(verts, divisions, runStartDeg, segDeg, p.outerRadius, p.height * 0.5f, -p.height * 0.5f);
        int innerWallBase = AddWallStrip(verts, divisions, runStartDeg, segDeg, p.innerRadius, p.height * 0.5f, -p.height * 0.5f);
        int topBase = AddCapStrip(verts, divisions, runStartDeg, segDeg, p.outerRadius, p.innerRadius, p.height * 0.5f);
        int bottomBase = AddCapStrip(verts, divisions, runStartDeg, segDeg, p.outerRadius, p.innerRadius, -p.height * 0.5f);

        for (int d = 0; d < segments; d++)
        {
            int oi0 = outerWallBase + d * 2;
            int oi1 = outerWallBase + (d + 1) * 2;
            AddQuad(tris, oi0 + 0, oi0 + 1, oi1 + 1, oi1 + 0); // 바깥벽 (바깥을 향함)

            int ii0 = innerWallBase + d * 2;
            int ii1 = innerWallBase + (d + 1) * 2;
            AddQuad(tris, ii0 + 0, ii1 + 0, ii1 + 1, ii0 + 1); // 안쪽벽 (구멍 쪽을 향함, 바깥벽과 반대 와인딩)

            // 버그 수정: 아래 두 AddQuad의 정점 순서가 서로 뒤바뀌어 있어서, 실제로는 윗면이
            // 아래(-Y)를 향하는 노멀로, 아랫면이 위(+Y)를 향하는 노멀로 계산되고 있었다
            // (RecalculateNormals 결과를 직접 확인해서 확정함). 윗면/옆면 셰이딩 구분이
            // 우연히 맞아 보일 때도 있었지만 실제로는 반대로 뒤집혀 있었던 것 — 와인딩을 교체해 수정.
            int ti0 = topBase + d * 2;
            int ti1 = topBase + (d + 1) * 2;
            AddQuad(tris, ti0 + 0, ti0 + 1, ti1 + 1, ti1 + 0); // 윗면 (+Y)

            int bi0 = bottomBase + d * 2;
            int bi1 = bottomBase + (d + 1) * 2;
            AddQuad(tris, bi0 + 0, bi1 + 0, bi1 + 1, bi0 + 1); // 아랫면 (-Y, 윗면과 반대 와인딩)
        }

        if (!run.wrapsFull)
        {
            AddQuad(tris, outerWallBase + 1, outerWallBase + 0, innerWallBase + 0, innerWallBase + 1); // 시작 마감면

            int oe = outerWallBase + (divisions - 1) * 2;
            int ie = innerWallBase + (divisions - 1) * 2;
            AddQuad(tris, oe + 0, oe + 1, ie + 1, ie + 0); // 끝 마감면
        }
    }

    // 옆벽(바깥벽/안쪽벽)용 정점 스트립 — 반지름은 고정, 각 분할마다 위/아래 두 정점.
    static int AddWallStrip(List<Vector3> verts, int divisions, float runStartDeg, float segDeg, float radius, float topY, float bottomY)
    {
        int baseIndex = verts.Count;
        for (int d = 0; d < divisions; d++)
        {
            float angleDeg = runStartDeg + segDeg * d;
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            verts.Add(new Vector3(cos * radius, topY, sin * radius));
            verts.Add(new Vector3(cos * radius, bottomY, sin * radius));
        }
        return baseIndex;
    }

    // 윗면/아랫면용 정점 스트립 — 높이는 고정, 각 분할마다 바깥/안쪽 두 정점.
    static int AddCapStrip(List<Vector3> verts, int divisions, float runStartDeg, float segDeg, float outerRadius, float innerRadius, float y)
    {
        int baseIndex = verts.Count;
        for (int d = 0; d < divisions; d++)
        {
            float angleDeg = runStartDeg + segDeg * d;
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            verts.Add(new Vector3(cos * outerRadius, y, sin * outerRadius));
            verts.Add(new Vector3(cos * innerRadius, y, sin * innerRadius));
        }
        return baseIndex;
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
