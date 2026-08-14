using System.Collections;
using UnityEngine;

// 원본 Stack류 게임처럼 원근 왜곡 없는 아이소메트릭(오소그래픽) 시점을 사용한다.
// 플레이 중엔 항상 수직(롤 없음)으로 유지하고, 게임오버 리빌에서만 살짝 비스듬한
// 트위스트(더치 앵글)를 추가해 연출한다.
public class CameraRig : MonoBehaviour
{
    public float pitchAngle = 32f;
    public float yawAngle = 45f;
    public float viewDistance = 10f;
    public float followOffsetY = -0.6f;
    public float orthographicSize = 5.5f;
    public float followSmoothTime = 0.25f;

    public float gameOverRollAngle = 15f; // 게임오버 리빌에서만 적용되는 트위스트
    public float gameOverOrthographicSize = 9f; // 덮개 바퀴 림까지 전부 들어오도록 크게 잡음
    public float gameOverOrbitSpeed = 12f;
    public float gameOverTransitionDuration = 1.4f;

    Camera cam;
    float targetFollowHeight;
    Vector3 followVelocity;
    bool inGameOverMode;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthographicSize;

        // 씬에 배치된 초기 트랜스폼 값과 무관하게, 시작하자마자 실제 팔로우 목표 위치로
        // 바로 스냅한다 — 그렇지 않으면 첫 프레임에 엉뚱한 위치에서 SmoothDamp로
        // 미끄러져 들어오는 게 눈에 띈다.
        var rot = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        var lookAtPoint = new Vector3(0f, targetFollowHeight + followOffsetY, 0f);
        transform.position = lookAtPoint - rot * Vector3.forward * viewDistance;
        transform.rotation = rot;
    }

    void LateUpdate()
    {
        if (inGameOverMode) return;

        var rot = Quaternion.Euler(pitchAngle, yawAngle, 0f);
        var lookAtPoint = new Vector3(0f, targetFollowHeight + followOffsetY, 0f);
        var targetPos = lookAtPoint - rot * Vector3.forward * viewDistance;

        transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref followVelocity, followSmoothTime);
        transform.rotation = rot;
        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, orthographicSize, Time.deltaTime * 4f);
    }

    public void SetFollowHeight(float height)
    {
        targetFollowHeight = height;
    }

    public void PlayGameOverReveal(int finalLayer, float layerHeight)
    {
        inGameOverMode = true;
        StopAllCoroutines();
        StartCoroutine(GameOverRevealRoutine(finalLayer, layerHeight));
    }

    IEnumerator GameOverRevealRoutine(int finalLayer, float layerHeight)
    {
        float midHeight = finalLayer * layerHeight * 0.5f;
        var lookAt = new Vector3(0f, midHeight, 0f);
        var startPos = transform.position;
        float startOrtho = cam.orthographicSize;
        float orbitYaw = yawAngle;
        float elapsed = 0f;

        while (elapsed < gameOverTransitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / gameOverTransitionDuration);
            orbitYaw += gameOverOrbitSpeed * Time.deltaTime;
            var rot = Quaternion.Euler(pitchAngle, orbitYaw, gameOverRollAngle);
            var targetPos = lookAt - rot * Vector3.forward * viewDistance;

            transform.position = Vector3.Lerp(startPos, targetPos, t);
            transform.rotation = rot;
            cam.orthographicSize = Mathf.Lerp(startOrtho, gameOverOrthographicSize, t);
            yield return null;
        }

        // 리빌 종료 후에도 천천히 계속 돌며 톱니/줄무늬 패턴을 한 바퀴 보여준다.
        while (true)
        {
            orbitYaw += gameOverOrbitSpeed * 0.4f * Time.deltaTime;
            var rot = Quaternion.Euler(pitchAngle, orbitYaw, gameOverRollAngle);
            transform.position = lookAt - rot * Vector3.forward * viewDistance;
            transform.rotation = rot;
            yield return null;
        }
    }
}
