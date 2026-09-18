using System.Collections;
using UnityEngine;

public class EnemyBase : MonoBehaviour
{
    [Header("타겟")]
    public Transform target;              // 비워두면 "Player" 태그로 자동 탐색

    [Header("이동")]
    public float moveSpeed = 3f;
    public float attackRange = 1.2f;
    public float preferredDistance = 1.0f;

    [Header("행동 판단 주기")]
    public float decisionInterval = 1.2f;
    public float decisionRandomness = 0.4f;

    [Header("공격 데이터")]
    public HitBox hitBox;
    public AttackData attack = new AttackData
    {
        attackName = "적 공격",
        damage = 12,
        startup = 0.18f, active = 0.10f, recovery = 0.32f,
        hitBoxOffset = new Vector2(0.75f, 0f),
        hitBoxSize = new Vector2(0.8f, 0.5f),
        knockbackForce = 4.5f, knockbackUp = 0f,
        hitStopDuration = 0.05f, stunDuration = 0.25f, shakeStrength = 0.08f,
        isHeavy = false
    };

    [Header("행동 확률")]
    [Range(0f, 1f)] public float chanceAttack = 0.5f;
    [Range(0f, 1f)] public float chanceGuard = 0.25f;
    [Range(0f, 1f)] public float chanceCrouch = 0.25f;

    [Header("방어/앉기 유지 시간")]
    public float guardHoldTime = 0.8f;
    public float crouchHoldTime = 0.8f;

    private Rigidbody2D rb;
    private CombatantState state;
    private bool isActing = false;
    private float decisionTimer;
    private bool facingRight = true;

    public bool FacingRight { get { return facingRight; } }

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        state = GetComponent<CombatantState>();
        if (hitBox != null) hitBox.gameObject.SetActive(false);

        if (rb != null) rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }

        decisionTimer = decisionInterval;
    }

    void Update()
    {
        if (target == null) return;

        // 경직 중이면 진행 중인 행동도 취소
        if (state != null && state.IsStunned)
        {
            if (isActing) CancelAction();
            return;
        }

        decisionTimer -= Time.deltaTime;
        if (decisionTimer <= 0f && !isActing)
        {
            DecideAction();
            decisionTimer = decisionInterval + Random.Range(-decisionRandomness, decisionRandomness);
        }
    }

    void FixedUpdate()
    {
        if (target == null) return;

        // 경직 중엔 속도를 건드리지 않음 (넉백 유지)
        if (state != null && state.IsStunned) return;

        float diff = target.position.x - transform.position.x;
        float distance = Mathf.Abs(diff);

        // 방향은 행동 중에도 항상 갱신
        facingRight = (diff >= 0f);

        if (isActing)
        {
            if (rb != null) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (distance > preferredDistance)
        {
            float dir = Mathf.Sign(diff);
            rb.linearVelocity = new Vector2(dir * moveSpeed, rb.linearVelocity.y);
        }
        else
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    void CancelAction()
    {
        StopAllCoroutines();
        if (hitBox != null) hitBox.Deactivate();
        isActing = false;
    }

    void DecideAction()
    {
        float distance = Vector2.Distance(transform.position, target.position);
        float roll = Random.value;

        if (distance <= attackRange && roll < chanceAttack)
            StartCoroutine(DoAttack());
        else if (roll < chanceAttack + chanceGuard)
            StartCoroutine(DoGuard());
        else
            StartCoroutine(DoCrouch());
    }

    IEnumerator DoAttack()
    {
        isActing = true;
        Debug.Log(gameObject.name + " 공격!");

        yield return new WaitForSeconds(attack.startup);
        if (hitBox != null) hitBox.Activate(attack, transform, facingRight);

        yield return new WaitForSeconds(attack.active);
        if (hitBox != null) hitBox.Deactivate();

        yield return new WaitForSeconds(attack.recovery);
        isActing = false;
    }

    IEnumerator DoGuard()
    {
        isActing = true;
        if (state != null) state.isGuarding = true;
        Debug.Log(gameObject.name + " 방어!");

        yield return new WaitForSeconds(guardHoldTime);

        if (state != null) state.isGuarding = false;
        isActing = false;
    }

    IEnumerator DoCrouch()
    {
        isActing = true;
        if (state != null) state.isCrouching = true;
        Debug.Log(gameObject.name + " 앉기!");

        yield return new WaitForSeconds(crouchHoldTime);

        if (state != null) state.isCrouching = false;
        isActing = false;
    }
}
