using System;
using UnityEngine;
using UnityEngine.UI;

public class StartScreenUI : MonoBehaviour
{
    public GameObject panel;
    public Button startButton;

    public event Action OnStartPressed;

    void Awake()
    {
        startButton.onClick.AddListener(HandleStart);
    }

    void HandleStart()
    {
        panel.SetActive(false);
        OnStartPressed?.Invoke();
    }
}
