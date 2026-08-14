using System.Collections;
using UnityEngine;

public class CameraRig : MonoBehaviour
{
    public float followOffsetY = 1.2f;
    public float followDistance = 4.5f;
    public float followSmoothTime = 0.25f;

    public float gameOverZoomDistance = 9f;
    public float gameOverOrbitSpeed = 12f;
    public float gameOverTransitionDuration = 1.4f;

    float targetFollowHeight;
    Vector3 followVelocity;
    bool inGameOverMode;

    void LateUpdate()
    {
        if (inGameOverMode) return;

        var targetPos = new Vector3(0f, targetFollowHeight + followOffsetY, -followDistance);
        transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref followVelocity, followSmoothTime);
        transform.LookAt(new Vector3(0f, targetFollowHeight + followOffsetY * 0.4f, 0f));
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
        var startPos = transform.position;
        float orbitAngle = 0f;
        float elapsed = 0f;

        while (elapsed < gameOverTransitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / gameOverTransitionDuration);
            orbitAngle += gameOverOrbitSpeed * Time.deltaTime;
            var dir = Quaternion.Euler(0f, orbitAngle, 0f) * Vector3.back;
            var targetPos = new Vector3(0f, midHeight, 0f) + dir * Mathf.Lerp(followDistance, gameOverZoomDistance, t);
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            transform.LookAt(new Vector3(0f, midHeight, 0f));
            yield return null;
        }

        // 리빌 종료 후에도 천천히 계속 돌며 톱니/줄무늬 패턴을 한 바퀴 보여준다.
        while (true)
        {
            orbitAngle += gameOverOrbitSpeed * 0.4f * Time.deltaTime;
            var dir = Quaternion.Euler(0f, orbitAngle, 0f) * Vector3.back;
            transform.position = new Vector3(0f, midHeight, 0f) + dir * gameOverZoomDistance;
            transform.LookAt(new Vector3(0f, midHeight, 0f));
            yield return null;
        }
    }
}
