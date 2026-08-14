using UnityEngine;

// 위/아래 덮개를 우주정거장 바퀴처럼 림(넓은 고리) + 스포크(막대) + 허브(중심축)로 구성한다.
// 스포크/허브는 검증된 Unity 기본 프리미티브(Cube/Cylinder)를 사용해 커스텀 메시 와인딩 위험을 피한다.
public static class WheelCapBuilder
{
    public struct WheelParams
    {
        public float rimOuterRadius;
        public float rimInnerRadius;
        public float rimThickness;
        public float hubRadius;
        public float hubThickness;
        public int spokeCount;
        public float spokeWidth;

        // 몸통과 정확히 같은 크기의 "칼라" 링 — 허브/림 바로 위(바닥 덮개) 또는 바로 아래(지붕 덮개)에
        // 붙어서 원기둥 몸통과 바퀴 구조 사이를 매끈하게 이어준다.
        public float collarOuterRadius;
        public float collarInnerRadius;
        public float collarThickness;
        public bool collarOnTop; // true = 칼라가 허브/림 위쪽(바닥 덮개용), false = 아래쪽(지붕 덮개용)
    }

    // 칼라가 몸통과 맞닿는 면(collarOnTop이면 윗면, 아니면 아랫면)이 parent의 로컬 원점 기준으로
    // 얼마나 떨어져 있는지 반환한다. 호출부는 parent.localPosition.y = attachWorldY - 이 값 으로
    // 배치하면 칼라 면이 정확히 attachWorldY(예: 첫 층 바닥, 마지막 층 꼭대기)에 맞닿는다.
    public static float ComputeAttachLocalOffset(WheelParams p)
    {
        float hubRimHalfThickness = Mathf.Max(p.rimThickness, p.hubThickness) * 0.5f;
        float collarCenterY = p.collarOnTop
            ? hubRimHalfThickness + p.collarThickness * 0.5f
            : -(hubRimHalfThickness + p.collarThickness * 0.5f);
        return p.collarOnTop
            ? collarCenterY + p.collarThickness * 0.5f
            : collarCenterY - p.collarThickness * 0.5f;
    }

    public static void BuildOrUpdate(Transform parent, WheelParams p, Material material)
    {
        var rim = GetOrCreateMeshChild(parent, "Rim");
        rim.transform.localPosition = Vector3.zero;
        rim.GetComponent<MeshRenderer>().sharedMaterial = material;
        rim.GetComponent<MeshFilter>().sharedMesh = GearRingMeshBuilder.BuildMesh(RingSlotUtil.BuildFullCircle(), new GearRingMeshBuilder.RingParams
        {
            outerRadius = p.rimOuterRadius,
            innerRadius = p.rimInnerRadius,
            height = p.rimThickness
        });

        var hub = GetOrCreatePrimitiveChild(parent, "Hub", PrimitiveType.Cylinder);
        hub.GetComponent<MeshRenderer>().sharedMaterial = material;
        hub.transform.localPosition = Vector3.zero;
        hub.transform.localRotation = Quaternion.identity;
        // 기본 Cylinder는 반지름 0.5, 전체 높이 2 — 원하는 반지름/두께에 맞게 스케일한다.
        hub.transform.localScale = new Vector3(p.hubRadius * 2f, p.hubThickness * 0.5f, p.hubRadius * 2f);

        float hubRimHalfThickness = Mathf.Max(p.rimThickness, p.hubThickness) * 0.5f;
        float collarCenterY = p.collarOnTop
            ? hubRimHalfThickness + p.collarThickness * 0.5f
            : -(hubRimHalfThickness + p.collarThickness * 0.5f);

        var collar = GetOrCreateMeshChild(parent, "Collar");
        collar.transform.localPosition = new Vector3(0f, collarCenterY, 0f);
        collar.GetComponent<MeshRenderer>().sharedMaterial = material;
        collar.GetComponent<MeshFilter>().sharedMesh = GearRingMeshBuilder.BuildMesh(RingSlotUtil.BuildFullCircle(), new GearRingMeshBuilder.RingParams
        {
            outerRadius = p.collarOuterRadius,
            innerRadius = p.collarInnerRadius,
            height = p.collarThickness
        });

        var spokesRoot = GetOrCreateEmptyChild(parent, "Spokes");
        for (int i = spokesRoot.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(spokesRoot.GetChild(i).gameObject);
        }

        float spokeLength = Mathf.Max(0.01f, p.rimInnerRadius - p.hubRadius);
        float midRadius = p.hubRadius + spokeLength * 0.5f;
        for (int i = 0; i < p.spokeCount; i++)
        {
            float angleDeg = i * (360f / p.spokeCount);
            float rad = angleDeg * Mathf.Deg2Rad;

            var spoke = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var collider = spoke.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            spoke.name = "Spoke_" + i;
            spoke.transform.SetParent(spokesRoot, false);
            spoke.GetComponent<MeshRenderer>().sharedMaterial = material;
            spoke.transform.localPosition = new Vector3(Mathf.Cos(rad) * midRadius, 0f, Mathf.Sin(rad) * midRadius);
            // 큐브의 로컬 X축(스케일의 길이 축)이 반지름 방향을 향하도록 회전한다.
            // (GearRingMeshBuilder 쪽 회전 공식은 로컬 Z축이 반지름 방향인 경우용이라 스포크에는 그대로 못 씀)
            spoke.transform.localRotation = Quaternion.Euler(0f, -angleDeg, 0f);
            spoke.transform.localScale = new Vector3(spokeLength, p.rimThickness * 0.5f, p.spokeWidth);
        }
    }

    static GameObject GetOrCreateMeshChild(Transform parent, string name)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing.gameObject;

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        return go;
    }

    static GameObject GetOrCreatePrimitiveChild(Transform parent, string name, PrimitiveType type)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing.gameObject;

        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        go.transform.SetParent(parent, false);
        return go;
    }

    static Transform GetOrCreateEmptyChild(Transform parent, string name)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing;

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }
}
