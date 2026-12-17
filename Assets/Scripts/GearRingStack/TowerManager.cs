using System;
using System.Collections;
using UnityEngine;

public class TowerManager : MonoBehaviour
{
    public enum JudgementResult { Perfect, Good }

    [Header("Ring Geometry")]
    public float outerRadius = 1.2f;
    public float innerRadius = 0.92f; // 외경과의 차이를 줄여 두꺼운 기어보다 얇은 튜브형 링에 가깝게
    public float layerHeight = 0.35f;

    [Header("Cap / Station Look")]
    public float capOuterRadiusMultiplier = 4.0f; // 타워 본체 외경 대비, 덮개 바퀴 림이 얼마나 거대하게 튀어나올지
    public float capRimBandWidth = 0.4f; // 림의 반지름 방향 폭(두께) — 아무리 크게 키워도 이 값은 얇게 유지해 판이 아닌 띠 형태로 보이게 함
    public float capThicknessMultiplier = 0.5f; // layerHeight 대비 덮개 두께 (축 방향)

    [Header("Difficulty")]
    public float baseAngularSpeed = 60f;
    public float speedIncreasePerLayer = 2f; // 너무 쉬워졌다는 피드백으로 1.2 -> 2로 일부 원복 (완전히 3으로는 되돌리지 않음)
    public int baseTeethCount = 2; // 마주보는 큼직한 이빨 2개로 시작 (예: 150도 이빨 + 30도 틈)
    public int teethIncreaseEveryLayers = 20; // 15 -> 20으로 늘려 이빨이 더 천천히 잘게 나뉘게 함
    public float dutyCycleStart = 0.83f; // 150도/180도 = 0.83
    public float dutyCycleEnd = 0.62f; // 0.55 -> 0.62로 올려 최소 이빨 폭(판정 허용치)을 더 넉넉하게 유지
    public int dutyCycleRampLayers = 90; // 60 -> 90으로 늘려 이빨이 얇아지는 속도를 늦춤
    public float rotationToleranceDeg = 2.5f; // 회전 속도는 그대로 두고, 이 각도 이내의 작은 오차는 판정상 완벽(0도)로 봐줘서 "잘리는 판정"만 따로 느슨하게 함

    [Header("Spawn / Descend")]
    public float hoverGap = 0f; // 타워 꼭대기 위, 링이 멈춰서 계속 회전하며 탭을 기다리는 여유 높이 — 원본 Stack처럼 착지 위치에 정확히 닿아있게 한다 (구분은 alignmentMarker로).
    public float spawnDropHeight = 1.2f; // 호버 위치보다 이만큼 더 위에서 하강을 시작 (초반 층에만 적용)
    public float descendDuration = 0.35f; // 초반 층의 하강 시간 (초반 층에만 적용)
    public int roofModeStartLayer = 10; // 이 층수에 도달하면 하강 대기 없이 지붕링 바로 밑에서 즉시 생성
    public float roofRingGap = 2.4f; // 지붕링이 현재 스폰 위치보다 떠 있는 여유 높이 (쌓을 링이 덮개에 가려 안 보이지 않도록 충분히 띄움)

    [Header("Ring Reset")]
    public int ringResetIntervalMin = 8; // 이 층수~아래 값 사이마다 무작위로 링을 완전히 새로 초기화 (10~20 -> 8~16로 더 자주 리셋해 숨 쉴 틈을 줌)
    public int ringResetIntervalMax = 16;

    [Header("Layer Color Gradient (OKLCH)")]
    public float layerBaseHue = 55f; // 시작 색상각 — 노랑/주황은 예시일 뿐, 층이 쌓이면서 전체 색상환을 서서히 순환한다
    public float layerHueStepPerLayer = 3f; // 한 톤이 여러 층 동안 유지되되, 충분히 쌓이면 다른 색 계열로 자연스럽게 넘어간다(360도 한 바퀴에 약 120층)
    public float layerChroma = 0.13f;
    public float layerLightnessMin = 0.42f; // 그라데이션의 가장 어두운 지점
    public float layerLightnessMax = 0.85f; // 그라데이션의 가장 밝은 지점
    public float layerLightnessCycleLayers = 10f; // 이 층수마다 명도가 한 번 오르내림

    [Header("Effects")]
    public float stackBurstParticleCount = 22f;
    public float cutDebrisFallDuration = 0.8f;

    [Header("Alignment Marker")]
    public bool showAlignmentMarker = true; // 끄면 마지막 층과 낙하 링 사이 구분선을 표시하지 않음
    public float alignmentMarkerHeight = 0.03f; // 반투명 원반 두께
    public float alignmentMarkerRadiusPadding = 0.05f; // 몸통 바깥으로 이만큼 튀어나온 얇은 선으로만 표시 (0.16 -> 0.05로 더 얇게)
    public float alignmentMarkerAlpha = 0.22f;

    [Header("References")]
    public GameObject fallingRingPrefab;
    public Transform spawnAnchor;
    public Transform layerParent;
    public Material ringMaterial;
    public Material capMaterial;

    public int CurrentLayer { get; private set; }

    public event Action<int, JudgementResult> OnLayerPlaced;
    public event Action OnGameOver;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    bool[] currentPattern;
    FallingRing activeRing;
    bool activeRingIsReset;
    int nextResetLayer;
    bool isGameOver;
    GameObject roofRingObject;
    GameObject alignmentMarkerObject;

    void Start()
    {
        currentPattern = RingSlotUtil.BuildFullCircle();
        CurrentLayer = 0;
        // 첫 링부터 완전한 원형이 아니라 baseTeethCount(기본 2개) 이빨 패턴으로 시작하도록,
        // 0번째 스폰을 강제로 리셋 스폰으로 취급한다.
        nextResetLayer = 0;
        SpawnNextRing();
    }

    int RandomResetInterval()
    {
        return UnityEngine.Random.Range(ringResetIntervalMin, ringResetIntervalMax + 1);
    }

    public void TryDrop()
    {
        if (isGameOver || activeRing == null) return;

        var worldPattern = activeRing.GetWorldPattern(rotationToleranceDeg);
        bool wasReset = activeRingIsReset;
        Destroy(activeRing.gameObject);
        activeRing = null;

        bool[] merged;
        bool[] removed;
        bool perfect;

        if (wasReset)
        {
            // 리셋 링: 아래에 남아있는 (조각난) 모양과 무관하게, 새로 내려온 온전한 패턴을
            // 그대로 새 기준 삼아 깔아준다 — 게임오버 판정도 하지 않는다.
            merged = worldPattern;
            removed = new bool[currentPattern.Length];
            perfect = true;
        }
        else
        {
            merged = RingSlotUtil.And(currentPattern, worldPattern);
            if (RingSlotUtil.CountFilled(merged) <= 0)
            {
                isGameOver = true;
                if (alignmentMarkerObject != null) alignmentMarkerObject.SetActive(false);
                CapRoof();
                OnGameOver?.Invoke();
                return;
            }
            removed = BuildRemovedPattern(currentPattern, merged);
            perfect = RingSlotUtil.SequenceEqual(merged, currentPattern);
        }

        currentPattern = merged;

        Color layerColor = GetLayerColor(CurrentLayer);
        PlaceLayerMesh(currentPattern, CurrentLayer, layerColor);
        SpawnStackBurst(CurrentLayer * layerHeight + layerHeight * 0.5f, layerColor);
        SpawnCutDebris(removed, CurrentLayer * layerHeight, layerColor);

        CurrentLayer++;
        OnLayerPlaced?.Invoke(CurrentLayer, perfect ? JudgementResult.Perfect : JudgementResult.Good);
        SpawnNextRing();
    }

    static bool[] BuildRemovedPattern(bool[] before, bool[] after)
    {
        var removed = new bool[before.Length];
        for (int i = 0; i < before.Length; i++) removed[i] = before[i] && !after[i];
        return removed;
    }

    // 레퍼런스(Stack)처럼 색상각은 아주 천천히만 흘러 한 톤이 오래 유지되고, 대신 명도를
    // 완만하게 오르내리게 해서 그라데이션 밴딩을 만든다. 각 층은 그 순간의 색으로 고정되어
    // 바로 다음 층과 구분된다 (두 색 사이를 매끄럽게 보간하지 않음).
    Color GetLayerColor(int layerIndex)
    {
        float hue = Mathf.Repeat(layerBaseHue + layerIndex * layerHueStepPerLayer, 360f);
        float phase = layerLightnessCycleLayers > 0f ? (layerIndex / layerLightnessCycleLayers) * Mathf.PI * 2f : 0f;
        float lightness = Mathf.Lerp(layerLightnessMin, layerLightnessMax, (Mathf.Sin(phase) + 1f) * 0.5f);
        return OklchColor.ToColor(lightness, layerChroma, hue);
    }

    void PlaceLayerMesh(bool[] pattern, int layerIndex, Color color)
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
        SetInstanceColor(mr, color);
    }

    void SpawnNextRing()
    {
        int direction = (CurrentLayer % 2 == 0) ? 1 : -1;
        float speed = baseAngularSpeed + speedIncreasePerLayer * CurrentLayer;
        int teeth = baseTeethCount + CurrentLayer / teethIncreaseEveryLayers;
        float rampT = dutyCycleRampLayers > 0 ? Mathf.Clamp01((float)CurrentLayer / dutyCycleRampLayers) : 1f;
        float duty = Mathf.Lerp(dutyCycleStart, dutyCycleEnd, rampT);

        // 낙하 링은 기본적으로 "바로 아래(가장 마지막) 링"과 같은 모양으로 내려온다 —
        // 그래서 회전이 딱 0도로 맞아떨어지면(완벽한 탭) 전혀 깎이지 않고 그대로 유지되고,
        // 어긋난 만큼만 자연스럽게 깎여나간다. 매번 독립된 새 이빨 패턴을 내려주던 예전 방식은
        // 완벽하게 타이밍을 맞춰도 모양이 계속 조금씩 달라 끝없이 줄어드는 문제가 있었다.
        // 다만 일정 층 구간(ringResetIntervalMin~Max)마다는 그 시점의 난이도에 맞는 완전히
        // 새로운 이빨 패턴으로 리셋해서, 아무리 깎여도 영원히 사라지지 않고 주기적으로 되살아나게 한다.
        bool isResetSpawn = CurrentLayer >= nextResetLayer;
        activeRingIsReset = isResetSpawn;
        bool[] fallingPattern;
        if (isResetSpawn)
        {
            fallingPattern = RingSlotUtil.BuildGearPattern(teeth, duty);
            nextResetLayer = CurrentLayer + RandomResetInterval();
        }
        else
        {
            fallingPattern = (bool[])currentPattern.Clone();
        }

        // 착지할 최종 위치(CurrentLayer * layerHeight)에 거의 닿을 만큼만 띄워서 대기하게 한다 —
        // 원본 Stack처럼 회전 중인 조각이 항상 놓일 자리 바로 위에 보여야 정렬을 눈으로 가늠할 수 있다.
        float hoverY = CurrentLayer * layerHeight + hoverGap;

        // 층이 쌓일수록 하강 거리/시간을 0에 가깝게 줄여, roofModeStartLayer에 도달하면
        // 대기 없이 지붕링 바로 밑에서 즉시 생성되는 것처럼 느껴지게 한다.
        float t = roofModeStartLayer > 0 ? Mathf.Clamp01((float)CurrentLayer / roofModeStartLayer) : 1f;
        float effectiveDropHeight = Mathf.Lerp(spawnDropHeight, 0f, t);
        float effectiveDescendDuration = Mathf.Lerp(descendDuration, 0.01f, t);

        UpdateRoofRing(hoverY + roofRingGap);
        // 낙하 링이 착지 위치에 정확히 닿아있어서(hoverGap=0) 마지막으로 쌓인 층과 시각적으로
        // 구분이 안 될 수 있으므로, 마지막 층 윗면과 낙하 링 밑면 사이(실제 틈)의 정중앙에
        // 반투명 흰색 원반을 띄워 구분선 역할을 하게 한다.
        float stackTopY = CurrentLayer * layerHeight - layerHeight * 0.5f;
        float fallingRingBottomY = hoverY - layerHeight * 0.45f; // FallingRing 높이(layerHeight*0.9)의 절반
        UpdateAlignmentMarker((stackTopY + fallingRingBottomY) * 0.5f);

        var spawnPos = new Vector3(spawnAnchor.position.x, hoverY + effectiveDropHeight, spawnAnchor.position.z);

        var go = Instantiate(fallingRingPrefab, spawnPos, Quaternion.identity, transform);
        activeRing = go.GetComponent<FallingRing>();
        activeRing.Init(fallingPattern, speed, direction, new GearRingMeshBuilder.RingParams
        {
            outerRadius = outerRadius,
            innerRadius = innerRadius,
            height = layerHeight * 0.9f
        }, hoverY, effectiveDescendDuration);

        if (go.TryGetComponent<MeshRenderer>(out var mr))
        {
            mr.sharedMaterial = ringMaterial;
            activeRing.ownedMaterial = SetInstanceColor(mr, GetLayerColor(CurrentLayer)); // 다음에 놓일 층의 색을 미리 보여준다
        }
    }

    // 플레이 중 떠다니는 지붕링은 우주정거장 덮개 크기가 아니라 지금 막 쌓인 링과 같은
    // 크기로 유지한다 (덮개 확대는 게임오버 때 CapRoof()에서만 적용).
    void UpdateRoofRing(float y)
    {
        if (roofRingObject == null)
        {
            roofRingObject = new GameObject("RoofRing");
            roofRingObject.transform.SetParent(transform, false);
            var mf = roofRingObject.AddComponent<MeshFilter>();
            var mr = roofRingObject.AddComponent<MeshRenderer>();
            mf.sharedMesh = GearRingMeshBuilder.BuildMesh(RingSlotUtil.BuildFullCircle(), new GearRingMeshBuilder.RingParams
            {
                outerRadius = outerRadius,
                innerRadius = innerRadius,
                height = layerHeight
            });
            mr.sharedMaterial = capMaterial != null ? capMaterial : ringMaterial;
        }
        roofRingObject.transform.localPosition = new Vector3(0f, y, 0f);
    }

    // 착지 위치와 딱 맞닿아 있는 낙하 링을 마지막으로 쌓인 층과 구분해서 볼 수 있도록,
    // 몸통 바깥쪽으로만 살짝 튀어나온 얇은 반투명 흰색 띠를 그 경계에 띄운다.
    // 몸통 반지름(outerRadius~innerRadius) 안쪽까지 덮으면 마지막 층의 윗면이 가려져 보이므로,
    // 몸통보다 바깥쪽(outerRadius~outerRadius+padding) 영역에만 생기게 한다.
    void UpdateAlignmentMarker(float y)
    {
        if (!showAlignmentMarker)
        {
            if (alignmentMarkerObject != null) alignmentMarkerObject.SetActive(false);
            return;
        }

        if (alignmentMarkerObject == null)
        {
            alignmentMarkerObject = new GameObject("AlignmentMarker");
            alignmentMarkerObject.transform.SetParent(transform, false);
            var mf = alignmentMarkerObject.AddComponent<MeshFilter>();
            var mr = alignmentMarkerObject.AddComponent<MeshRenderer>();
            mf.sharedMesh = GearRingMeshBuilder.BuildMesh(RingSlotUtil.BuildFullCircle(), new GearRingMeshBuilder.RingParams
            {
                outerRadius = outerRadius + alignmentMarkerRadiusPadding,
                innerRadius = outerRadius,
                height = alignmentMarkerHeight
            });
            mr.sharedMaterial = AlignmentMarkerMaterial;
        }
        alignmentMarkerObject.SetActive(true);
        alignmentMarkerObject.transform.localPosition = new Vector3(0f, y, 0f);
    }

    // 게임오버 시 지붕링을 우주정거장 덮개 크기로 확장한 뒤 타워 꼭대기로 내려 앉혀,
    // 바닥과 짝을 이루는 "뚜껑"으로 마무리한다. 덮개 두께가 층 두께보다 얇으므로,
    // 덮개 아랫면이 마지막 층 윗면(CurrentLayer * layerHeight)에 정확히 맞닿도록
    // 두께의 절반만큼 위로 올려서 배치한다.
    void CapRoof()
    {
        // 지붕 캡의 칼라(몸통과 같은 크기의 완전한 링) 아랫면이 마지막 층 윗면에
        // 정확히 맞닿아야 하므로, 그 지점을 기준으로 삼는다.
        float lastLayerTop = CurrentLayer * layerHeight - layerHeight * 0.5f;
        if (roofRingObject == null)
        {
            UpdateRoofRing(lastLayerTop);
            return;
        }

        // 평소엔 단순 링이던 지붕링을, 게임오버 순간 허브+스포크+림+칼라를 가진
        // 우주정거장 바퀴 구조로 교체한다.
        roofRingObject.GetComponent<MeshRenderer>().enabled = false;
        var wheelMaterial = capMaterial != null ? capMaterial : ringMaterial;
        float capThickness = layerHeight * capThicknessMultiplier;
        float rimOuter = outerRadius * capOuterRadiusMultiplier;
        var wheelParams = new WheelCapBuilder.WheelParams
        {
            rimOuterRadius = rimOuter,
            rimInnerRadius = rimOuter - capRimBandWidth,
            rimThickness = capThickness,
            hubRadius = innerRadius * 0.6f,
            hubThickness = capThickness * 1.4f,
            spokeCount = 6,
            spokeWidth = capThickness * 0.6f,
            collarOuterRadius = outerRadius,
            collarInnerRadius = innerRadius,
            collarThickness = layerHeight,
            collarOnTop = false
        };
        WheelCapBuilder.BuildOrUpdate(roofRingObject.transform, wheelParams, wheelMaterial);

        float targetY = lastLayerTop - WheelCapBuilder.ComputeAttachLocalOffset(wheelParams);
        StartCoroutine(CapRoofRoutine(targetY));
    }

    IEnumerator CapRoofRoutine(float targetY)
    {
        const float duration = 0.35f;
        float startY = roofRingObject.transform.localPosition.y;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            var pos = roofRingObject.transform.localPosition;
            pos.y = Mathf.Lerp(startY, targetY, t);
            roofRingObject.transform.localPosition = pos;
            yield return null;
        }
        var finalPos = roofRingObject.transform.localPosition;
        finalPos.y = targetY;
        roofRingObject.transform.localPosition = finalPos;
    }

    // MaterialPropertyBlock 오버라이드는 SRP 배칭 환경에서 반영되지 않는 경우가 있어,
    // 확실하게 렌더링에 반영되도록 렌더러 전용 머티리얼 인스턴스를 만들어 색을 입힌다.
    // 만든 인스턴스를 돌려주므로, 렌더러가 잠깐만 쓰이는 경우(낙하 링·잘린 조각) 호출한 쪽에서 파괴할 때 같이 정리한다.
    static Material SetInstanceColor(MeshRenderer mr, Color color)
    {
        var instanceMat = new Material(mr.sharedMaterial);
        instanceMat.SetColor(BaseColorId, color);
        mr.material = instanceMat;
        return instanceMat;
    }

    static Material cachedParticleMaterial;
    static Material ParticleMaterial
    {
        get
        {
            if (cachedParticleMaterial == null)
            {
                // URP 파티클 전용 셰이더 이름은 버전에 따라 달라 Shader.Find가 실패하며 마젠타(누락 셰이더)로
                // 보이는 경우가 있었다 — 몸통/덮개와 같은 톤을 쓰는 커스텀 NPR 셰이더로 통일한다.
                cachedParticleMaterial = new Material(Shader.Find("Custom/ToonNPR"));
            }
            return cachedParticleMaterial;
        }
    }

    Material cachedAlignmentMarkerMaterial;
    Material AlignmentMarkerMaterial
    {
        get
        {
            if (cachedAlignmentMarkerMaterial == null)
            {
                cachedAlignmentMarkerMaterial = new Material(Shader.Find("Custom/TranslucentUnlit"));
                cachedAlignmentMarkerMaterial.SetColor("_Color", new Color(1f, 1f, 1f, alignmentMarkerAlpha));
            }
            return cachedAlignmentMarkerMaterial;
        }
    }

    void SpawnStackBurst(float atHeight, Color color)
    {
        var go = new GameObject("StackBurst");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, atHeight, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        // 새로 추가된 ParticleSystem은 playOnAwake로 즉시 재생을 시작하므로,
        // duration 등 main 모듈 값을 바꾸기 전에 반드시 멈춰야 경고 없이 설정할 수 있다.
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.GetComponent<ParticleSystemRenderer>().material = ParticleMaterial;

        var main = ps.main;
        const float lifetime = 0.45f;
        main.duration = 0.3f;
        main.loop = false;
        main.startLifetime = lifetime;
        main.startSpeed = 2.2f;
        main.startSize = 0.05f;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1.2f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, stackBurstParticleCount) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = (outerRadius + innerRadius) * 0.5f;
        shape.radiusThickness = 0f;
        shape.arc = 360f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = grad;

        ps.Play();
        Destroy(go, main.duration + lifetime + 0.1f);
    }

    void SpawnCutDebris(bool[] removedPattern, float atHeight, Color layerColor)
    {
        if (RingSlotUtil.CountFilled(removedPattern) <= 0) return;

        var go = new GameObject("CutDebris");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, atHeight, 0f);

        var mf = go.AddComponent<MeshFilter>();
        var mr = go.AddComponent<MeshRenderer>();
        mf.sharedMesh = GearRingMeshBuilder.BuildMesh(removedPattern, new GearRingMeshBuilder.RingParams
        {
            outerRadius = outerRadius,
            innerRadius = innerRadius,
            height = layerHeight
        });
        mr.sharedMaterial = ringMaterial;
        var debrisColor = new Color(layerColor.r * 0.55f, layerColor.g * 0.55f, layerColor.b * 0.55f, 1f);
        var debrisMaterial = SetInstanceColor(mr, debrisColor); // 잘려나가는 조각임을 알 수 있도록 살짝 어둡게 (알파는 유지)

        StartCoroutine(CutDebrisRoutine(go, mf.sharedMesh, debrisMaterial));
    }

    IEnumerator CutDebrisRoutine(GameObject go, Mesh debrisMesh, Material debrisMaterial)
    {
        var t = go.transform;
        Vector3 startPos = t.localPosition;
        Vector3 driftDir = new Vector3(UnityEngine.Random.Range(-1f, 1f), 0f, UnityEngine.Random.Range(-1f, 1f)).normalized;
        float driftAmount = UnityEngine.Random.Range(0.25f, 0.5f);
        float spinSpeed = UnityEngine.Random.Range(-120f, 120f);

        float elapsed = 0f;
        while (elapsed < cutDebrisFallDuration)
        {
            elapsed += Time.deltaTime;
            float p = elapsed / cutDebrisFallDuration;
            t.localPosition = startPos + driftDir * (driftAmount * p) + Vector3.down * (1.5f * p * p);
            t.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
            float scale = Mathf.Lerp(1f, 0.05f, p);
            t.localScale = new Vector3(scale, scale, scale);
            yield return null;
        }
        // 조각마다 새로 만든 Mesh·Material은 GameObject와 함께 사라지지 않으므로 같이 파괴한다.
        Destroy(go);
        Destroy(debrisMesh);
        Destroy(debrisMaterial);
    }
}
