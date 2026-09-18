using System.Collections;
using UnityEngine;

// 잡기 실행 담당. 플레이어든 적이든 이 컴포넌트만 붙이면 잡기를 쓸 수 있음.
// 붙잡기 -> 끌어당김 -> 데미지 -> 던지기 순으로 진행.
public class GrabHandler : MonoBehaviour
{
    [Header("잡기 판정")]
    public Transform grabPoint;      // 비워두면 자기 위치 기준
    public LayerMask targetLayer;    // 잡을 수 있는 대상 레이어

    private Coroutine grabRoutine;
    private CombatantState myState;

    // 붙잡고 있는 상대 정보
    private CombatantState heldVictim;
    private Rigidbody2D heldVictimRb;
    private RigidbodyType2D heldVictimOriginalBody;
    private bool lastFacingRight = true;

    public bool IsGrabbing { get { return grabRoutine != null; } }

    void Start()
    {
        myState = GetComponent<CombatantState>();
        if (grabPoint == null) grabPoint = transform;
    }

    void OnDisable()
    {
        // 잡은 채로 오브젝트가 꺼지면 상대가 영원히 묶이므로 반드시 풀어줌
        ReleaseVictim(0f, 0f, 0f, lastFacingRight);
    }

    public void StartGrab(GrabData data, bool facingRight)
    {
        if (IsGrabbing) return;
        grabRoutine = StartCoroutine(GrabRoutine(data, facingRight));
    }

    public void CancelGrab()
    {
        if (grabRoutine != null)
        {
            StopCoroutine(grabRoutine);
            grabRoutine = null;
        }
        ReleaseVictim(0f, 0f, 0f, lastFacingRight);
    }

    IEnumerator GrabRoutine(GrabData data, bool facingRight)
    {
        lastFacingRight = facingRight;
        Debug.Log(data.grabName + " 시도!");

        // ---------- 1. 선딜 ----------
        yield return new WaitForSeconds(data.startup);

        // ---------- 2. 잡기 판정 ----------
        Collider2D found = Physics2D.OverlapCircle(grabPoint.position, data.range, targetLayer);

        if (found == null)
        {
            Debug.Log(data.grabName + " 실패! 거리 부족 (약공 확정 위험)");
            yield return new WaitForSeconds(data.whiffRecovery);
            grabRoutine = null;
            yield break;
        }

        CombatantState victim = found.GetComponent<CombatantState>();
        Health victimHealth = found.GetComponent<Health>();

        // 앉기로 회피 (기획서 4.3: 잡기는 앉기에 막힘)
        if (victim != null && victim.isCrouching)
        {
            Debug.Log(data.grabName + " 실패! 상대가 앉아서 피함 (강공 확정 위험)");
            yield return new WaitForSeconds(data.crouchDodgeRecovery);
            grabRoutine = null;
            yield break;
        }

        // 이미 다른 쪽에 잡혀있는 상대는 못 잡음
        if (victim != null && victim.isGrabbed)
        {
            yield return new WaitForSeconds(data.whiffRecovery);
            grabRoutine = null;
            yield break;
        }

        // ---------- 3. 붙잡기 성공 ----------
        Debug.Log(data.grabName + " 성공! 붙잡았다");

        if (victim != null)
        {
            heldVictim = victim;
            victim.BeginGrabbed(transform);

            heldVictimRb = found.GetComponent<Rigidbody2D>();
            if (heldVictimRb != null)
            {
                heldVictimOriginalBody = heldVictimRb.bodyType;
                heldVictimRb.linearVelocity = Vector2.zero;
                // Kinematic으로 바꿔야 중력/물리에 안 휘둘리고 내가 위치를 잡을 수 있음
                heldVictimRb.bodyType = RigidbodyType2D.Kinematic;
            }

            CombatFeedback.Instance.HitStop(data.catchHitStop);

            // ---------- 4. 끌어당겨 붙잡고 있기 ----------
            float t = 0f;
            while (t < data.holdDuration)
            {
                t += Time.deltaTime;

                if (heldVictim == null) break;
                if (myState != null && myState.IsStunned) break;  // 내가 맞으면 놓침

                float dir = facingRight ? 1f : -1f;
                Vector3 holdPos = transform.position
                                + new Vector3(dir * data.holdOffset, data.holdHeightOffset, 0f);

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

                ReleaseVictim(data.throwForce, data.throwUp, data.throwStun, facingRight);
            }
        }
        else
        {
            // CombatantState가 없는 대상 (단순 더미 등) - 잡지는 못하고 데미지만
            if (victimHealth != null) victimHealth.TakeGrabDamage(data.damage);
            CombatFeedback.Instance.HitStop(data.finishHitStop);
        }

        yield return new WaitForSeconds(data.recovery);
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
        if (throwStun > 0f) heldVictim.ApplyStun(throwStun);

        heldVictim = null;
        heldVictimRb = null;
    }

    // 씬 뷰에서 잡기 사거리 확인용
    void OnDrawGizmosSelected()
    {
        Transform p = (grabPoint != null) ? grabPoint : transform;
        Gizmos.color = new Color(1f, 0f, 1f, 0.35f);
        Gizmos.DrawWireSphere(p.position, 1.0f);
    }
}
