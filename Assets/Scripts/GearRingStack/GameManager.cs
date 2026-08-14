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
        if (state != State.Playing) return;
        if (WasTapPressedThisFrame())
        {
            towerManager.TryDrop();
        }
    }

    bool WasTapPressedThisFrame()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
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
