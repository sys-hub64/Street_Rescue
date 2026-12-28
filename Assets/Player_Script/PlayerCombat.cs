using System.Collections;
using UnityEngine;

// 공격/잡기 입력 판정과 실행.
//
// [입력 규칙]
// - U / I / O 는 누르는 즉시 약공 / 중공 / 강공이 나간다 (대기 없음)
// - U와 I를 짧은 시간(0.1초) 안에 같이 누르면 일반 잡기:
//     먼저 나간 약공(또는 중공)을 취소하고 잡기로 바꿈
// - U → I → O 순서로 빠르게 누르면 특수 잡기 (주인공 전용):
//     약공/중공 도중이나 일반 잡기 진행 중(손 뻗기·붙잡기)이면 취소하고 특수 잡기로 바꿈
// - 콤보: 공격이 상대에게 닿았으면 더 강한 공격으로 끊고 이어감 (U→I 약→중, I→O 중→강)
//     단, U→I→O를 0.45초 안에 누르면 기획서대로 특수 잡기가 우선
// - 입력 버퍼: 공격이 끝나기 직전에 누른 키는 기억했다가 끝나자마자 실행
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
        startup = 0.04f,
        active = 0.06f,
        recovery = 0.10f,
        hitBoxOffset = new Vector2(0.65f, 0.1f),
        hitBoxSize = new Vector2(0.7f, 0.4f),
        knockbackForce = 2.5f,
        knockbackUp = 0f,
        hitStopDuration = 0.03f,
        stunDuration = 0.14f,
        shakeStrength = 0f,
        isHeavy = false
    };

    [Header("중공 (I) - 밸런스형")]
    public AttackData mediumAttack = new AttackData
    {
        attackName = "중공",
        damage = 22,
        startup = 0.09f,
        active = 0.09f,
        recovery = 0.20f,
        hitBoxOffset = new Vector2(0.85f, 0.05f),
        hitBoxSize = new Vector2(0.9f, 0.5f),
        knockbackForce = 5f,
        knockbackUp = 0f,
        hitStopDuration = 0.06f,
        stunDuration = 0.26f,
        shakeStrength = 0.06f,
        isHeavy = false
    };

    [Header("강공 (O) - 느리지만 한 방")]
    public AttackData heavyAttack = new AttackData
    {
        attackName = "강공",
        damage = 32,
        startup = 0.18f,
        active = 0.11f,
        recovery = 0.38f,
        hitBoxOffset = new Vector2(1.1f, 0f),
        hitBoxSize = new Vector2(1.2f, 0.6f),
        knockbackForce = 9f,
        knockbackUp = 2.5f,
        hitStopDuration = 0.10f,
        stunDuration = 0.45f,
        shakeStrength = 0.18f,
        isHeavy = true
    };

    // ===== 잡기 2종 =====
    [Header("일반 잡기 (U+I 동시)")]
    public GrabData normalGrab = new GrabData
    {
        grabName = "일반 잡기",
        damage = 35,
        reach = 0.3f,                  // 몸 끝에서 0.3칸 안
        startup = 0.08f,
        holdDuration = 0.40f,
        recovery = 0.25f,
        whiffRecovery = 0.30f,
        crouchDodgeRecovery = 0.55f,
        holdGap = 0.05f,
        holdHeightOffset = 0f,
        throwForce = 8f,
        throwUp = 4f,
        throwStun = 0.6f,
        catchHitStop = 0.06f,
        finishHitStop = 0.14f,
        shake = 0.15f
    };

    [Header("특수 잡기 (U→I→O) - 주인공 전용")]
    public GrabData specialGrab = new GrabData
    {
        grabName = "특수 잡기",
        damage = 50,
        reach = 0.15f,                 // 더 근접해야 함 (기획서 4.2)
        startup = 0.10f,
        holdDuration = 0.65f,
        recovery = 0.30f,
        whiffRecovery = 0.55f,
        crouchDodgeRecovery = 0.55f,
        holdGap = 0.05f,
        holdHeightOffset = 0f,
        throwForce = 13f,
        throwUp = 7f,
        throwStun = 0.9f,
        catchHitStop = 0.08f,
        finishHitStop = 0.20f,
        shake = 0.3f
    };

    // 예전 변수(comboInputWindow, specialGrabWindow)와 이름을 일부러 다르게 함.
    // 같은 이름이면 씬에 저장된 예전 값(0.15, 0.45)이 새 기본값을 덮어써버림.
    [Header("잡기 입력 타이밍 (초)")]
    [Tooltip("U와 I 사이 간격이 이 안이면 '동시 입력' = 일반 잡기")]
    public float grabSimultaneousWindow = 0.10f;
    [Tooltip("U를 누른 뒤 이 시간 안에 I → O 까지 누르면 특수 잡기")]
    public float specialSequenceWindow = 0.45f;

    [Header("입력 버퍼 / 콤보")]
    [Tooltip("공격이 끝나기 직전 이 시간 안에 누른 키는 기억했다가 끝나자마자 실행")]
    public float inputBufferTime = 0.12f;
    [Tooltip("공격이 닿았으면 더 강한 공격으로 끊고 이어감 (약→중→강)")]
    public bool comboChain = true;

    // 지금 진행 중인 행동
    private enum Action { None, Light, Medium, Heavy, NormalGrab, SpecialGrab }
    private Action currentAction = Action.None;
    private Coroutine attackRoutine;

    // 키를 누른 시각 기록 (공격 중에도 기록해야 순서 입력을 알아챌 수 있음)
    private float lastUTime = -999f;
    private float lastITime = -999f;
    private float sequenceUsedTime = -999f;   // 이미 써먹은 U→I 입력을 또 쓰지 않게

    private KeyCode bufferedKey = KeyCode.None;
    private float bufferedTime = -999f;

    // 프레임 정보 (적 AI의 딜캐 판단용)
    private float attackRecoveryStartTime;
    private float attackFreeAtTime;
    private float currentReach;   // 지금 기술이 닿는 몸 끝 간격

    // 그림 교체용 (CharacterSprites)
    private float attackStartTime;
    private AttackData currentAttackData;

    private CombatantState state;
    private PlayerController controller;
    private GrabHandler grabHandler;

    // 잡기 중에도 이동이 막혀야 하므로 함께 판단
    public bool IsAttacking
    {
        get { return attackRoutine != null || (grabHandler != null && grabHandler.IsGrabbing); }
    }

    // 적 AI가 "플레이어가 지금 뭘 하나" 읽을 때 씀
    public bool IsGrabbing { get { return grabHandler != null && grabHandler.IsGrabbing; } }
    public bool IsInLongAction
    {
        get { return currentAction == Action.Heavy || currentAction == Action.NormalGrab || currentAction == Action.SpecialGrab; }
    }

    // 지금 후딜(판정이 끝나고 아직 못 움직이는 구간) 중인가 = 딜캐 당할 수 있는 순간
    public bool IsRecovering
    {
        get
        {
            if (attackRoutine != null) return Time.time >= attackRecoveryStartTime;
            if (grabHandler != null && grabHandler.IsGrabbing) return grabHandler.InRecovery;
            return false;
        }
    }

    // 그림 교체(CharacterSprites)용: 지금 하는 기술, 시작 시각, 공격 수치
    public AnimMove CurrentAnimMove
    {
        get
        {
            if (IsGrabbing) return AnimMove.Grab;
            if (attackRoutine == null) return AnimMove.None;
            if (currentAction == Action.Light) return AnimMove.Light;
            if (currentAction == Action.Medium) return AnimMove.Medium;
            if (currentAction == Action.Heavy) return AnimMove.Heavy;
            return AnimMove.None;
        }
    }
    public float AnimMoveStart { get { return attackStartTime; } }
    public AttackData AnimAttack { get { return attackRoutine != null ? currentAttackData : null; } }

    // 지금 기술이 닿는 몸 끝 간격 (이보다 멀면 헛침)
    public float CurrentReach { get { return currentReach; } }

    // 후딜이 시작되는 시각 (판정이 끝나는 순간)
    public float RecoveryStartAt
    {
        get
        {
            if (attackRoutine != null) return attackRecoveryStartTime;
            if (grabHandler != null && grabHandler.IsGrabbing) return grabHandler.FreeAt;
            return Time.time;
        }
    }

    // 지금 하는 행동이 끝나 다시 움직일 수 있게 되는 시각 (Time.time 기준)
    public float FreeAt
    {
        get
        {
            if (attackRoutine != null) return attackFreeAtTime;
            if (grabHandler != null && grabHandler.IsGrabbing) return grabHandler.FreeAt;
            return Time.time;
        }
    }

    bool FacingRight { get { return (controller == null) || controller.FacingRight; } }

    void Start()
    {
        state = GetComponent<CombatantState>();
        controller = GetComponent<PlayerController>();
        grabHandler = GetComponent<GrabHandler>();

        // Inspector 연결이 비어 있어도 알아서 찾음 (옛날 씬을 받아도 동작하게)
        if (grabHandler == null) grabHandler = gameObject.AddComponent<GrabHandler>();
        if (hitBox == null) hitBox = GetComponentInChildren<HitBox>(true);
        if (hitBox == null)
            Debug.LogWarning(name + ": 자식 오브젝트에 HitBox가 없어서 공격 판정이 안 나옴.");

        if (hitBox != null) hitBox.gameObject.SetActive(false);
    }

    void Update()
    {
        // 경직/잡힘 상태면 진행 중인 행동 전부 취소
        if (state != null && !state.CanAct)
        {
            if (IsAttacking) CancelAll();
            bufferedKey = KeyCode.None;
            return;
        }

        // 라운드 시작 전 / KO 후엔 입력 무시
        if (!MatchManager.CanFight) return;

        // 잡기가 끝났으면 상태 정리
        if (attackRoutine == null && (grabHandler == null || !grabHandler.IsGrabbing))
            currentAction = Action.None;

        // 방어/앉기 중엔 공격 불가 (입력 기록도 안 함)
        if (state != null && (state.isGuarding || state.isCrouching)) return;

        if (Input.GetKeyDown(KeyCode.U)) OnUPressed();
        if (Input.GetKeyDown(KeyCode.I)) OnIPressed();
        if (Input.GetKeyDown(KeyCode.O)) OnOPressed();

        TryRunBuffered();
    }

    // ---------------- 입력 판단 ----------------

    void OnUPressed()
    {
        lastUTime = Time.time;

        if (!IsAttacking)
        {
            // 방금 I를 눌렀다면 동시 입력 = 일반 잡기, 아니면 약공
            if (Time.time - lastITime <= grabSimultaneousWindow) StartNormalGrab();
            else StartAttack(Action.Light, lightAttack);
        }
        else if (CanConvertToGrab(Action.Medium, lastITime))
        {
            // I(중공)가 먼저 나갔지만 U가 곧바로 따라옴 -> 잡기로 전환
            StartNormalGrab();
        }
        else Buffer(KeyCode.U);
    }

    void OnIPressed()
    {
        lastITime = Time.time;

        if (!IsAttacking)
        {
            if (Time.time - lastUTime <= grabSimultaneousWindow) StartNormalGrab();
            else StartAttack(Action.Medium, mediumAttack);
        }
        else if (CanConvertToGrab(Action.Light, lastUTime))
        {
            // U(약공)가 먼저 나갔지만 I가 곧바로 따라옴 -> 잡기로 전환
            StartNormalGrab();
        }
        else if (!TryChain(Action.Medium, mediumAttack))   // 약공이 닿았으면 중공으로 이어감
        {
            Buffer(KeyCode.I);
        }
    }

    void OnOPressed()
    {
        // 1) 일반 잡기 진행 중 + U→I 순서였다면 특수 잡기로 업그레이드
        //    (손 뻗는 중이거나 붙잡고 있는 중만 가능. 실패 후딜에선 불가 = 패널티 유지)
        if (currentAction == Action.NormalGrab)
        {
            if (grabHandler != null && grabHandler.CanBeUpgraded && SequenceOrderOK())
                StartSpecialGrab();
            else
                Buffer(KeyCode.O);
            return;
        }

        // 2) U→I→O 순서 입력 완성 -> 특수 잡기 (약공/중공 도중이면 캔슬)
        //    단, 앞 공격이 깨끗하게 맞았으면 O는 강공 콤보 (아래 3번으로)
        //    막혔거나 안 닿았으면 특수 잡기 (가드 뚫기 / 헛잡기)
        bool cancelable = currentAction == Action.Light || currentAction == Action.Medium;
        bool comboLanded = cancelable && hitBox != null && hitBox.HitConfirmed && !hitBox.LastHitGuarded;
        if (!comboLanded && SequenceOrderOK() && lastUTime > sequenceUsedTime && (!IsAttacking || cancelable))
        {
            StartSpecialGrab();
            return;
        }

        // 3) 그 외엔 강공 (공격 중이면 콤보로 잇거나 버퍼에 저장)
        if (!IsAttacking) StartAttack(Action.Heavy, heavyAttack);
        else if (!TryChain(Action.Heavy, heavyAttack)) Buffer(KeyCode.O);
    }

    // 지금 공격이 상대에게 닿았으면 더 강한 공격으로 끊고 이어감
    bool TryChain(Action next, AttackData data)
    {
        if (!comboChain || hitBox == null || !hitBox.HitConfirmed) return false;

        bool ok = (currentAction == Action.Light && (next == Action.Medium || next == Action.Heavy))
               || (currentAction == Action.Medium && next == Action.Heavy);
        if (!ok) return false;

        StartAttack(next, data);
        return true;
    }

    void Buffer(KeyCode key)
    {
        bufferedKey = key;
        bufferedTime = Time.time;
    }

    // 하던 행동이 끝났고 기억해둔 키가 아직 유효하면 실행
    void TryRunBuffered()
    {
        if (bufferedKey == KeyCode.None || IsAttacking) return;

        KeyCode key = bufferedKey;
        bufferedKey = KeyCode.None;
        if (Time.time - bufferedTime > inputBufferTime) return;   // 너무 일찍 누른 키는 버림

        if (key == KeyCode.U) StartAttack(Action.Light, lightAttack);
        else if (key == KeyCode.I) StartAttack(Action.Medium, mediumAttack);
        else if (key == KeyCode.O) StartAttack(Action.Heavy, heavyAttack);
    }

    // U가 I보다 먼저(또는 같은 프레임) 눌렸고, U부터 지금까지 제한시간 안인가
    bool SequenceOrderOK()
    {
        return lastUTime <= lastITime && Time.time - lastUTime <= specialSequenceWindow;
    }

    // 먼저 나간 공격을 잡기로 바꿀 수 있는가:
    // 그 공격이 맞는 종류이고, 짝 키가 동시 입력 시간 안에 왔어야 함.
    // 약공은 0.04초 만에 맞기 때문에 "안 맞혔을 때만"으로 막으면 적 앞에서 잡기가 거의 안 나감.
    // 그래서 맞혔어도 전환 허용 (약공 12 + 잡기 35 = 47, 특수 잡기 50보다 약함)
    bool CanConvertToGrab(Action firstAttack, float firstKeyTime)
    {
        if (currentAction != firstAttack) return false;
        return Time.time - firstKeyTime <= grabSimultaneousWindow;
    }

    // ---------------- 실행 ----------------

    void StartAttack(Action action, AttackData data)
    {
        StopCurrent();
        bufferedKey = KeyCode.None;
        if (hitBox != null) hitBox.ClearHitConfirm();   // 이전 공격의 "맞힘" 기록이 남지 않게
        currentAction = action;
        attackRoutine = StartCoroutine(DoAttack(data));
    }

    void StartNormalGrab()
    {
        if (grabHandler == null) return;
        StopCurrent();
        currentAction = Action.NormalGrab;
        bufferedKey = KeyCode.None;
        currentReach = normalGrab.reach;
        sequenceUsedTime = Time.time;     // 이 U+I 입력은 일반 잡기로 소비됨 (업그레이드는 별도 경로)
        grabHandler.StartGrab(normalGrab, FacingRight);
    }

    void StartSpecialGrab()
    {
        if (grabHandler == null) return;
        StopCurrent();
        currentAction = Action.SpecialGrab;
        bufferedKey = KeyCode.None;
        currentReach = specialGrab.reach;
        sequenceUsedTime = Time.time;
        grabHandler.StartGrab(specialGrab, FacingRight);
    }

    // 진행 중인 공격/잡기 즉시 중단 (다른 행동으로 바꾸기 직전에 호출)
    void StopCurrent()
    {
        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
        }
        if (hitBox != null) hitBox.Deactivate();
        if (grabHandler != null && grabHandler.IsGrabbing) grabHandler.CancelGrab();
        currentAction = Action.None;
    }

    // 맞거나 잡혔을 때
    void CancelAll()
    {
        StopCurrent();
        lastUTime = lastITime = -999f;
        bufferedKey = KeyCode.None;
    }

    IEnumerator DoAttack(AttackData data)
    {
        Debug.Log(data.attackName + " 발동!");
        attackStartTime = Time.time;
        currentAttackData = data;
        attackRecoveryStartTime = Time.time + data.startup + data.active;
        currentReach = data.hitBoxOffset.x + data.hitBoxSize.x * 0.5f - HitBox.DesignHalfWidth;
        attackFreeAtTime = attackRecoveryStartTime + data.recovery;

        // 휘두르는 소리는 누른 순간에 (판정이 나올 때 내면 강공은 0.18초 늦게 들림)
        CombatFeedback.Instance.PlaySound(data.swingSound);

        yield return new WaitForSeconds(data.startup);
        if (hitBox != null) hitBox.Activate(data, transform, FacingRight);

        yield return new WaitForSeconds(data.active);
        if (hitBox != null && !hitBox.HitConfirmed) ScoreTracker.PlayerTried(false);
        if (hitBox != null) hitBox.Deactivate();

        yield return new WaitForSeconds(data.recovery);
        attackRoutine = null;
        currentAction = Action.None;
    }

    // 씬 뷰에서 잡기 사거리 확인용 (보라 = 일반, 빨강 = 특수)
    void OnDrawGizmosSelected()
    {
        PlayerController pc = GetComponent<PlayerController>();
        bool right = (pc == null) || pc.FacingRight;

        Vector2 c, size;
        GrabHandler.GetGrabBox(transform, right, normalGrab.reach, out c, out size);
        Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
        Gizmos.DrawWireCube(c, size);

        GrabHandler.GetGrabBox(transform, right, specialGrab.reach, out c, out size);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
        Gizmos.DrawWireCube(c, size);
    }
}
