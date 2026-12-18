using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 타격감 연출 담당 (히트스톱 / 카메라 흔들림 / 효과음 / KO 슬로모션).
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

    [Header("KO 연출")]
    public float koFreeze = 0.25f;     // 마지막 한 방에 화면 정지 (실제 시간)
    public float koSlowScale = 0.3f;   // 그 뒤 슬로모션 속도
    public float koSlowTime = 1.0f;    // 슬로모션 지속 (실제 시간)

    private Coroutine hitStopRoutine;
    private Coroutine shakeRoutine;
    private Coroutine koRoutine;
    private AudioSource audioSource;
    private List<GameObject> koHideList = new List<GameObject>();

    // 흔들림 기준 위치 - 흔들리는 도중에 다시 흔들려도 밀리지 않도록 따로 보관
    private Vector3 shakeBasePos;
    private bool isShaking = false;

    public bool IsKOPlaying { get { return koRoutine != null; } }

    void Awake()
    {
        if (instance == null) instance = this;
    }

    // 히트스톱/KO 도중에 이 오브젝트가 꺼지거나 사라지면(씬 재시작 등)
    // timeScale이 0인 채로 남아 게임 전체가 멈추는 사고 방지
    void OnDisable()
    {
        if (hitStopRoutine != null || koRoutine != null)
        {
            Time.timeScale = 1f;
            hitStopRoutine = null;
            koRoutine = null;
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------------- 효과음 ----------------
    public void PlaySound(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.PlayOneShot(clip, volume);
    }

    // ---------------- 히트스톱 ----------------
    // 맞는 순간 게임을 아주 짧게 정지
    public void HitStop(float duration)
    {
        if (duration <= 0f) return;
        if (koRoutine != null) return;    // KO 연출이 우선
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

    // ---------------- KO ----------------
    // 정지 -> 슬로모션 -> 원래 속도 -> 쓰러진 쪽 숨기기
    public void KO(GameObject loser)
    {
        if (loser != null && !koHideList.Contains(loser)) koHideList.Add(loser);
        if (koRoutine != null) return;   // 동시 KO면 같이 처리

        if (hitStopRoutine != null)
        {
            StopCoroutine(hitStopRoutine);
            hitStopRoutine = null;
        }
        Shake(0.25f, 0.35f);
        koRoutine = StartCoroutine(KORoutine());
    }

    IEnumerator KORoutine()
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(koFreeze);

        Time.timeScale = koSlowScale;
        yield return new WaitForSecondsRealtime(koSlowTime);

        Time.timeScale = 1f;
        foreach (GameObject go in koHideList)
            if (go != null) go.SetActive(false);
        koHideList.Clear();
        koRoutine = null;
    }

    // ---------------- 카메라 흔들림 ----------------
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
