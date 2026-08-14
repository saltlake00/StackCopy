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
    public float heightToSizeFactor = 1.15f; // 타워가 높아질수록 이 비율로 orthographicSize도 같이 키워, 층이 아무리 쌓여도 바닥의 큰 덮개 림까지 화면에 다 들어오게 한다.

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
        // 플레이 중에는 층수와 무관하게 항상 같은 줌 비율을 유지하고, 줌아웃은 게임오버
        // 리빌에서 완성된 타워를 보여줄 때만 한다(ComputeOrthoSizeForHeight는 그때만 사용).
        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, orthographicSize, Time.deltaTime * 4f);
    }

    public void SetFollowHeight(float height)
    {
        targetFollowHeight = height;
    }

    // 타워가 높아질수록 기본 크기에 비례해서 더 줌아웃시켜, 항상 바닥의 큰 덮개 림과
    // 현재 쌓고 있는 꼭대기가 함께 화면에 들어오게 한다.
    float ComputeOrthoSizeForHeight(float topY)
    {
        // 기준 크기(orthographicSize)는 낮은 타워에서 바닥의 큰 덮개 림을 기준으로 잡은 값이라,
        // 그보다 작아지지 않게 유지하면서 타워가 실제로 그 크기를 넘어설 만큼 높아진 경우에만
        // 비율(heightToSizeFactor)에 따라 추가로 줌아웃한다.
        float heightBasedSize = heightToSizeFactor * (Mathf.Max(0f, topY) - followOffsetY);
        return Mathf.Max(orthographicSize, heightBasedSize);
    }

    public void PlayGameOverReveal(int finalLayer, float layerHeight, float subjectRadius)
    {
        inGameOverMode = true;
        StopAllCoroutines();
        StartCoroutine(GameOverRevealRoutine(finalLayer, layerHeight, subjectRadius));
    }

    IEnumerator GameOverRevealRoutine(int finalLayer, float layerHeight, float subjectRadius)
    {
        float topY = finalLayer * layerHeight;
        float midHeight = topY * 0.5f;
        var lookAt = new Vector3(0f, midHeight, 0f);
        var startPos = transform.position;
        float startOrtho = cam.orthographicSize;
        // 층수가 많아 타워가 높을수록(topY 큼) 덮개 림까지 다 보이는 기준 크기(gameOverOrthographicSize)에
        // 추가로 더 줌아웃해야 한다 — 평소 플레이 중 줌아웃 공식과 같은 비율을 그대로 적용하되,
        // 게임오버 리빌 전용 여유분(gameOverOrthographicSize - orthographicSize)만큼 더 크게 잡는다.
        float verticalOrtho = Mathf.Max(gameOverOrthographicSize, ComputeOrthoSizeForHeight(topY) + (gameOverOrthographicSize - orthographicSize));
        // 세로 기준 크기만으로는 부족할 수 있다 — 세로로 긴 폰 화면(가로세로 비율이 1보다 작음)에서는
        // 가로 방향 여유가 훨씬 좁아서, 덮개 림처럼 반지름이 큰 구조가 리빌 중 카메라 롤/오빗에 따라
        // 화면 좌우로 잘려나가는 문제가 있었다(오소그래픽에서 가로 반폭 = orthographicSize * aspect).
        // 롤 각도와 무관하게 항상 다 들어오도록, 림 반지름을 가로 기준으로도 만족시키는 크기를 함께 구한다.
        float horizontalOrtho = subjectRadius / Mathf.Max(0.01f, cam.aspect);
        float targetOrtho = Mathf.Max(verticalOrtho, horizontalOrtho) * 1.05f; // 약간의 여유분
        // 평소 플레이용 viewDistance(10)는 타워가 아주 높아지면 턱없이 부족하다 — 덮개 림처럼
        // lookAt(타워 중앙)에서 한참 떨어진 지점이, 오빗/롤 각도에 따라 카메라 "뒤쪽"(로컬 -Z)으로
        // 넘어가 렌더링 자체에서 잘려나가는 문제가 있었다(오소그래픽이라 거리가 멀어져도 화면상
        // 크기는 변하지 않으므로, 안전하게 멀리 두는 것만으로 해결 가능).
        float revealViewDistance = Mathf.Max(viewDistance, targetOrtho * 2f);
        float orbitYaw = yawAngle;
        float elapsed = 0f;
        var startRot = transform.rotation;

        while (elapsed < gameOverTransitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / gameOverTransitionDuration);
            orbitYaw += gameOverOrbitSpeed * Time.deltaTime;
            var rot = Quaternion.Euler(pitchAngle, orbitYaw, gameOverRollAngle);
            float dist = Mathf.Lerp(viewDistance, revealViewDistance, t);
            var targetPos = lookAt - rot * Vector3.forward * dist;

            // 회전(롤+오빗)을 t=0에서 즉시 다 적용해버리면, 아직 줌아웃(orthographicSize)이
            // 다 안 된 시점에 이미 기울어진 채로 보여서 거대 덮개 림이 화면 밖으로 잘려나가
            // 보이는 구간이 생긴다 — 위치처럼 회전도 같은 t로 부드럽게 보간해서 줌아웃과 함께 진행되게 한다.
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            transform.rotation = Quaternion.Lerp(startRot, rot, t);
            cam.orthographicSize = Mathf.Lerp(startOrtho, targetOrtho, t);
            yield return null;
        }

        // 리빌 종료 후에도 천천히 계속 돌며 톱니/줄무늬 패턴을 한 바퀴 보여준다.
        while (true)
        {
            orbitYaw += gameOverOrbitSpeed * 0.4f * Time.deltaTime;
            var rot = Quaternion.Euler(pitchAngle, orbitYaw, gameOverRollAngle);
            transform.position = lookAt - rot * Vector3.forward * revealViewDistance;
            transform.rotation = rot;
            yield return null;
        }
    }
}
