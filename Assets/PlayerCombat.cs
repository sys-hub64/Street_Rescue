using System.Collections;
using UnityEngine;

public class PlayerCombat : MonoBehaviour
{
    [Header("히트박스")]
    public HitBox hitBox;

    // ===== 공격 3종 =====
    [Header("약공 (U) - 빠르고 가볍다")]
    public AttackData lightAttack = new AttackData
    {
        attackName = "약공",
        damage = 12,
        startup = 0.04f, active = 0.06f, recovery = 0.10f,
        hitBoxOffset = new Vector2(0.65f, 0.1f),
        hitBoxSize = new Vector2(0.7f, 0.4f),
        knockbackForce = 2.5f, knockbackUp = 0f,
        hitStopDuration = 0.03f, stunDuration = 0.14f, shakeStrength = 0f,
        isHeavy = false
    };

    [Header("중공 (I) - 밸런스형")]
    public AttackData mediumAttack = new AttackData
    {
        attackName = "중공",
        damage = 22,
        startup = 0.09f, active = 0.09f, recovery = 0.20f,
        hitBoxOffset = new Vector2(0.85f, 0.05f),
        hitBoxSize = new Vector2(0.9f, 0.5f),
        knockbackForce = 5f, knockbackUp = 0f,
        hitStopDuration = 0.06f, stunDuration = 0.26f, shakeStrength = 0.06f,
        isHeavy = false
    };

    [Header("강공 (O) - 느리지만 한 방")]
    public AttackData heavyAttack = new AttackData
    {
        attackName = "강공",
        damage = 32,
        startup = 0.18f, active = 0.11f, recovery = 0.38f,
        hitBoxOffset = new Vector2(1.1f, 0f),
        hitBoxSize = new Vector2(1.2f, 0.6f),
        knockbackForce = 9f, knockbackUp = 2.5f,
        hitStopDuration = 0.10f, stunDuration = 0.45f, shakeStrength = 0.18f,
        isHeavy = true
    };

    // ===== 잡기 2종 =====
    [Header("일반 잡기 (U+I 동시)")]
    public GrabData normalGrab = new GrabData
    {
        grabName = "일반 잡기",
        damage = 35,
        range = 1.0f,
        startup = 0.08f, holdDuration = 0.40f, recovery = 0.25f,
        whiffRecovery = 0.30f, crouchDodgeRecovery = 0.55f,
        holdOffset = 0.7f, holdHeightOffset = 0f,
        throwForce = 8f, throwUp = 4f, throwStun = 0.6f,
        catchHitStop = 0.06f, finishHitStop = 0.14f, shake = 0.15f
    };

    [Header("특수 잡기 (U→I→O) - 주인공 전용")]
    public GrabData specialGrab = new GrabData
    {
        grabName = "특수 잡기",
        damage = 50,
        range = 0.8f,                  // 더 근접해야 함
        startup = 0.10f, holdDuration = 0.65f, recovery = 0.30f,
        whiffRecovery = 0.55f, crouchDodgeRecovery = 0.55f,
        holdOffset = 0.6f, holdHeightOffset = 0f,
        throwForce = 13f, throwUp = 7f, throwStun = 0.9f,
        catchHitStop = 0.08f, finishHitStop = 0.20f, shake = 0.3f
    };

    [Header("잡기 입력 타이밍")]
    public float comboInputWindow = 0.15f;
    public float specialGrabWindow = 0.45f;

    private bool isAttacking = false;
    private float lastUTime = -999f;
    private float lastITime = -999f;
    private bool grabPairPending = false;

    private Coroutine lightAttackTimer;
    private Coroutine mediumAttackTimer;
    private Coroutine grabPairTimer;

    private CombatantState state;
    private PlayerController controller;
    private GrabHandler grabHandler;

    // 잡기 중에도 이동이 막혀야 하므로 함께 판단
    public bool IsAttacking
    {
        get { return isAttacking || (grabHandler != null && grabHandler.IsGrabbing); }
    }

    void Start()
    {
        state = GetComponent<CombatantState>();
        controller = GetComponent<PlayerController>();
        grabHandler = GetComponent<GrabHandler>();

        if (hitBox != null) hitBox.gameObject.SetActive(false);
    }

    void Update()
    {
        // 경직/잡힘 상태면 진행 중인 행동 전부 취소
        if (state != null && !state.CanAct)
        {
            if (IsAttacking) CancelAttack();
            return;
        }

        if (IsAttacking) return;
        if (state != null && (state.isGuarding || state.isCrouching)) return;

        if (Input.GetKeyDown(KeyCode.U)) OnUPressed();
        if (Input.GetKeyDown(KeyCode.I)) OnIPressed();
        if (Input.GetKeyDown(KeyCode.O)) OnOPressed();
    }

    void CancelAttack()
    {
        StopAllCoroutines();
        if (hitBox != null) hitBox.Deactivate();
        if (grabHandler != null) grabHandler.CancelGrab();
        isAttacking = false;
        grabPairPending = false;
    }

    // ---------------- 입력 판단 ----------------

    void OnUPressed()
    {
        lastUTime = Time.time;

        if (Time.time - lastITime <= comboInputWindow)
        {
            if (mediumAttackTimer != null) StopCoroutine(mediumAttackTimer);
            StartGrabPairWait();
        }
        else
        {
            if (lightAttackTimer != null) StopCoroutine(lightAttackTimer);
            lightAttackTimer = StartCoroutine(DelayedAttack(lightAttack));
        }
    }

    void OnIPressed()
    {
        lastITime = Time.time;

        if (Time.time - lastUTime <= comboInputWindow)
        {
            if (lightAttackTimer != null) StopCoroutine(lightAttackTimer);
            StartGrabPairWait();
        }
        else
        {
            if (mediumAttackTimer != null) StopCoroutine(mediumAttackTimer);
            mediumAttackTimer = StartCoroutine(DelayedAttack(mediumAttack));
        }
    }

    void OnOPressed()
    {
        if (grabPairPending)
        {
            // U → I 다음 O = 특수 잡기 완성
            if (grabPairTimer != null) StopCoroutine(grabPairTimer);
            grabPairPending = false;
            TriggerGrab(specialGrab);
        }
        else
        {
            StartCoroutine(DoAttack(heavyAttack));
        }
    }

    IEnumerator DelayedAttack(AttackData data)
    {
        yield return new WaitForSeconds(comboInputWindow);
        if (!IsAttacking) StartCoroutine(DoAttack(data));
    }

    void StartGrabPairWait()
    {
        grabPairPending = true;
        if (grabPairTimer != null) StopCoroutine(grabPairTimer);
        grabPairTimer = StartCoroutine(GrabPairWaitCoroutine());
    }

    IEnumerator GrabPairWaitCoroutine()
    {
        yield return new WaitForSeconds(specialGrabWindow);
        grabPairPending = false;
        if (!IsAttacking) TriggerGrab(normalGrab);
    }

    // ---------------- 실행 ----------------

    void TriggerGrab(GrabData data)
    {
        if (grabHandler == null)
        {
            Debug.LogWarning("GrabHandler 컴포넌트가 없어서 잡기를 쓸 수 없음");
            return;
        }

        bool facingRight = (controller == null) || controller.FacingRight;
        grabHandler.StartGrab(data, facingRight);
    }

    IEnumerator DoAttack(AttackData data)
    {
        isAttacking = true;
        Debug.Log(data.attackName + " 발동!");

        yield return new WaitForSeconds(data.startup);

        bool facingRight = (controller == null) || controller.FacingRight;
        if (hitBox != null) hitBox.Activate(data, transform, facingRight);

        yield return new WaitForSeconds(data.active);
        if (hitBox != null) hitBox.Deactivate();

        yield return new WaitForSeconds(data.recovery);
        isAttacking = false;
    }
}
