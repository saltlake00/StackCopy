using UnityEngine;
using UnityEngine.EventSystems;

// GameManager의 Mouse/Touchscreen 직접 폴링과 별개로, EventSystem을 통한 탭도 함께 받아
// 특정 상황(포커스, 입력 이벤트 누락 등)에서 탭이 씹히는 것을 방지하는 이중 안전장치.
public class TapCatcher : MonoBehaviour, IPointerDownHandler
{
    public GameManager gameManager;

    public void OnPointerDown(PointerEventData eventData)
    {
        gameManager.OnTap();
    }
}
