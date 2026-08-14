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
    public void OnTap()
    {
        if (state != State.Playing) return;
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
