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
    }

    public static void BuildOrUpdate(Transform parent, WheelParams p, Material material)
    {
        var rim = GetOrCreateMeshChild(parent, "Rim");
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
