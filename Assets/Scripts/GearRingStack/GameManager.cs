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
    }

    void OnDisable()
    {
        towerManager.OnLayerPlaced -= HandleLayerPlaced;
        towerManager.OnGameOver -= HandleGameOver;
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
        cameraRig.PlayGameOverReveal(towerManager.CurrentLayer, towerManager.layerHeight);
        gameOverUI.Show(towerManager.CurrentLayer);
    }
}
