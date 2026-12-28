using System.Collections;
using UnityEngine;

// 잡기 실행 담당. 플레이어든 적이든 이 컴포넌트만 붙이면 잡기를 쓸 수 있음.
// 붙잡기 -> 끌어당김 -> 데미지 -> 던지기 순으로 진행.
public class GrabHandler : MonoBehaviour
{
    [Header("잡기 판정")]
    [Tooltip("잡을 수 있는 대상 레이어. Nothing이면 모든 레이어에서 찾음 (자기 자신·트리거는 자동 제외)")]
    public LayerMask targetLayer;

    private Coroutine grabRoutine;
    private CombatantState myState;

    // 붙잡고 있는 상대 정보
    private CombatantState heldVictim;
    private Rigidbody2D heldVictimRb;
    private RigidbodyType2D heldVictimOriginalBody;
    private bool lastFacingRight = true;

    private bool inStartup = false;

    // 프레임 정보 (상대 AI의 딜캐 판단용)
    public bool InRecovery { get; private set; }   // 실패/성공 후딜 중
    public float FreeAt { get; private set; }      // 다시 움직일 수 있는 시각

    public bool IsGrabbing { get { return grabRoutine != null; } }
    public bool InStartup { get { return grabRoutine != null && inStartup; } }       // 손 뻗는 중
    public bool IsHolding { get { return grabRoutine != null && heldVictim != null; } } // 붙잡고 있는 중

    // 다른 잡기로 바꿔도 되는 구간 (실패 후딜·성공 후딜에선 불가)
    public bool CanBeUpgraded { get { return InStartup || IsHolding; } }

    void Start()
    {
        myState = GetComponent<CombatantState>();
    }

    void OnDisable()
    {
        // 잡은 채로 오브젝트가 꺼지면 상대가 영원히 묶이므로 반드시 풀어줌
        ReleaseVictim(0f, 0f, 0f, lastFacingRight);
        grabRoutine = null;
        inStartup = false;
    }

    // 주인공의 잡기면 점수 명중률에 셈. 손 뻗는 도중 다른 잡기로 바꾸면 결과가 안 나오니 세지 않음
    void CountForScore(bool landed)
    {
        if (CompareTag("Player")) ScoreTracker.PlayerTried(landed);
    }

    public void StartGrab(GrabData data, bool facingRight)
    {
        if (IsGrabbing) return;
        InRecovery = false;
        FreeAt = Time.time + data.startup + data.whiffRecovery;
        grabRoutine = StartCoroutine(GrabRoutine(data, facingRight));
    }

    public void CancelGrab()
    {
        if (grabRoutine != null)
        {
            StopCoroutine(grabRoutine);
            grabRoutine = null;
        }
        inStartup = false;
        InRecovery = false;
        ReleaseVictim(0f, 0f, 0f, lastFacingRight);
    }

    // 몸(트리거가 아닌 콜라이더) 찾기
    public static Collider2D GetBody(Transform t)
    {
        foreach (Collider2D c in t.GetComponents<Collider2D>())
            if (!c.isTrigger) return c;
        return null;
    }

    // 잡기 판정 영역: 내 몸 앞 끝에서 reach만큼 앞까지의 상자 (높이는 내 몸 높이).
    // 몸 크기와 상관없이 "몸과 몸 사이 간격"으로 판정 + 등 뒤는 안 잡힘
    public static void GetGrabBox(Transform owner, bool facingRight, float reach,
                                  out Vector2 center, out Vector2 size)
    {
        float dir = facingRight ? 1f : -1f;
        Vector2 c = owner.position;
        float halfW = HitBox.DesignHalfWidth;
        float height = 1f;

        Collider2D body = GetBody(owner);
        if (body != null)
        {
            c = body.bounds.center;
            halfW = body.bounds.extents.x;
            height = body.bounds.size.y;
        }

        float w = Mathf.Max(reach, 0.02f);
        center = new Vector2(c.x + dir * (halfW + w * 0.5f), c.y);
        size = new Vector2(w, height * 0.9f);
    }

    // 잡을 수 있는 상대 찾기 (자기 자신, 트리거(히트박스 등), 땅처럼 상태가 없는 것은 제외)
    Collider2D FindVictim(GrabData data, bool facingRight)
    {
        Vector2 center, size;
        GetGrabBox(transform, facingRight, data.reach, out center, out size);

        int mask = (targetLayer.value == 0) ? Physics2D.AllLayers : targetLayer.value;
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, mask);

        foreach (Collider2D c in hits)
        {
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<CombatantState>() == null &&
                c.GetComponentInParent<Health>() == null) continue;
            Health h = c.GetComponentInParent<Health>();
            if (h != null && h.IsDead) continue;   // 쓰러진 상대는 못 잡음
            CombatantState cs = c.GetComponentInParent<CombatantState>();
            if (cs != null && cs.IsGrabImmune) continue;   // 방금 던져진 상대는 못 잡음
            if (cs != null && cs.InBlockStun) continue;    // 막는 중 경직엔 못 잡음 (막자마자 피할 수 없는 잡기 방지)
            return c;
        }
        return null;
    }

    IEnumerator GrabRoutine(GrabData data, bool facingRight)
    {
        lastFacingRight = facingRight;
        Debug.Log(data.grabName + " 시도!");

        // ---------- 1. 선딜 ----------
        inStartup = true;
        yield return new WaitForSeconds(data.startup);
        inStartup = false;

        // ---------- 2. 잡기 판정 ----------
        Collider2D found = FindVictim(data, facingRight);

        if (found == null)
        {
            Debug.Log(data.grabName + " 실패! 거리 부족 (약공 확정 위험)");
            CountForScore(false);
            InRecovery = true;
            FreeAt = Time.time + data.whiffRecovery;
            yield return new WaitForSeconds(data.whiffRecovery);
            InRecovery = false;
            grabRoutine = null;
            yield break;
        }

        CombatantState victim = found.GetComponentInParent<CombatantState>();
        Health victimHealth = found.GetComponentInParent<Health>();

        // 앉기로 회피 (기획서 4.3: 잡기는 앉기에 막힘)
        if (victim != null && victim.isCrouching)
        {
            Debug.Log(data.grabName + " 실패! 상대가 앉아서 피함 (강공 확정 위험)");
            CountForScore(false);
            InRecovery = true;
            FreeAt = Time.time + data.crouchDodgeRecovery;
            yield return new WaitForSeconds(data.crouchDodgeRecovery);
            InRecovery = false;
            grabRoutine = null;
            yield break;
        }

        // 이미 다른 쪽에 잡혀있는 상대는 못 잡음
        if (victim != null && victim.isGrabbed)
        {
            CountForScore(false);
            InRecovery = true;
            FreeAt = Time.time + data.whiffRecovery;
            yield return new WaitForSeconds(data.whiffRecovery);
            InRecovery = false;
            grabRoutine = null;
            yield break;
        }

        // ---------- 3. 붙잡기 성공 ----------
        Debug.Log(data.grabName + " 성공! 붙잡았다");
        CountForScore(true);

        if (victim != null)
        {
            heldVictim = victim;
            victim.BeginGrabbed(transform);

            // 붙잡아 둘 위치: 몸 끝끼리 holdGap만큼 떨어진 곳, 높이는 상대 원래 높이 유지
            // (높이를 내 기준으로 맞추면 키 큰 상대가 땅에 박힘)
            Collider2D myBody = GetBody(transform);
            Collider2D victimBody = GetBody(victim.transform);
            float myHalf = (myBody != null) ? myBody.bounds.extents.x : HitBox.DesignHalfWidth;
            float victimHalf = (victimBody != null) ? victimBody.bounds.extents.x : HitBox.DesignHalfWidth;
            float holdDistance = myHalf + victimHalf + data.holdGap;
            float holdY = victim.transform.position.y + data.holdHeightOffset;

            heldVictimRb = victim.GetComponent<Rigidbody2D>();
            if (heldVictimRb != null)
            {
                heldVictimOriginalBody = heldVictimRb.bodyType;
                heldVictimRb.linearVelocity = Vector2.zero;
                // Kinematic으로 바꿔야 중력/물리에 안 휘둘리고 내가 위치를 잡을 수 있음
                heldVictimRb.bodyType = RigidbodyType2D.Kinematic;
            }

            CombatFeedback.Instance.HitStop(data.catchHitStop);
            CombatFeedback.Instance.PlaySound(data.catchSound);

            // ---------- 4. 끌어당겨 붙잡고 있기 ----------
            float t = 0f;
            while (t < data.holdDuration)
            {
                t += Time.deltaTime;

                if (heldVictim == null) break;
                if (myState != null && myState.IsStunned) break;  // 내가 맞으면 놓침

                float dir = facingRight ? 1f : -1f;
                Vector3 holdPos = new Vector3(transform.position.x + dir * holdDistance, holdY,
                                              heldVictim.transform.position.z);

                // 순간이동이 아니라 끌려오는 느낌
                heldVictim.transform.position =
                    Vector3.Lerp(heldVictim.transform.position, holdPos, 20f * Time.deltaTime);

                // 붙잡힌 동안은 계속 행동 불가 상태 유지
                heldVictim.ApplyStun(0.2f);

                yield return null;
            }

            // ---------- 5. 마무리: 데미지 + 던지기 ----------
            if (heldVictim != null)
            {
                if (victimHealth != null) victimHealth.TakeGrabDamage(data.damage);

                CombatFeedback.Instance.HitStop(data.finishHitStop);
                CombatFeedback.Instance.Shake(data.shake, 0.15f);
                CombatFeedback.Instance.PlaySound(data.finishSound);

                ReleaseVictim(data.throwForce, data.throwUp, data.throwStun, facingRight);
            }
        }
        else
        {
            // CombatantState가 없는 대상 (단순 더미 등) - 잡지는 못하고 데미지만
            if (victimHealth != null) victimHealth.TakeGrabDamage(data.damage);
            CombatFeedback.Instance.HitStop(data.finishHitStop);
        }

        InRecovery = true;
        FreeAt = Time.time + data.recovery;
        yield return new WaitForSeconds(data.recovery);
        InRecovery = false;
        grabRoutine = null;
    }

    void ReleaseVictim(float throwForce, float throwUp, float throwStun, bool facingRight)
    {
        if (heldVictim == null) return;

        if (heldVictimRb != null)
        {
            heldVictimRb.bodyType = heldVictimOriginalBody;

            if (throwForce > 0f || throwUp > 0f)
            {
                float dir = facingRight ? 1f : -1f;
                heldVictimRb.linearVelocity = new Vector2(dir * throwForce, throwUp);
            }
        }

        heldVictim.EndGrabbed();
        if (throwStun > 0f)
        {
            heldVictim.ApplyStun(throwStun);
            heldVictim.SetGrabImmune(throwStun + 0.3f);   // 경직이 풀리고도 잠깐은 못 잡게
        }

        heldVictim = null;
        heldVictimRb = null;
    }
}