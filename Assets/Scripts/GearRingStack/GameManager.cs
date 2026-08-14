using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public TowerManager towerManager;
    public HudUI hud;
    public GameOverUI gameOverUI;
    public CameraRig cameraRig;

    enum State { Playing, GameOver }
    State state = State.Playing;
    int combo;
    int lastTapHandledFrame = -1;

    void OnEnable()
    {
        towerManager.OnLayerPlaced += HandleLayerPlaced;
        towerManager.OnGameOver += HandleGameOver;
        // 에디터(씬 빌드) 시점에 AddListener로 걸어둔 버튼 클릭 리스너는 "런타임(비영속)" 리스너라
        // 씬이 저장/리로드되면 사라진다 — 재시작(씬 리로드) 후에도 항상 정상 동작하도록,
        // 이벤트 구독과 마찬가지로 매번 Play 시작 시 여기서 직접 건다.
        hud.guideToggleButton.onClick.AddListener(ToggleAlignmentGuide);
        hud.SetGuideButtonState(towerManager.showAlignmentMarker);
    }

    // HUD의 가이드 온오프 버튼에서 호출됨.
    public void ToggleAlignmentGuide()
    {
        towerManager.showAlignmentMarker = !towerManager.showAlignmentMarker;
        hud.SetGuideButtonState(towerManager.showAlignmentMarker);
    }

    void OnDisable()
    {
        towerManager.OnLayerPlaced -= HandleLayerPlaced;
        towerManager.OnGameOver -= HandleGameOver;
        hud.guideToggleButton.onClick.RemoveListener(ToggleAlignmentGuide);
    }

    void Update()
    {
        if (WasTapPressedThisFrame())
        {
            OnTap();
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

    bool WasTapPressedThisFrame()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Touchscreen.current == null) return false;

        var touches = Touchscreen.current.touches;
        for (int i = 0; i < touches.Count; i++)
        {
            if (touches[i].press.wasPressedThisFrame) return true;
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
