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

    // 게임오버 후 재시작처럼 시작 화면을 다시 보여줄 필요가 없을 때, 이벤트를 발행하지 않고
    // 패널만 조용히 감춘다(호출한 쪽이 이미 상태 전환을 직접 처리하므로 중복 호출 방지).
    public void Skip()
    {
        panel.SetActive(false);
    }
}
