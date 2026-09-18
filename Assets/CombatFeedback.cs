using System.Collections;
using UnityEngine;

// 타격감 연출 담당 (히트스톱 / 카메라 흔들림).
// 씬에 직접 배치할 필요 없음 - 처음 쓰일 때 자동 생성됨.
public class CombatFeedback : MonoBehaviour
{
    private static CombatFeedback instance;

    public static CombatFeedback Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("CombatFeedback (auto)");
                instance = go.AddComponent<CombatFeedback>();
            }
            return instance;
        }
    }

    private Coroutine hitStopRoutine;
    private Coroutine shakeRoutine;

    // 흔들림 기준 위치 - 흔들리는 도중에 다시 흔들려도 밀리지 않도록 따로 보관
    private Vector3 shakeBasePos;
    private bool isShaking = false;

    void Awake()
    {
        if (instance == null) instance = this;
    }

    // 맞는 순간 게임을 아주 짧게 정지
    public void HitStop(float duration)
    {
        if (duration <= 0f) return;
        if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
        hitStopRoutine = StartCoroutine(HitStopRoutine(duration));
    }

    IEnumerator HitStopRoutine(float duration)
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);   // timeScale 무시하고 실제 시간으로
        Time.timeScale = 1f;
        hitStopRoutine = null;
    }

    public void Shake(float strength, float duration)
    {
        if (strength <= 0f || Camera.main == null) return;

        Transform cam = Camera.main.transform;

        // 흔들리는 중이 아닐 때만 원래 위치를 기준으로 잡음
        // (이걸 안 하면 연타할수록 카메라가 원래 자리에서 밀려남)
        if (!isShaking) shakeBasePos = cam.localPosition;

        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        shakeRoutine = StartCoroutine(ShakeRoutine(cam, strength, duration));
    }

    IEnumerator ShakeRoutine(Transform cam, float strength, float duration)
    {
        isShaking = true;
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;   // 히트스톱 중에도 흔들려야 함
            Vector2 offset = Random.insideUnitCircle * strength;
            cam.localPosition = shakeBasePos + new Vector3(offset.x, offset.y, 0f);
            yield return null;
        }

        cam.localPosition = shakeBasePos;   // 항상 원래 자리로 복귀
        isShaking = false;
        shakeRoutine = null;
    }
}
