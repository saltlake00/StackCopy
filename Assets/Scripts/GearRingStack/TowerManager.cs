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
    public float speedIncreasePerLayer = 3f;
    public int baseTeethCount = 2; // 마주보는 큼직한 이빨 2개로 시작 (예: 150도 이빨 + 30도 틈)
    public int teethIncreaseEveryLayers = 15;
    public float dutyCycleStart = 0.83f; // 150도/180도 = 0.83
    public float dutyCycleEnd = 0.55f;
    public int dutyCycleRampLayers = 60;

    [Header("Spawn / Descend")]
    public float hoverGap = 0.5f; // 타워 꼭대기 위, 링이 멈춰서 계속 회전하며 탭을 기다리는 여유 높이
    public float spawnDropHeight = 1.2f; // 호버 위치보다 이만큼 더 위에서 하강을 시작 (초반 층에만 적용)
    public float descendDuration = 0.35f; // 초반 층의 하강 시간 (초반 층에만 적용)
    public int roofModeStartLayer = 10; // 이 층수에 도달하면 하강 대기 없이 지붕링 바로 밑에서 즉시 생성
    public float roofRingGap = 0.6f; // 지붕링이 현재 스폰 위치보다 떠 있는 여유 높이

    [Header("Layer Color Gradient (OKLCH)")]
    public float layerBaseHue = 0f;
    public float layerHueStepPerLayer = 24f; // 층마다 색상각 증가폭 — 클수록 인접 층 색 차이가 확실해지고, 15층마다 색상환을 한 바퀴 돈다
    public float layerLightness = 0.68f;
    public float layerChroma = 0.22f;

    [Header("Effects")]
    public float stackBurstParticleCount = 22f;
    public float cutDebrisFallDuration = 0.8f;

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
    bool pendingRingIsReset; // 프리크롭 폴백(교집합이 0이라 원본 이빨 패턴을 그대로 씀)이 적용된 링인지
    bool isGameOver;
    GameObject roofRingObject;

    void Start()
    {
        currentPattern = RingSlotUtil.BuildFullCircle();
        CurrentLayer = 0;
        SpawnNextRing();
    }

    public void TryDrop()
    {
        if (isGameOver || activeRing == null) return;

        var worldPattern = activeRing.GetWorldPattern();
        // 리셋 링(프리크롭 폴백)은 얇아진 이전 패턴에 더 이상 갇히지 않고, 지금 착지한 모양
        // 그대로가 새 기준이 된다 — 그렇지 않으면 큰 블록이 내려와도 결과는 여전히 이전의
        // 얇은 패턴만큼만 남아 "커진 것처럼 보이는데 실제로는 그대로"인 상태가 된다.
        var merged = pendingRingIsReset ? worldPattern : RingSlotUtil.And(currentPattern, worldPattern);
        bool wasReset = pendingRingIsReset;

        Destroy(activeRing.gameObject);
        activeRing = null;

        if (RingSlotUtil.CountFilled(merged) <= 0)
        {
            isGameOver = true;
            CapRoof();
            OnGameOver?.Invoke();
            return;
        }

        bool perfect = !wasReset && RingSlotUtil.SequenceEqual(merged, currentPattern);
        var removed = BuildRemovedPattern(currentPattern, merged);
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

    // 스택류 게임처럼 색상환을 여러 번 순환시키되, 각 층은 그 순간의 색으로 고정되어
    // 바로 다음 층과 뚜렷하게 구분된다 (두 색 사이를 매끄럽게 보간하지 않음).
    Color GetLayerColor(int layerIndex)
    {
        float hue = Mathf.Repeat(layerBaseHue + layerIndex * layerHueStepPerLayer, 360f);
        return OklchColor.ToColor(layerLightness, layerChroma, hue);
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

        StartCoroutine(PopScaleRoutine(go.transform));
    }

    void SpawnNextRing()
    {
        int direction = (CurrentLayer % 2 == 0) ? 1 : -1;
        float speed = baseAngularSpeed + speedIncreasePerLayer * CurrentLayer;
        int teeth = baseTeethCount + CurrentLayer / teethIncreaseEveryLayers;
        float rampT = dutyCycleRampLayers > 0 ? Mathf.Clamp01((float)CurrentLayer / dutyCycleRampLayers) : 1f;
        float duty = Mathf.Lerp(dutyCycleStart, dutyCycleEnd, rampT);

        // 새 이빨 패턴을 지금 살아남은 영역과 미리 교집합해서, 막 떨어지기 시작한 링이
        // "아래 영역"과 이미 같은 윤곽을 공유하도록 한다 — 빨리 탭할수록(회전 0도에 가까울수록)
        // 아래와 매끈하게 이어지는 결과가 나온다. 교집합이 0이 되는 극단적인 경우에만
        // 원본 이빨 패턴으로 폴백해 플레이가 막히지 않게 한다.
        var freshTeeth = RingSlotUtil.BuildGearPattern(teeth, duty);
        var croppedPattern = RingSlotUtil.And(currentPattern, freshTeeth);
        pendingRingIsReset = RingSlotUtil.CountFilled(croppedPattern) <= 0;
        var fallingPattern = pendingRingIsReset ? freshTeeth : croppedPattern;

        float hoverY = CurrentLayer * layerHeight + layerHeight + hoverGap;

        // 층이 쌓일수록 하강 거리/시간을 0에 가깝게 줄여, roofModeStartLayer에 도달하면
        // 대기 없이 지붕링 바로 밑에서 즉시 생성되는 것처럼 느껴지게 한다.
        float t = roofModeStartLayer > 0 ? Mathf.Clamp01((float)CurrentLayer / roofModeStartLayer) : 1f;
        float effectiveDropHeight = Mathf.Lerp(spawnDropHeight, 0f, t);
        float effectiveDescendDuration = Mathf.Lerp(descendDuration, 0.01f, t);

        UpdateRoofRing(hoverY + roofRingGap);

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
            SetInstanceColor(mr, GetLayerColor(CurrentLayer)); // 다음에 놓일 층의 색을 미리 보여준다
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
    static void SetInstanceColor(MeshRenderer mr, Color color)
    {
        var instanceMat = new Material(mr.sharedMaterial);
        instanceMat.SetColor(BaseColorId, color);
        mr.material = instanceMat;
    }

    IEnumerator PopScaleRoutine(Transform t)
    {
        const float duration = 0.18f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float scale = Mathf.Lerp(1.12f, 1f, elapsed / duration);
            t.localScale = new Vector3(scale, 1f, scale); // Y는 그대로 둬서 두께가 왜곡되지 않게 한다
            yield return null;
        }
        t.localScale = Vector3.one;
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
        SetInstanceColor(mr, debrisColor); // 잘려나가는 조각임을 알 수 있도록 살짝 어둡게 (알파는 유지)

        StartCoroutine(CutDebrisRoutine(go));
    }

    IEnumerator CutDebrisRoutine(GameObject go)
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
        Destroy(go);
    }
}
