using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public TowerManager towerManager;
    public HudUI hud;
    public GameOverUI gameOverUI;
    public StartScreenUI startScreenUI;
    public CameraRig cameraRig;

    const string GuidePrefKey = "GearRingStack_ShowAlignmentGuide";

    enum State { WaitingToStart, Playing, GameOver }
    State state = State.WaitingToStart;
    int combo;
    int lastTapHandledFrame = -1;

    // static이라 씬 리로드(재시작)에도 값이 유지된다 — 앱을 새로 켰을 때(도메인 리로드)만 초기화되므로,
    // "한 번이라도 시작 버튼을 눌렀다면 이후 게임오버->재시작에서는 시작 화면을 다시 안 보여준다"에 딱 맞는다.
    static bool hasStartedOnce;

    void OnEnable()
    {
        towerManager.OnLayerPlaced += HandleLayerPlaced;
        towerManager.OnGameOver += HandleGameOver;
        startScreenUI.OnStartPressed += HandleStartPressed;
        // 에디터(씬 빌드) 시점에 AddListener로 걸어둔 버튼 클릭 리스너는 "런타임(비영속)" 리스너라
        // 씬이 저장/리로드되면 사라진다 — 재시작(씬 리로드) 후에도 항상 정상 동작하도록,
        // 이벤트 구독과 마찬가지로 매번 Play 시작 시 여기서 직접 건다.
        hud.guideToggleButton.onClick.AddListener(ToggleAlignmentGuide);
        // 가이드 온오프 설정은 재시작(씬 리로드)/재실행 후에도 유지되도록 PlayerPrefs에 저장해둔다.
        towerManager.showAlignmentMarker = PlayerPrefs.GetInt(GuidePrefKey, 1) == 1;
        hud.SetGuideButtonState(towerManager.showAlignmentMarker);

        if (hasStartedOnce)
        {
            // 게임오버 후 재시작(씬 리로드)한 경우 — 처음 앱을 켰을 때만 보여줘야 하는
            // 시작 화면을 건너뛰고 바로 플레이 상태로 진입한다.
            startScreenUI.Skip();
            state = State.Playing;
        }
    }

    // HUD의 가이드 온오프 버튼에서 호출됨.
    public void ToggleAlignmentGuide()
    {
        towerManager.showAlignmentMarker = !towerManager.showAlignmentMarker;
        hud.SetGuideButtonState(towerManager.showAlignmentMarker);
        PlayerPrefs.SetInt(GuidePrefKey, towerManager.showAlignmentMarker ? 1 : 0);
        PlayerPrefs.Save();
    }

    void HandleStartPressed()
    {
        hasStartedOnce = true;
        state = State.Playing;
    }

    void OnDisable()
    {
        towerManager.OnLayerPlaced -= HandleLayerPlaced;
        towerManager.OnGameOver -= HandleGameOver;
        startScreenUI.OnStartPressed -= HandleStartPressed;
        hud.guideToggleButton.onClick.RemoveListener(ToggleAlignmentGuide);
    }

    static readonly List<RaycastResult> raycastResults = new List<RaycastResult>();

    void Update()
    {
        if (WasTapPressedThisFrame(out var pos))
        {
            // 원시 입력 폴링은 화면 어디를 눌렀는지 상관없이 무조건 탭으로 처리하기 때문에,
            // 가이드 온오프 버튼처럼 TapCatcher보다 위에 있는 실제 UI를 누른 경우까지
            // 게임 드롭으로 처리돼버리는 문제가 있었다 — 누른 위치에 TapCatcher가 아닌
            // 다른 UI가 있으면(=버튼 등을 누른 것) 게임 탭으로 취급하지 않는다.
            if (!IsPointerOverInteractiveUI(pos))
            {
                OnTap();
            }
        }
    }

    // TapCatcher(전체 화면 UI)에서도 호출되는 진입점 — 원시 입력 폴링이 놓친 탭까지
    // EventSystem 경로로 한 번 더 받아 특정 상황에서 탭이 씹히는 것을 방지한다.
    // 같은 탭이 두 경로 모두에서 들어오면 한 프레임에 TryDrop이 두 번 불려 층이 두 개씩
    // 쌓이는 문제가 있었어서, 프레임당 한 번만 처리되도록 막는다.
    public void OnTap()
    {
        if (state != State.Playing) return;
        if (lastTapHandledFrame == Time.frameCount) return;
        lastTapHandledFrame = Time.frameCount;
        towerManager.TryDrop();
    }

    bool WasTapPressedThisFrame(out Vector2 position)
    {
        position = default;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            position = Mouse.current.position.ReadValue();
            return true;
        }
        if (Touchscreen.current == null) return false;

        var touches = Touchscreen.current.touches;
        for (int i = 0; i < touches.Count; i++)
        {
            if (touches[i].press.wasPressedThisFrame)
            {
                position = touches[i].position.ReadValue();
                return true;
            }
        }
        return false;
    }

    // TapCatcher는 항상 전체 화면을 덮고 있으므로 무시하고, 그 외의(버튼 등) UI가
    // 눌린 위치에 있으면 true를 반환한다.
    bool IsPointerOverInteractiveUI(Vector2 position)
    {
        if (EventSystem.current == null) return false;
        var pointerData = new PointerEventData(EventSystem.current) { position = position };
        raycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, raycastResults);
        foreach (var result in raycastResults)
        {
            if (result.gameObject.GetComponent<TapCatcher>() != null) continue;
            return true;
        }
        return false;
    }

    void HandleLayerPlaced(int layer, TowerManager.JudgementResult result)
    {
        combo = result == TowerManager.JudgementResult.Perfect ? combo + 1 : 0;
        hud.SetLayer(layer);
        hud.ShowCombo(result == TowerManager.JudgementResult.Perfect, combo);
        cameraRig.SetFollowHeight(layer * towerManager.layerHeight);
    }

    void HandleGameOver()
    {
        state = State.GameOver;
        float capRimRadius = towerManager.outerRadius * towerManager.capOuterRadiusMultiplier;
        cameraRig.PlayGameOverReveal(towerManager.CurrentLayer, towerManager.layerHeight, capRimRadius);
        gameOverUI.Show(towerManager.CurrentLayer);
    }
}
