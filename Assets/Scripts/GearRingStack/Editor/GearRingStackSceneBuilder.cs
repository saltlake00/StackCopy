using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Tools > Gear Ring Stack > Build Scene 메뉴 한 번으로
// 카메라/조명/타워/떨어지는 링 프리팹/UI/게임매니저가 모두 연결된 플레이 가능한 씬을 생성한다.
public static class GearRingStackSceneBuilder
{
    const string ScenePath = "Assets/Scenes/GearRingStack.unity";
    const string MaterialFolder = "Assets/Materials/GearRingStack";
    const string PrefabFolder = "Assets/Prefabs/GearRingStack";

    [MenuItem("Tools/Gear Ring Stack/Build Scene")]
    public static void BuildScene()
    {
        EnsureFolder(MaterialFolder);
        EnsureFolder(PrefabFolder);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // OKLCH(명도, 채도, 색상각)로 통일한 팔레트 — 어두운 배경 대비 채도 높은 액센트로
        // 밋밋하고 칙칙해 보이던 기본 회색/스카이박스 조합을 대체한다.
        var bgColor = OklchColor.ToColor(0.16f, 0.05f, 264f);
        // 앰비언트가 너무 어두우면 방향광이 닿지 않는 면은 색이 거의 안 보이고 그레이스케일에 가깝게
        // 보인다 — 그림자 쪽에서도 색조가 살아있도록 앰비언트를 충분히 밝게 잡는다.
        var ambientColor = OklchColor.ToColor(0.48f, 0.04f, 250f);
        var lightColor = OklchColor.ToColor(0.93f, 0.05f, 75f);
        var steelColor = OklchColor.ToColor(0.80f, 0.02f, 240f);
        var accentColor = OklchColor.ToColor(0.70f, 0.22f, 190f);
        var comboColor = OklchColor.ToColor(0.80f, 0.18f, 70f);

        var steelMat = CreateMaterial("SteelBody", steelColor);
        var accentMat = CreateMaterial("AccentRing", accentColor);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor;

        var lightGO = new GameObject("Directional Light");
        var light = lightGO.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = lightColor;
        light.intensity = 0.75f;
        lightGO.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

        var towerRoot = new GameObject("TowerRoot");
        var towerManager = towerRoot.AddComponent<TowerManager>();

        var layerParent = new GameObject("Layers");
        layerParent.transform.SetParent(towerRoot.transform, false);

        var spawnAnchor = new GameObject("SpawnAnchor");
        spawnAnchor.transform.SetParent(towerRoot.transform, false);
        spawnAnchor.transform.localPosition = new Vector3(0f, 6f, 0f);

        towerManager.layerParent = layerParent.transform;
        towerManager.spawnAnchor = spawnAnchor.transform;
        towerManager.ringMaterial = accentMat;
        towerManager.capMaterial = steelMat;

        var fallingRingGO = new GameObject("FallingRing");
        fallingRingGO.AddComponent<MeshFilter>();
        var fallingRingRenderer = fallingRingGO.AddComponent<MeshRenderer>();
        fallingRingRenderer.sharedMaterial = accentMat;
        fallingRingGO.AddComponent<FallingRing>();
        var prefabPath = PrefabFolder + "/FallingRing.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(fallingRingGO, prefabPath);
        Object.DestroyImmediate(fallingRingGO);
        towerManager.fallingRingPrefab = prefab;

        // 바닥 덮개는 지붕링의 게임오버 캡과 같은 배율로 본체보다 훨씬 넓게 튀어나오는
        // 허브+스포크+림 구조의 우주정거장 바퀴로 만든다. 몸통과 같은 크기의 칼라 링이
        // 허브 위에 붙어 첫 층(Layer_0) 바닥과 정확히 맞닿는다(겹치지 않게).
        float capThickness = towerManager.layerHeight * towerManager.capThicknessMultiplier;
        float baseRimOuter = towerManager.outerRadius * towerManager.capOuterRadiusMultiplier;
        var baseWheelParams = new WheelCapBuilder.WheelParams
        {
            rimOuterRadius = baseRimOuter,
            rimInnerRadius = baseRimOuter - towerManager.capRimBandWidth,
            rimThickness = capThickness,
            hubRadius = towerManager.innerRadius * 0.6f,
            hubThickness = capThickness * 1.4f,
            spokeCount = 6,
            spokeWidth = capThickness * 0.6f,
            collarOuterRadius = towerManager.outerRadius,
            collarInnerRadius = towerManager.innerRadius,
            collarThickness = towerManager.layerHeight,
            collarOnTop = true
        };

        var basePlatform = new GameObject("BasePlatform");
        basePlatform.transform.SetParent(towerRoot.transform, false);
        float layer0Bottom = -towerManager.layerHeight * 0.5f;
        basePlatform.transform.localPosition = new Vector3(0f, layer0Bottom - WheelCapBuilder.ComputeAttachLocalOffset(baseWheelParams), 0f);
        WheelCapBuilder.BuildOrUpdate(basePlatform.transform, baseWheelParams, steelMat);

        var camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        var cam = camGO.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bgColor;
        cam.allowMSAA = true;
        camGO.AddComponent<AudioListener>();
        var cameraRig = camGO.AddComponent<CameraRig>();
        camGO.transform.position = new Vector3(0f, 1.2f, -4.5f);

        EnableMsaa();

        var canvasGO = new GameObject("Canvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        canvasGO.AddComponent<CanvasAspectScaler>();
        canvasGO.AddComponent<GraphicRaycaster>();

        var eventSystemGO = new GameObject("EventSystem");
        eventSystemGO.AddComponent<EventSystem>();
        eventSystemGO.AddComponent<InputSystemUIInputModule>();

        // 전체 화면을 덮는 투명 탭 캐처 — 다른 UI보다 먼저(맨 아래) 추가해 HUD/게임오버 버튼이
        // 항상 그 위에서 클릭을 우선적으로 받도록 한다.
        var tapCatcherGO = new GameObject("TapCatcher", typeof(RectTransform));
        tapCatcherGO.transform.SetParent(canvasGO.transform, false);
        var tapCatcherRT = tapCatcherGO.GetComponent<RectTransform>();
        tapCatcherRT.anchorMin = Vector2.zero;
        tapCatcherRT.anchorMax = Vector2.one;
        tapCatcherRT.offsetMin = Vector2.zero;
        tapCatcherRT.offsetMax = Vector2.zero;
        var tapCatcherImg = tapCatcherGO.AddComponent<Image>();
        tapCatcherImg.color = new Color(0f, 0f, 0f, 0f);
        var tapCatcher = tapCatcherGO.AddComponent<TapCatcher>();

        var hud = BuildHud(canvasGO.transform, comboColor);
        var gameOverUI = BuildGameOverUI(canvasGO.transform, accentColor);
        // 시작 화면은 맨 나중에(계층상 가장 위에) 추가해서, 씬이 막 시작됐을 때 HUD/탭캐처보다
        // 위에서 화면 전체를 덮고 있다가 시작 버튼을 누르면 사라지도록 한다.
        var startScreenUI = BuildStartScreenUI(canvasGO.transform, accentColor);

        var gmGO = new GameObject("GameManager");
        var gm = gmGO.AddComponent<GameManager>();
        gm.towerManager = towerManager;
        gm.hud = hud;
        gm.gameOverUI = gameOverUI;
        gm.startScreenUI = startScreenUI;
        gm.cameraRig = cameraRig;
        tapCatcher.gameManager = gm;
        // 가이드 버튼의 onClick 리스너는 여기서 걸지 않는다 — 에디터 시점에 AddListener로 걸면
        // 씬 저장/리로드 시 사라지는 비영속 리스너가 되므로, GameManager.OnEnable()에서 매 Play마다 직접 건다.

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (buildScenes.Find(s => s.path == ScenePath) == null)
        {
            buildScenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = buildScenes.ToArray();
        }

        Debug.Log("Gear Ring Stack 씬 생성 완료: " + ScenePath);
    }

    // 각진 쐐기 메시 가장자리가 계단현상 없이 매끈하게 보이도록 URP 파이프라인 에셋에 MSAA를 켠다.
    static void EnableMsaa()
    {
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urpAsset)
        {
            urpAsset.msaaSampleCount = 4;
            EditorUtility.SetDirty(urpAsset);
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        var name = Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static Material CreateMaterial(string name, Color color)
    {
        // 씬을 다시 빌드할 때마다 팔레트를 조정한 값이 반영되도록, 이미 존재하는 머티리얼 에셋도
        // 속성을 갱신한다 (기존 에셋을 그대로 반환만 하면 색/스무스니스 튜닝이 재적용되지 않는다).
        var path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
        {
            // PBR 스페큘러/그라데이션 대신 2단계 명암 + 림 라이트만 쓰는 카툰풍 NPR 셰이더.
            var shader = Shader.Find("Custom/ToonNPR");
            mat = new Material(shader);
        }

        mat.SetColor(BaseColorId, color);

        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    static HudUI BuildHud(Transform canvasTransform, Color comboColor)
    {
        var hudGO = new GameObject("HUD", typeof(RectTransform));
        hudGO.transform.SetParent(canvasTransform, false);
        // 새로 만든 RectTransform은 기본값이 부모 중심에 고정된 100x100 크기 박스라(화면 전체를
        // 덮는 게 아님) — 자식들의 anchorMin/Max가 실제 화면 가장자리가 아니라 이 작은 박스를
        // 기준으로 계산돼버려, 우측 상단으로 앵커링한 가이드 버튼이 화면 중앙 쪽으로 몰리는
        // 버그가 있었다. HUD 자체를 화면 전체로 스트레치해서 자식들의 앵커 기준을 실제 화면으로 맞춘다.
        var hudRT = hudGO.GetComponent<RectTransform>();
        hudRT.anchorMin = Vector2.zero;
        hudRT.anchorMax = Vector2.one;
        hudRT.offsetMin = Vector2.zero;
        hudRT.offsetMax = Vector2.zero;
        var hud = hudGO.AddComponent<HudUI>();

        // 화면 맨 위쪽 끝에 너무 붙어있어서 보기 힘들다는 피드백으로 아래쪽으로 좀 더 내림(-90 -> -180).
        var layerText = CreateText(hudGO.transform, "LayerText", "0", 64, TextAnchor.MiddleCenter);
        var layerRT = layerText.rectTransform;
        layerRT.anchorMin = new Vector2(0.5f, 1f);
        layerRT.anchorMax = new Vector2(0.5f, 1f);
        layerRT.anchoredPosition = new Vector2(0f, -180f);
        layerRT.sizeDelta = new Vector2(400f, 100f);

        var comboGO = new GameObject("ComboGroup", typeof(RectTransform));
        comboGO.transform.SetParent(hudGO.transform, false);
        var comboGroup = comboGO.AddComponent<CanvasGroup>();
        comboGroup.alpha = 0f;
        var comboRT = comboGO.GetComponent<RectTransform>();
        comboRT.anchorMin = new Vector2(0.5f, 1f);
        comboRT.anchorMax = new Vector2(0.5f, 1f);
        comboRT.anchoredPosition = new Vector2(0f, -300f);
        comboRT.sizeDelta = new Vector2(400f, 60f);

        var comboText = CreateText(comboGO.transform, "ComboText", "PERFECT x0", 32, TextAnchor.MiddleCenter);
        comboText.rectTransform.anchorMin = Vector2.zero;
        comboText.rectTransform.anchorMax = Vector2.one;
        comboText.rectTransform.offsetMin = Vector2.zero;
        comboText.rectTransform.offsetMax = Vector2.zero;
        comboText.color = comboColor;

        // 반투명 정렬 가이드 라인 온오프 버튼 — 화면 우측 상단, 탭캐처보다 위에 있어야 클릭이 먹힌다
        // (씬 빌드 순서상 HUD가 TapCatcher보다 나중에 추가되므로 계층상 자연히 위에 그려짐).
        var guideButtonGO = new GameObject("GuideToggleButton", typeof(RectTransform));
        guideButtonGO.transform.SetParent(hudGO.transform, false);
        var guideButtonRT = guideButtonGO.GetComponent<RectTransform>();
        guideButtonRT.anchorMin = new Vector2(1f, 1f);
        guideButtonRT.anchorMax = new Vector2(1f, 1f);
        guideButtonRT.anchoredPosition = new Vector2(-130f, -90f); // 모서리에 너무 붙어있다는 피드백으로 여유를 좀 더 둠
        guideButtonRT.sizeDelta = new Vector2(180f, 56f);
        var guideButtonImg = guideButtonGO.AddComponent<Image>();
        guideButtonImg.color = new Color(1f, 1f, 1f, 0.18f);
        var guideButton = guideButtonGO.AddComponent<Button>();

        var guideButtonText = CreateText(guideButtonGO.transform, "Text", "가이드 ON", 22, TextAnchor.MiddleCenter);
        guideButtonText.rectTransform.anchorMin = Vector2.zero;
        guideButtonText.rectTransform.anchorMax = Vector2.one;
        guideButtonText.rectTransform.offsetMin = Vector2.zero;
        guideButtonText.rectTransform.offsetMax = Vector2.zero;

        hud.layerText = layerText;
        hud.comboText = comboText;
        hud.comboGroup = comboGroup;
        hud.guideButtonText = guideButtonText;
        hud.guideToggleButton = guideButton;
        return hud;
    }

    static GameOverUI BuildGameOverUI(Transform canvasTransform, Color accentColor)
    {
        var panelGO = new GameObject("GameOverPanel", typeof(RectTransform));
        panelGO.transform.SetParent(canvasTransform, false);
        var panelRT = panelGO.GetComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;
        var panelImg = panelGO.AddComponent<Image>();
        panelImg.color = new Color(0f, 0f, 0f, 0.72f);

        var finalText = CreateText(panelGO.transform, "FinalLayerText", "LAYER 0", 48, TextAnchor.MiddleCenter);
        finalText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        finalText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        finalText.rectTransform.anchoredPosition = new Vector2(0f, 60f);
        finalText.rectTransform.sizeDelta = new Vector2(500f, 100f);

        var buttonGO = new GameObject("RestartButton", typeof(RectTransform));
        buttonGO.transform.SetParent(panelGO.transform, false);
        var buttonRT = buttonGO.GetComponent<RectTransform>();
        buttonRT.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRT.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRT.anchoredPosition = new Vector2(0f, -40f);
        buttonRT.sizeDelta = new Vector2(220f, 64f);
        var buttonImg = buttonGO.AddComponent<Image>();
        buttonImg.color = accentColor;
        var button = buttonGO.AddComponent<Button>();

        var buttonText = CreateText(buttonGO.transform, "Text", "RESTART", 24, TextAnchor.MiddleCenter);
        buttonText.color = Color.black;
        buttonText.rectTransform.anchorMin = Vector2.zero;
        buttonText.rectTransform.anchorMax = Vector2.one;
        buttonText.rectTransform.offsetMin = Vector2.zero;
        buttonText.rectTransform.offsetMax = Vector2.zero;

        var gameOverUI = panelGO.AddComponent<GameOverUI>();
        gameOverUI.panel = panelGO;
        gameOverUI.finalLayerText = finalText;
        gameOverUI.restartButton = button;
        // 씬에 비활성 상태로 저장하지 않는다: 비활성 오브젝트는 Awake()가 최초 SetActive(true) 호출 때
        // 동기적으로 실행되므로, GameOverUI.Awake()의 panel.SetActive(false)가 Show()의 활성화를 곧바로
        // 되돌려버린다. 대신 Awake()가 정상적으로 씬 시작 시 한 번 실행되도록 활성 상태로 두고 맡긴다.
        return gameOverUI;
    }

    // 게임 시작 시 플레이 화면(이미 회전 중인 낙하 링 등) 위에 반투명하게 겹쳐서 보여주는
    // 타이틀 + 시작 버튼 오버레이. 시작을 누르면 패널만 사라지고 뒤에 있던 플레이 화면을
    // 그대로 이어서 할 수 있다(별도 씬 전환 없음).
    static StartScreenUI BuildStartScreenUI(Transform canvasTransform, Color accentColor)
    {
        var panelGO = new GameObject("StartScreenPanel", typeof(RectTransform));
        panelGO.transform.SetParent(canvasTransform, false);
        var panelRT = panelGO.GetComponent<RectTransform>();
        panelRT.anchorMin = Vector2.zero;
        panelRT.anchorMax = Vector2.one;
        panelRT.offsetMin = Vector2.zero;
        panelRT.offsetMax = Vector2.zero;
        var panelImg = panelGO.AddComponent<Image>();
        panelImg.color = new Color(0f, 0f, 0f, 0.55f); // 반투명 — 뒤의 플레이 화면이 살짝 보임

        var titleText = CreateText(panelGO.transform, "TitleText", "링 스택", 56, TextAnchor.MiddleCenter);
        titleText.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        titleText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        titleText.rectTransform.anchoredPosition = new Vector2(0f, 120f);
        titleText.rectTransform.sizeDelta = new Vector2(900f, 160f);

        var buttonGO = new GameObject("StartButton", typeof(RectTransform));
        buttonGO.transform.SetParent(panelGO.transform, false);
        var buttonRT = buttonGO.GetComponent<RectTransform>();
        buttonRT.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRT.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRT.anchoredPosition = new Vector2(0f, -60f);
        buttonRT.sizeDelta = new Vector2(260f, 88f);
        var buttonImg = buttonGO.AddComponent<Image>();
        buttonImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f); // 버튼도 반투명
        var button = buttonGO.AddComponent<Button>();

        var buttonText = CreateText(buttonGO.transform, "Text", "시작", 34, TextAnchor.MiddleCenter);
        buttonText.rectTransform.anchorMin = Vector2.zero;
        buttonText.rectTransform.anchorMax = Vector2.one;
        buttonText.rectTransform.offsetMin = Vector2.zero;
        buttonText.rectTransform.offsetMax = Vector2.zero;

        var startScreenUI = panelGO.AddComponent<StartScreenUI>();
        startScreenUI.panel = panelGO;
        startScreenUI.startButton = button;
        // GameOverPanel과 달리 이 패널은 시작부터 활성 상태로 보여야 하므로 SetActive(false)를 하지 않는다
        // (StartScreenUI에는 그런 로직이 없음 — Show/Hide 없이 씬 시작 시 항상 켜져 있다가 버튼으로만 꺼짐).
        return startScreenUI;
    }

    static Font cachedKoreanFont;

    // 기본 내장 폰트(LegacyRuntime.ttf = Arial)는 한글 글리프가 없어서, WebGL 빌드에서
    // "가이드 ON" 같은 텍스트의 한글 부분이 통째로 안 보이는 문제가 있었다(에디터/데스크톱은
    // OS가 다이나믹 폰트를 대신 렌더링해줘서 안 드러남 — WebGL은 브라우저 샌드박스라 OS 폰트
    // 렌더링에 접근 불가). 한글이 포함된 텍스트를 위해 실제 폰트 파일을 에셋으로 임포트해서 쓴다.
    // 맑은 고딕(Windows 시스템 폰트)은 재배포 라이선스가 불명확해서, OFL 라이선스인
    // Noto Sans KR(Google)로 대체했다.
    static Font KoreanFont
    {
        get
        {
            if (cachedKoreanFont == null)
            {
                cachedKoreanFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NotoSansKR-VF.ttf");
            }
            return cachedKoreanFont != null ? cachedKoreanFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
    }

    static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = KoreanFont;
        text.fontSize = fontSize;
        text.alignment = anchor;
        text.color = Color.white;
        return text;
    }
}
