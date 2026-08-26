using UnityEngine;
using UnityEngine.UI;

// CanvasScaler의 matchWidthOrHeight를 고정값으로 두면, 기준 해상도(세로 1080x1920)와
// 실제 화면 비율이 크게 다를 때 — 특히 itch.io 임베드나 데스크톱 브라우저 같은 가로 화면 —
// UI가 과하게 커지거나 위/아래로 잘려나갈 수 있다. 화면이 기준보다 가로로 넓으면 세로
// 기준으로, 세로로 좁으면 가로 기준으로 맞춰서 항상 화면 안에 다 들어오게 한다.
[RequireComponent(typeof(CanvasScaler))]
public class CanvasAspectScaler : MonoBehaviour
{
    CanvasScaler scaler;

    void Awake()
    {
        scaler = GetComponent<CanvasScaler>();
        Apply();
    }

    void Apply()
    {
        float refAspect = scaler.referenceResolution.x / scaler.referenceResolution.y;
        float screenAspect = (float)Screen.width / Screen.height;
        scaler.matchWidthOrHeight = screenAspect < refAspect ? 0f : 1f;
    }

#if UNITY_EDITOR
    void Update()
    {
        // 에디터에서 Game 뷰 크기를 드래그로 바꿔가며 바로 확인할 수 있도록.
        Apply();
    }
#endif
}
