using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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

        var steelMat = CreateMaterial("SteelBody", new Color(0.66f, 0.70f, 0.75f));
        var accentMat = CreateMaterial("AccentRing", new Color(0.18f, 0.9f, 0.77f));

        var lightGO = new GameObject("Directional Light");
        var light = lightGO.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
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

        var basePlatform = new GameObject("BasePlatform");
        basePlatform.transform.SetParent(towerRoot.transform, false);
        basePlatform.transform.localPosition = new Vector3(0f, -towerManager.layerHeight, 0f);
        var basePlatformMF = basePlatform.AddComponent<MeshFilter>();
        var basePlatformMR = basePlatform.AddComponent<MeshRenderer>();
        basePlatformMR.sharedMaterial = steelMat;
        basePlatformMF.sharedMesh = GearRingMeshBuilder.BuildMesh(RingSlotUtil.BuildFullCircle(), new GearRingMeshBuilder.RingParams
        {
            outerRadius = towerManager.outerRadius,
            innerRadius = towerManager.innerRadius,
            height = towerManager.layerHeight
        });

        var camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        camGO.AddComponent<Camera>();
        camGO.AddComponent<AudioListener>();
        var cameraRig = camGO.AddComponent<CameraRig>();
        camGO.transform.position = new Vector3(0f, 1.2f, -4.5f);

        var canvasGO = new GameObject("Canvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        canvasGO.AddComponent<GraphicRaycaster>();

        var eventSystemGO = new GameObject("EventSystem");
        eventSystemGO.AddComponent<EventSystem>();
        eventSystemGO.AddComponent<InputSystemUIInputModule>();

        var hud = BuildHud(canvasGO.transform);
        var gameOverUI = BuildGameOverUI(canvasGO.transform);

        var gmGO = new GameObject("GameManager");
        var gm = gmGO.AddComponent<GameManager>();
        gm.towerManager = towerManager;
        gm.hud = hud;
        gm.gameOverUI = gameOverUI;
        gm.cameraRig = cameraRig;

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
        var path = $"{MaterialFolder}/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader) { color = color };
        // 커스텀 메시 와인딩을 실제 플레이 테스트로 아직 검증하지 못했으므로 안전하게 양면 렌더링으로 시작한다.
        mat.SetFloat("_Cull", 0f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static HudUI BuildHud(Transform canvasTransform)
    {
        var hudGO = new GameObject("HUD", typeof(RectTransform));
        hudGO.transform.SetParent(canvasTransform, false);
        var hud = hudGO.AddComponent<HudUI>();

        var layerText = CreateText(hudGO.transform, "LayerText", "0", 64, TextAnchor.MiddleCenter);
        var layerRT = layerText.rectTransform;
        layerRT.anchorMin = new Vector2(0.5f, 1f);
        layerRT.anchorMax = new Vector2(0.5f, 1f);
        layerRT.anchoredPosition = new Vector2(0f, -90f);
        layerRT.sizeDelta = new Vector2(400f, 100f);

        var comboGO = new GameObject("ComboGroup", typeof(RectTransform));
        comboGO.transform.SetParent(hudGO.transform, false);
        var comboGroup = comboGO.AddComponent<CanvasGroup>();
        comboGroup.alpha = 0f;
        var comboRT = comboGO.GetComponent<RectTransform>();
        comboRT.anchorMin = new Vector2(0.5f, 1f);
        comboRT.anchorMax = new Vector2(0.5f, 1f);
        comboRT.anchoredPosition = new Vector2(0f, -210f);
        comboRT.sizeDelta = new Vector2(400f, 60f);

        var comboText = CreateText(comboGO.transform, "ComboText", "PERFECT x0", 32, TextAnchor.MiddleCenter);
        comboText.rectTransform.anchorMin = Vector2.zero;
        comboText.rectTransform.anchorMax = Vector2.one;
        comboText.rectTransform.offsetMin = Vector2.zero;
        comboText.rectTransform.offsetMax = Vector2.zero;
        comboText.color = new Color(1f, 0.7f, 0.22f);

        hud.layerText = layerText;
        hud.comboText = comboText;
        hud.comboGroup = comboGroup;
        return hud;
    }

    static GameOverUI BuildGameOverUI(Transform canvasTransform)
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
        buttonImg.color = new Color(0.18f, 0.9f, 0.77f);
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

    static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.alignment = anchor;
        text.color = Color.white;
        return text;
    }
}
