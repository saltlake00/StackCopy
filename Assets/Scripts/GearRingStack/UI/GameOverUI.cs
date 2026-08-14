using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameOverUI : MonoBehaviour
{
    public GameObject panel;
    public Text finalLayerText;
    public Button restartButton;

    void Awake()
    {
        panel.SetActive(false);
        restartButton.onClick.AddListener(Restart);
    }

    public void Show(int finalLayer)
    {
        finalLayerText.text = $"LAYER {finalLayer}";
        panel.SetActive(true);
    }

    void Restart()
    {
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.name);
    }
}
