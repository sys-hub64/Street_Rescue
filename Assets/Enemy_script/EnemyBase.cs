using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 적 AI. "몸"(이동·공격·잡기·방어 실행)은 공통이고, "성격"은 BossProfile로 갈아끼움.
//
// [매 프레임 생각하는 순서]
//  1. 보기  : 플레이어 상태를 기록. 단 reactionTime만큼 "늦게" 보임 (사람처럼)
//  2. 버릇  : 플레이어가 방어/공격/잡기/앉기를 얼마나 자주 하는지 세어둠 (오래된 건 잊음)
//  3. 반응  : 늦게 본 정보로 딜캐/방어할지 결정 (실수 확률 있음)
//            딜캐 = 상대가 헛치거나 막혀서 후딜이 남은 순간, 그 시간 안에 닿는 가장 아픈 기술로 확정 반격
//  4. 판단  : 거리 구간(근접/중거리/먼 거리)별 행동 목록에서 가중치 랜덤으로 하나 고름
//  5. 행동  : 예고 동작(번쩍임) -> 공격/잡기 -> 큰 기술이면 숨 고르기
//
// AI는 플레이어와 같은 부품(AttackData, HitBox, GrabHandler, CombatantState)만 씀
// = 특별한 반칙 없이 같은 규칙으로 싸움.
public class EnemyBase : MonoBehaviour
{
    [Header("타겟 (비워두면 Player 태그로 자동 탐색)")]
    public Transform target;

    [Header("보스 성격")]
    [Tooltip("Custom이 아니면 시작할 때 아래 Profile을 그 프리셋 값으로 채움")]
    public BossPreset preset = BossPreset.Infighter;
    public BossProfile profile = new BossProfile();

    [Header("2페이즈 (체력이 이 비율 이하가 되면 성격 교체)")]
    [Tooltip("Dirty 프리셋이면 자동으로 켜짐")]
    public bool usePhase2 = false;
    [Range(0f, 1f)] public float phase2HealthRatio = 0.5f;
    public BossPreset phase2Preset = BossPreset.DirtyDagger;
    public BossProfile phase2Profile = new BossProfile();

    [Header("난이도 (쉬움: 축제 부스용 / 어려움: 격투 게임 해본 사람용)")]
    public AIDifficulty difficulty = AIDifficulty.Normal;
    // MatchManager에서 숫자키로 바꾸면 이 값이 우선 (씬을 다시 불러와도 유지)
    public static AIDifficulty? DifficultyOverride = null;
    public AIDifficulty CurrentDifficulty { get { return DifficultyOverride.HasValue ? DifficultyOverride.Value : difficulty; } }

    // 난이도 0.0~9.9. 타이틀(←/→, 1/2/3)이나 전투 중 1/2/3으로 정하면 씬이 바뀌어도 유지됨
    // 아무도 안 정했으면 위 difficulty 칸(쉬움 2.0 / 보통 5.0 / 어려움 8.0)을 씀
    public static float? LevelOverride = null;
    public float CurrentLevel
    {
        get
        {
            if (LevelOverride.HasValue) return LevelOverride.Value;
            return BossProfile.LevelOf(CurrentDifficulty);
        }
    }

    [Header("이동속도 배율 (모든 보스 공통, 프리셋 값에 곱함)")]
    [Tooltip("걷기·다가가기·물러나기 속도에 곱함. 플레이어 이동속도를 바꾸면 같이 맞춰주세요. 대시·백스텝은 그대로")]
    public float moveSpeedMultiplier = 2f;

    [Header("공격 기본값 (보스 보정 전, 기획서 4.1 범위 안)")]
    public HitBox hitBox;
    public AttackData lightAttack = new AttackData
    {
        attackName = "적 약공",
        damage = 10,
        startup = 0.06f,
        active = 0.06f,
        recovery = 0.16f,
        hitBoxOffset = new Vector2(0.65f, 0.1f),
        hitBoxSize = new Vector2(0.7f, 0.4f),
        knockbackForce = 2.5f,
        knockbackUp = 0f,
        hitStopDuration = 0.03f,
        stunDuration = 0.16f,
        shakeStrength = 0f,
        isHeavy = false
    };
    public AttackData mediumAttack = new AttackData
    {
        attackName = "적 중공",
        damage = 20,
        startup = 0.12f,
        active = 0.08f,
        recovery = 0.26f,
        hitBoxOffset = new Vector2(0.85f, 0.05f),
        hitBoxSize = new Vector2(0.9f, 0.5f),
        knockbackForce = 4.5f,
        knockbackUp = 0f,
        hitStopDuration = 0.05f,
        stunDuration = 0.24f,
        shakeStrength = 0.05f,
        isHeavy = false
    };
    public AttackData heavyAttack = new AttackData
    {
        attackName = "적 강공",
        damage = 30,
        startup = 0.22f,
        active = 0.10f,
        recovery = 0.42f,
        hitBoxOffset = new Vector2(1.1f, 0f),
        hitBoxSize = new Vector2(1.2f, 0.6f),
        knockbackForce = 8f,
        knockbackUp = 2f,
        hitStopDuration = 0.09f,
        stunDuration = 0.4f,
        shakeStrength = 0.15f,
        isHeavy = true
    };
    [Tooltip("기획서 4.2: 일반 잡기는 주인공과 적이 공유")]
    public GrabData grab = new GrabData
    {
        grabName = "적 일반 잡기",
        damage = 35,
        reach = 0.3f,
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

    [Header("확인용 (플레이 중 Inspector에서 보기)")]
    [SerializeField] private string thinking = "";
    [SerializeField] private float habitGuard;    // 최근 방어한 시간(초)
    [SerializeField] private float habitAttack;   // 최근 공격 횟수
    [SerializeField] private float habitGrab;     // 최근 잡기 시도 횟수
    [SerializeField] private float habitCrouch;   // 최근 앉아 있던 시간(초)
    [SerializeField] private float habitHeavy;    // 최근 강공 횟수 (강공만 연타하는지)

    // ----- 내 부품 -----
    private Rigidbody2D rb;
    private CombatantState state;
    private EnemyState visual;
    private Health myHealth;
    private GrabHandler grabHandler;
    private SandbagTutorial sandbag;   // 붙어 있으면 공격하지 않는 샌드백

    // ----- 상대 정보 -----
    private CombatantState targetState;
    private PlayerCombat targetCombat;
    private Health targetHealth;
    private float targetHalfWidth = 0.5f;
    private float myHalfWidth = 0.5f;

    // ----- 지금 성격 + 보정된 공격 -----
    private BossProfile p;
    private AttackData curLight, curMedium, curHeavy;   // 보스 보정이 적용된 사본
    private bool inPhase2 = false;

    // 그림 교체용 (CharacterSprites): 지금 휘두르는 공격과 선딜 시작 시각 (예고 중엔 아주 큰 값)
    private AttackData animAttack;
    private float animStart;

    // ----- 행동 -----
    private enum Act { None, Light, Medium, Heavy, Grab, Guard, Crouch, Backstep, Approach, DashIn, Poke, Wait, Retreat }
    private enum Move { Stop, Neutral, Toward, Away }
    private Move moveMode = Move.Neutral;
    private float moveSpeedNow;
    private Coroutine actionRoutine;
    private bool isActing = false;
    private bool actionInterruptible = false;
    private float thinkTimer;
    private bool facingRight = true;

    private List<Act> optActs = new List<Act>();
    private List<float> optWeights = new List<float>();

    // ----- 보기 (늦게 보이는 기록) -----
    private struct Snapshot
    {
        public float time;
        public bool attacking;    // 공격 중 (잡기 제외)
        public bool recovering;   // 후딜 중 (헛쳤거나 막혔거나 잡기 실패)
        public bool busy;         // 공격·잡기·후딜 중 아무거나
        public float freeAt;      // 상대가 다시 움직일 수 있는 시각
        public float recoveryAt;  // 상대 후딜이 시작되는 시각
        public float reach;       // 상대 기술이 닿는 간격
        public float startedAt;   // 그 공격이 시작된 시각 (공격끼리 구별용)
    }
    private List<Snapshot> history = new List<Snapshot>();
    private Snapshot lastSeen;
    private bool perceivedAttackStart;
    private bool perceivedRecovering;   // 상대가 후딜 중인 게 "보이는" 동안 true
    private bool perceivedAttacking;    // 상대가 공격 중인 게 보임
    private float perceivedFreeAt, perceivedRecoveryAt, perceivedReach;
    private bool punishRolled;          // 기술 하나에 딜캐 주사위는 한 번만
    private bool prevAttacking, prevGrabbing;
    private float prevAttackStart = -1f;   // 지난번에 본 공격의 시작 시각 (버튼 연타로 공격이 쉬지 않고 이어져도 하나씩 구별하려고)
    private bool wasStunned;   // 직전 프레임에 경직이었나 (맞고 나서 막기 판단용)
    private bool wasBlocking;  // 그 경직이 "막아서 생긴" 경직이었나 (막고 반격 판단용)
    private int blockStreak;           // 연속으로 막은 횟수 (연타에 갇혔는지 판단)
    private float lastBlockTime = -99f;

    public bool FacingRight { get { return facingRight; } }
    public bool IsPhase2 { get { return inPhase2; } }
    public string BossName { get { return (p != null) ? p.bossName : profile.bossName; } }
    public string Thinking { get { return thinking; } }

    // 그림 교체(CharacterSprites)용
    public AnimMove CurrentAnimMove
    {
        get
        {
            if (grabHandler != null && grabHandler.IsGrabbing) return AnimMove.Grab;
            if (visual != null && visual.windup == EnemyState.Windup.Grab) return AnimMove.Grab;   // 잡기 예고 = 손 뻗는 그림
            if (animAttack == null) return AnimMove.None;
            if (animAttack == curHeavy) return AnimMove.Heavy;
            if (animAttack == curMedium) return AnimMove.Medium;
            return AnimMove.Light;
        }
    }
    public float AnimMoveStart { get { return animStart; } }
    public AttackData AnimAttack { get { return animAttack; } }

    bool HasTarget { get { return target != null && target.gameObject.activeInHierarchy; } }

    // =========================================================
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        state = GetComponent<CombatantState>();
        visual = GetComponent<EnemyState>();
        myHealth = GetComponent<Health>();

        // 잡기 부품이 없으면 자동으로 붙임 (씬 작업 불필요)
        grabHandler = GetComponent<GrabHandler>();
        if (grabHandler == null) grabHandler = gameObject.AddComponent<GrabHandler>();

        // Hit Box 칸이 비어 있으면 자식에서 찾음 (비어 있으면 공격해도 데미지 0)
        if (hitBox == null) hitBox = GetComponentInChildren<HitBox>(true);
        if (hitBox == null)
            Debug.LogWarning(name + ": 자식 오브젝트에 HitBox가 없어서 공격 판정이 안 나옴.");

        if (hitBox != null) hitBox.gameObject.SetActive(false);
        if (rb != null) rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }
        if (target != null)
        {
            targetState = target.GetComponent<CombatantState>();
            targetCombat = target.GetComponent<PlayerCombat>();
            targetHealth = target.GetComponent<Health>();
            Collider2D col = GrabHandler.GetBody(target);
            if (col != null) targetHalfWidth = col.bounds.extents.x;
        }
        Collider2D myBody = GrabHandler.GetBody(transform);
        if (myBody != null) myHalfWidth = myBody.bounds.extents.x;

        // 한 판 진행 중(타이틀에서 시작)이면 보스 순서(StageFlow)대로 고름.
        // 전투 씬에서 바로 ▶를 누르면 Inspector의 Preset 그대로 (테스트용)
        if (StageFlow.Running)
        {
            preset = StageFlow.CurrentBoss;
            usePhase2 = (preset == BossPreset.Dirty);   // 2페이즈는 3보스(더티)만
        }

        // 샌드백: 성격표는 기본값, 이름만 바꿈 (공격·이동 생각은 Update에서 건너뜀)
        sandbag = GetComponent<SandbagTutorial>();
        if (sandbag != null)
        {
            preset = BossPreset.Custom;
            usePhase2 = false;
            profile.bossName = "샌드백";
        }

        if (preset != BossPreset.Custom) profile = BossProfile.FromPreset(preset);
        if (preset == BossPreset.Dirty) usePhase2 = true;
        if (usePhase2 && phase2Preset != BossPreset.Custom) phase2Profile = BossProfile.FromPreset(phase2Preset);

        // 보스에 맞는 그림으로 갈아입기 (보스 이름 = 그림 폴더 이름)
        CharacterSprites look = GetComponent<CharacterSprites>();
        if (look != null && preset != BossPreset.Custom) look.LoadSet(preset.ToString());

        ApplyProfile(profile);
        thinkTimer = 0.4f;
    }

    // 성격 적용: 기획서 3.2의 보정(데미지/사거리/속도)을 공격 사본에 반영
    void ApplyProfile(BossProfile prof)
    {
        p = prof.WithLevel(CurrentLevel);   // 사본이라 프리셋 원본은 안 바뀜
        p.moveSpeed *= moveSpeedMultiplier;
        curLight = Modify(lightAttack);
        curMedium = Modify(mediumAttack);
        curHeavy = Modify(heavyAttack);
    }

    AttackData Modify(AttackData src)
    {
        AttackData a = src.Clone();
        a.damage += p.damageBonus;

        float r = 1f + p.rangeBonusPercent / 100f;
        a.hitBoxOffset = new Vector2(src.hitBoxOffset.x * r, src.hitBoxOffset.y);
        a.hitBoxSize = new Vector2(src.hitBoxSize.x * r, src.hitBoxSize.y);

        float speed = Mathf.Max(0.3f, 1f + p.attackSpeedPercent / 100f);   // 1보다 작으면 느려짐
        a.startup /= speed;
        a.active /= speed;
        a.recovery /= speed;
        return a;
    }

    // =========================================================
    void Update()
    {
        bool targetDead = (targetHealth != null && targetHealth.IsDead);
        bool meDead = (myHealth != null && myHealth.IsDead);

        if (!HasTarget || targetDead || meDead || !MatchManager.CanFight || p == null)
        {
            if (isActing) StopAction();
            moveMode = Move.Stop;
            thinking = "대기";
            return;
        }

        // 샌드백: 제자리에서 상대만 바라봄. 자세(서기/막기/앉기)는 SandbagTutorial이 정함
        if (sandbag != null)
        {
            if (isActing) StopAction();
            moveMode = Move.Stop;
            thinking = "샌드백";
            return;
        }

        UpdatePerception();
        CheckPhase2();

        // 막는 중 경직: 방어 자세 그대로 유지하고 기다림
        if (state != null && state.InBlockStun)
        {
            if (!wasBlocking || !wasStunned)
            {
                // 새로 막음: 1초 안에 또 막았으면 연속 횟수 증가
                blockStreak = (Time.time - lastBlockTime < 1f) ? blockStreak + 1 : 1;
                lastBlockTime = Time.time;
            }
            state.isGuarding = true;
            thinking = "막는 중";
            wasStunned = true;
            wasBlocking = true;
            return;
        }

        // 경직/잡힘 중이면 하던 행동 취소
        if (state != null && !state.CanAct)
        {
            if (isActing) StopAction();
            thinking = "경직";
            wasStunned = true;
            wasBlocking = false;
            blockStreak = 0;
            return;
        }

        // 맞고 경직이 풀리는 순간: 상대가 아직 몰아치는 중이면 바로 막기
        // (사람이 맞는 동안 뒤 키를 누르고 있는 것과 같음 -> 약공 연타만으로는 못 이기게 함)
        if (wasStunned)
        {
            wasStunned = false;
            bool pressured = targetCombat != null && targetCombat.IsAttacking && !targetCombat.IsGrabbing;

            // 막아낸 직후: 상대의 남은 후딜을 계산해서, 확정으로 닿는 기술이 있으면 딜캐
            // (막히면 손해인 기술을 쓴 상대를 벌줌. 손해가 없는 기술이면 아래로 넘어가 계속 막음)
            if (wasBlocking && pressured && Random.value < p.punishChance)
            {
                // 막는 건 몸으로 바로 느끼므로 반응속도 벌칙 없음
                float window = targetCombat.FreeAt - Time.time;
                if (TryPunish(window, "막고 딜캐", 0f)) return;
            }

            // 연타에 갇힘 (3번 연속 막음): 계속 막기만 하지 않고 흐름을 끊음
            // 거리를 좋아하는 보스는 뒤로 빠지고, 붙어 싸우는 보스는 예고 없이 약공으로 끊어 침
            if (wasBlocking && pressured && blockStreak >= 3 && Random.value < 1f - p.mistakeChance)
            {
                blockStreak = 0;
                if (p.preferredDistance > 0.6f)
                    Begin(ActMove(Move.Away, p.backstepSpeed, p.backstepDuration * 1.5f, false), "연타 피해 빠지기", false);
                else
                    Begin(ActAttack(curLight, 0f, false), "연타 끊기", false);
                return;
            }

            if (pressured && Dist() <= 1.2f && Random.value < p.guardAfterHitChance)
            {
                Begin(ActHold(true, p.guardHoldTime), "맞고 나서 막기", true);
                return;
            }

            // 일어나는 순간 상대가 붙어 있고, 잡기를 자주 쓰는 상대라면 앉아서 잡기를 피함
            // (던지기 -> 다가가서 또 잡기를 반복하는 플레이어 대비)
            if (!pressured && Dist() <= p.closeRange &&
                Random.value < p.adaptStrength * GrabHabit * (1f - p.mistakeChance))
            {
                Begin(ActHold(false, p.crouchHoldTime), "일어나며 앉기", true);
                return;
            }
        }

        // 반응은 쉬고 있거나 끊어도 되는 행동(간보기 등) 중에만
        if (!isActing || actionInterruptible)
        {
            if (TryReact()) return;
        }
        if (isActing) return;

        moveMode = Move.Neutral;
        thinkTimer -= Time.deltaTime;
        if (thinkTimer <= 0f) Think();
    }

    void FixedUpdate()
    {
        if (rb == null || p == null) return;

        if (!HasTarget || !MatchManager.CanFight)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // 경직 중엔 속도를 건드리지 않음 (넉백 유지)
        if (state != null && !state.CanAct) return;

        float dx = target.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f) facingRight = dx > 0f;   // 항상 상대를 봄
        float toward = facingRight ? 1f : -1f;

        float vx = 0f;
        switch (moveMode)
        {
            case Move.Toward: vx = toward * moveSpeedNow; break;
            case Move.Away: vx = -toward * moveSpeedNow; break;
            case Move.Neutral:
                // 간보기: 좋아하는 간격으로 다가가거나 물러남
                float d = Dist();
                if (d > p.preferredDistance + 0.15f) vx = toward * p.moveSpeed;
                else if (d < p.preferredDistance - 0.35f) vx = -toward * p.moveSpeed * 0.7f;
                break;
        }
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    // =========================================================
    // 1·2. 보기 + 버릇
    void UpdatePerception()
    {
        bool grabbing = targetCombat != null && targetCombat.IsGrabbing;
        bool attacking = targetCombat != null && targetCombat.IsAttacking && !grabbing;
        bool recovering = targetCombat != null && targetCombat.IsRecovering;
        float freeAt = (targetCombat != null) ? targetCombat.FreeAt : Time.time;
        float recoveryAt = (targetCombat != null) ? targetCombat.RecoveryStartAt : Time.time;
        float reach = (targetCombat != null) ? targetCombat.CurrentReach : 0f;
        bool guarding = targetState != null && targetState.isGuarding;
        bool crouching = targetState != null && targetState.isCrouching;

        // 새 공격인가: 시작 시각이 바뀌었으면 새 공격.
        // (예전엔 "안 때리다가 때림"만 셌는데, 연타하면 공격이 끊기지 않아 두 번째부터 못 알아봤음)
        float startedAt = attacking ? targetCombat.AnimMoveStart : prevAttackStart;
        bool newAttack = attacking && (!prevAttacking || startedAt != prevAttackStart);

        // 버릇: 시간이 지나면 점점 잊음 (memoryTime 정도면 대부분 잊음)
        float dt = Time.deltaTime;
        float keep = Mathf.Exp(-dt / Mathf.Max(0.5f, p.memoryTime));
        habitGuard = habitGuard * keep + (guarding ? dt : 0f);
        habitCrouch = habitCrouch * keep + (crouching ? dt : 0f);
        habitAttack *= keep;
        habitGrab *= keep;
        if (newAttack) habitAttack += 1f;
        if (grabbing && !prevGrabbing) habitGrab += 1f;
        // 강공 버릇: 강공을 시작할 때마다 +1, 다른 공격을 섞으면 절반으로 (연타가 아니라 콤보니까)
        bool heavy = attacking && targetCombat.CurrentAnimMove == AnimMove.Heavy;
        habitHeavy *= keep;
        if (heavy && newAttack) habitHeavy += 1f;
        else if (newAttack) habitHeavy *= 0.5f;
        prevAttackStart = startedAt;
        prevAttacking = attacking;
        prevGrabbing = grabbing;

        // 기록해두고, reactionTime 전의 모습을 "지금 보이는 것"으로 씀
        Snapshot now = new Snapshot
        {
            time = Time.time,
            attacking = attacking,
            recovering = recovering,
            busy = attacking || grabbing || recovering,
            freeAt = freeAt,
            recoveryAt = recoveryAt,
            reach = reach,
            startedAt = startedAt
        };
        history.Add(now);

        float seeTime = Time.time - p.reactionTime;
        while (history.Count > 1 && history[1].time <= seeTime) history.RemoveAt(0);

        perceivedAttackStart = false;
        if (history[0].time <= seeTime)
        {
            Snapshot seen = history[0];
            perceivedAttackStart = seen.attacking && (!lastSeen.attacking || seen.startedAt != lastSeen.startedAt);
            if (perceivedAttackStart) punishRolled = false;   // 새 공격마다 딜캐 기회도 새로
            perceivedRecovering = seen.recovering;
            perceivedAttacking = seen.attacking;
            perceivedFreeAt = seen.freeAt;
            perceivedRecoveryAt = seen.recoveryAt;
            perceivedReach = seen.reach;
            if (!seen.busy) punishRolled = false;   // 기술이 완전히 끝났으면 다음 기술에 다시 기회
            lastSeen = seen;
        }
    }

    // 버릇을 0~1로 (1 = 아주 자주)
    float GuardHabit { get { return Mathf.Clamp01(habitGuard / (p.memoryTime * 0.6f)); } }
    float CrouchHabit { get { return Mathf.Clamp01(habitCrouch / (p.memoryTime * 0.4f)); } }
    float AttackHabit { get { return Mathf.Clamp01(habitAttack / (p.memoryTime * 0.8f)); } }
    float GrabHabit { get { return Mathf.Clamp01(habitGrab / (p.memoryTime * 0.25f)); } }

    // ----- 강공 연타 대처 -----
    // 강공만 되풀이하는 상대라고 얼마나 확신하나 (0~1). 두 번까지는 봐주고 세 번째부터 의심
    float HeavyHabit { get { return Mathf.Clamp01((habitHeavy - 1.2f) / 1.3f); } }

    // 그걸 알아채고 대처할 확률. 난이도 0.0 = 전혀 못 알아챔, 2.0 = 절반 조금 안 됨, 5.0부터 = 거의 항상
    float ReadHeavy { get { return HeavyHabit * Mathf.Clamp01(CurrentLevel / 5f); } }

    // 플레이어 강공이 닿는 간격 (Inspector 숫자를 바꾸면 저절로 따라감)
    float TargetHeavyReach
    {
        get
        {
            if (targetCombat == null) return 0f;
            AttackData h = targetCombat.heavyAttack;
            return h.hitBoxOffset.x + h.hitBoxSize.x * 0.5f - HitBox.DesignHalfWidth;
        }
    }

    // 강공이 안 닿는 곳에 서서 헛치기를 기다림. 헛치면 TryReact의 딜캐가 파고듦
    IEnumerator ActBait(float time)
    {
        float t = 0f;
        while (t < time)
        {
            float d = Dist();
            float safe = TargetHeavyReach + 0.3f;
            moveSpeedNow = p.moveSpeed;
            if (d < safe - 0.1f) moveMode = Move.Away;
            else if (d > safe + 0.25f) moveMode = Move.Toward;
            else moveMode = Move.Stop;
            t += Time.deltaTime;
            yield return null;
        }
        EndAction();
    }

    // 3. 반응
    bool TryReact()
    {
        float d = Dist();

        // 딜캐: 상대가 후딜 중인 게 보임 (반응속도만큼 늦게 보임).
        // 남은 후딜 시간 안에 닿는 기술 중 가장 아픈 걸로 확정 반격.
        // 내가 하던 행동이 끝난 뒤에도 상대가 아직 후딜이면 기회가 남아 있음
        if (perceivedRecovering && !punishRolled)
        {
            punishRolled = true;
            if (Random.value < Mathf.Max(p.punishChance * (1f - p.mistakeChance), ReadHeavy * 0.9f))
            {
                // 기획서 4.3: 잡기를 앉아서 피했으면 긴 후딜 -> 보통 강공이 들어감
                bool dodgedGrab = state != null && state.isCrouching;
                if (TryPunish(perceivedFreeAt - Time.time, dodgedGrab ? "앉기 회피 → 딜캐" : "딜캐", 0f))
                    return true;
            }
        }

        // 헛스윙 딜캐: 상대가 "안 닿는 거리"에서 휘두르기 시작한 게 보임
        // -> 후딜이 시작될 때 맞도록 맞춰서 파고듦 (사람이 "저거 안 닿네" 하고 미리 움직이는 것)
        if (perceivedAttacking && !punishRolled && d > perceivedReach + 0.1f)
        {
            punishRolled = true;
            if (Random.value < Mathf.Max(p.punishChance * (1f - p.mistakeChance), ReadHeavy * 0.9f))
            {
                if (TryPunish(perceivedFreeAt - Time.time, "헛친 거 딜캐", perceivedRecoveryAt))
                    return true;
            }
        }

        // 상대가 공격을 시작함 -> 방어 (공격을 자주 하는 상대일수록 더 잘 막음)
        if (perceivedAttackStart && d <= 1.2f)
        {
            float chance = p.reactGuardChance * (1f - p.mistakeChance) + 0.3f * p.adaptStrength * AttackHabit;
            if (Random.value < Mathf.Min(0.9f, chance))
            {
                Begin(ActHold(true, p.guardHoldTime), "보고 막기", false);
                return true;
            }
        }
        return false;
    }

    // 4. 판단
    void Think()
    {
        float d = Dist();
        float k = 3f * p.adaptStrength;   // 버릇 읽기 세기 (최대 4배까지 가중치 증가)

        optActs.Clear();
        optWeights.Clear();

        // 강공만 연타하는 상대: 뛰어들지 않음
        //  닿는 거리 안이면 막고(막으면 딜캐 기회), 밖이면 안 닿는 곳에서 헛치기를 기다림
        if (Random.value < ReadHeavy)
        {
            if (d <= TargetHeavyReach && Random.value < 0.6f) Begin(ActHold(true, p.guardHoldTime), "강공 읽고 막기", true);
            else Begin(ActBait(1.2f), "강공 헛치기 기다리기", true);
            return;
        }

        if (d <= p.closeRange)
        {
            bool anyReach = false;
            if (CanReach(curLight, d)) { AddOption(Act.Light, p.wLight); anyReach = true; }
            if (CanReach(curMedium, d)) { AddOption(Act.Medium, p.wMedium); anyReach = true; }
            if (CanReach(curHeavy, d)) { AddOption(Act.Heavy, p.wHeavy * (1f + k * CrouchHabit)); anyReach = true; }   // 앉기엔 강공
            if (d <= GrabReach()) { AddOption(Act.Grab, p.wGrab * (1f + k * GuardHabit)); anyReach = true; }        // 방어엔 잡기
            AddOption(Act.Guard, p.wGuard * (1f + k * AttackHabit));                                               // 공격엔 방어
            AddOption(Act.Crouch, p.wCrouch * (1f + k * GrabHabit));                                               // 잡기엔 앉기
            AddOption(Act.Backstep, p.wBackstep);
            if (!anyReach) AddOption(Act.Approach, 2f);
        }
        else if (d <= p.midRange)
        {
            AddOption(Act.Approach, p.wApproach);
            AddOption(Act.DashIn, p.wDashIn);
            AddOption(Act.Poke, p.wPoke);
            AddOption(Act.Wait, p.wWait);
            AddOption(Act.Retreat, p.wRetreat);
        }
        else
        {
            AddOption(Act.Approach, p.wFarApproach);
            AddOption(Act.DashIn, p.wFarDash);
            AddOption(Act.Wait, p.wFarWait);
        }

        DoAct(Pick());
        thinkTimer = p.thinkInterval + Random.Range(-p.thinkRandomness, p.thinkRandomness);
    }

    void AddOption(Act a, float weight)
    {
        if (weight <= 0f) return;
        optActs.Add(a);
        optWeights.Add(weight);
    }

    // 가중치 랜덤: 무게가 큰 행동일수록 잘 뽑힘
    Act Pick()
    {
        float total = 0f;
        foreach (float w in optWeights) total += w;
        if (total <= 0f) return Act.None;

        float r = Random.value * total;
        for (int i = 0; i < optActs.Count; i++)
        {
            r -= optWeights[i];
            if (r <= 0f) return optActs[i];
        }
        return optActs[optActs.Count - 1];
    }

    void DoAct(Act a)
    {
        switch (a)
        {
            case Act.Light: Begin(ActAttack(curLight, 1f, false), "약공", false); break;
            case Act.Medium: Begin(ActAttack(curMedium, 1f, false), "중공", false); break;
            case Act.Heavy: Begin(ActAttack(curHeavy, 1f, true), "강공", false); break;
            case Act.Grab: Begin(ActGrab(), "잡기", false); break;
            // 방어·앉기 중에도 반응 가능 = 막고 반격, 피하고 반격
            case Act.Guard: Begin(ActHold(true, p.guardHoldTime), "방어", true); break;
            case Act.Crouch: Begin(ActHold(false, p.crouchHoldTime), "앉기", true); break;
            case Act.Backstep: Begin(ActMove(Move.Away, p.backstepSpeed, p.backstepDuration, false), "뒤로 빠지기", false); break;
            case Act.Approach: Begin(ActMove(Move.Toward, p.moveSpeed, 0.35f, true), "다가가기", true); break;
            case Act.DashIn: Begin(ActDashIn(), "대시 접근", false); break;
            case Act.Poke: Begin(ActPoke(), "견제", false); break;
            case Act.Wait: Begin(ActWait(p.waitTime), "간보기", true); break;
            case Act.Retreat: Begin(ActMove(Move.Away, p.moveSpeed * 0.8f, 0.4f, false), "거리 벌리기", true); break;
        }
    }

    // 2페이즈
    void CheckPhase2()
    {
        if (!usePhase2 || inPhase2 || myHealth == null || myHealth.maxHealth <= 0) return;
        if (myHealth.currentHealth <= 0) return;
        if ((float)myHealth.currentHealth / myHealth.maxHealth > phase2HealthRatio) return;

        inPhase2 = true;
        StopAction();
        ApplyProfile(phase2Profile);

        // 2페이즈 그림으로 갈아입기 (더티: 너클 -> 단검)
        CharacterSprites look = GetComponent<CharacterSprites>();
        if (look != null && phase2Preset != BossPreset.Custom) look.LoadSet(phase2Preset.ToString());
        MatchManager.Announce(p.bossName, 1.2f);
        CombatFeedback.Instance.Shake(0.2f, 0.3f);
        Debug.Log(gameObject.name + " 2페이즈 돌입: " + p.bossName);
        Begin(ActWait(0.6f), "페이즈 전환", false);
    }

    // =========================================================
    // 5. 행동 실행
    void Begin(IEnumerator routine, string label, bool interruptible)
    {
        StopAction();
        thinking = label;
        isActing = true;                       // StartCoroutine보다 먼저 (즉시 끝나는 행동 대비)
        actionInterruptible = interruptible;
        actionRoutine = StartCoroutine(routine);
    }

    void EndAction()
    {
        isActing = false;
        actionInterruptible = false;
        actionRoutine = null;
        moveMode = Move.Neutral;
        SetWindup(EnemyState.Windup.None);
        animAttack = null;
        thinkTimer = p.thinkInterval * 0.5f;
    }

    void StopAction()
    {
        // StopAllCoroutines: 행동 안에서 yield return으로 이어 붙인 단계(AttackSteps 등)까지 확실히 멈춤.
        // 이 컴포넌트는 행동 코루틴만 돌리므로 안전함
        StopAllCoroutines();
        actionRoutine = null;
        isActing = false;
        actionInterruptible = false;

        if (hitBox != null) hitBox.Deactivate();
        if (grabHandler != null && grabHandler.IsGrabbing) grabHandler.CancelGrab();
        SetWindup(EnemyState.Windup.None);
        animAttack = null;
        if (state != null)
        {
            if (!state.InBlockStun) state.isGuarding = false;
            state.isCrouching = false;
        }
        moveMode = Move.Neutral;
    }

    IEnumerator ActAttack(AttackData a, float telegraphScale, bool bigMove)
    {
        yield return AttackSteps(a, telegraphScale);
        if (bigMove) yield return Rest();
        EndAction();
    }

    IEnumerator ActGrab()
    {
        yield return GrabSteps();
        yield return Rest();
        EndAction();
    }

    IEnumerator ActHold(bool guard, float time)
    {
        moveMode = Move.Stop;
        if (state != null)
        {
            if (guard) state.isGuarding = true;
            else state.isCrouching = true;
        }
        yield return new WaitForSeconds(time);
        if (state != null)
        {
            if (!state.InBlockStun) state.isGuarding = false;
            state.isCrouching = false;
        }
        EndAction();
    }

    IEnumerator ActMove(Move mode, float speed, float time, bool stopWhenClose)
    {
        moveMode = mode;
        moveSpeedNow = speed;
        float t = 0f;
        while (t < time)
        {
            if (stopWhenClose && Dist() <= p.preferredDistance) break;
            t += Time.deltaTime;
            yield return null;
        }
        EndAction();
    }

    IEnumerator ActWait(float time)
    {
        moveMode = Move.Stop;
        yield return new WaitForSeconds(time);
        EndAction();
    }

    // 대시로 파고든 뒤 바로 공격 또는 잡기
    IEnumerator ActDashIn()
    {
        moveMode = Move.Toward;
        moveSpeedNow = p.dashSpeed;
        float t = 0f;
        while (t < p.dashDuration && Dist() > p.closeRange * 0.5f)
        {
            t += Time.deltaTime;
            yield return null;
        }
        moveMode = Move.Stop;

        float d = Dist();
        if (d <= GrabReach() && Random.value < 0.25f + 0.5f * p.adaptStrength * GuardHabit)
            yield return GrabSteps();
        else if (CanReach(curMedium, d))
            yield return AttackSteps(curMedium, 0.7f);
        else if (CanReach(curLight, d))
            yield return AttackSteps(curLight, 0.7f);
        EndAction();
    }

    // 한 발 들어가며 긴 공격 (아웃복서의 주무기)
    IEnumerator ActPoke()
    {
        AttackData a = CanReach(curMedium, Dist()) ? curMedium : curHeavy;

        moveMode = Move.Toward;
        moveSpeedNow = p.moveSpeed * 1.2f;
        float t = 0f;
        while (!CanReach(a, Dist()) && t < 0.5f)
        {
            t += Time.deltaTime;
            yield return null;
        }
        moveMode = Move.Stop;

        if (CanReach(a, Dist()))
        {
            yield return AttackSteps(a, 1f);
            if (a == curHeavy) yield return Rest();
        }
        EndAction();
    }

    // ----- 공통 단계 -----
    IEnumerator AttackSteps(AttackData a, float telegraphScale)
    {
        moveMode = Move.Stop;
        animAttack = a;
        animStart = float.MaxValue;   // 예고 중: 준비 그림 유지

        if (telegraphScale > 0f)
        {
            SetWindup(EnemyState.Windup.Attack);                // 예고: 노랑 번쩍임
            yield return new WaitForSeconds(p.telegraphTime * telegraphScale);
            SetWindup(EnemyState.Windup.None);
        }

        animStart = Time.time;   // 여기서부터 선딜

        // 휘두르는 소리는 예고가 끝나고 실제로 휘두르기 시작할 때
        CombatFeedback.Instance.PlaySound(a.swingSound);

        yield return new WaitForSeconds(a.startup);
        if (hitBox != null) hitBox.Activate(a, transform, facingRight);

        yield return new WaitForSeconds(a.active);
        if (hitBox != null) hitBox.Deactivate();

        bool connected = hitBox != null && hitBox.HitConfirmed;
        bool blocked = connected && targetState != null && targetState.InBlockStun;

        // 콤보: 맞았으면 후딜을 끊고 더 강한 공격으로 (예고 없이)
        if (connected && !blocked)
        {
            AttackData next = (a == curLight) ? curMedium : (a == curMedium) ? curHeavy : null;
            if (next != null && Random.value < p.comboChance)
            {
                thinking = "콤보";
                yield return AttackSteps(next, 0f);
                yield break;
            }
        }

        yield return new WaitForSeconds(a.recovery);
        animAttack = null;

        // 가드 압박: 막혔으면 상대 가드 경직이 풀리는 순간 잡기로 섞음 (짧은 예고)
        if (blocked && Random.value < p.pressureGrabChance && Dist() <= grab.reach + 0.25f)
        {
            thinking = "막게 하고 잡기";
            yield return GrabSteps(0.5f);
        }
    }

    IEnumerator GrabSteps(float telegraphScale = 1f)
    {
        moveMode = Move.Stop;

        if (telegraphScale > 0f)
        {
            SetWindup(EnemyState.Windup.Grab);                  // 예고: 보라 번쩍임 = 앉아서 피해라
            yield return new WaitForSeconds(p.telegraphTime * telegraphScale);
            SetWindup(EnemyState.Windup.None);
        }

        // 가드 경직 중인 상대는 못 잡으니 풀릴 때까지 아주 잠깐 기다림
        float waitBlock = 0f;
        while (targetState != null && targetState.InBlockStun && waitBlock < 0.3f)
        {
            waitBlock += Time.deltaTime;
            yield return null;
        }

        // 다가가는 사이 간격이 벌어졌으면 살짝 붙음
        float approach = 0f;
        while (Dist() > grab.reach && approach < 0.15f)
        {
            moveMode = Move.Toward;
            moveSpeedNow = p.dashSpeed;
            approach += Time.deltaTime;
            yield return null;
        }
        moveMode = Move.Stop;

        if (grabHandler == null) yield break;
        grabHandler.StartGrab(grab, facingRight);
        while (grabHandler.IsGrabbing) yield return null;
    }

    // 강공만 쓰는 상대라면, 내 기술이 끝나자마자 바로 막음 (때린 자리에 서 있다가 다음 강공을 맞지 않게)
    // 막는 동안에도 반응할 수 있어서, 강공을 막으면 딜캐로 이어짐
    IEnumerator GuardIfReadHeavy()
    {
        if (state == null || Dist() > TargetHeavyReach + 0.5f || Random.value >= ReadHeavy) yield break;
        thinking = "때리고 막기";
        moveMode = Move.Stop;
        state.isGuarding = true;
        actionInterruptible = true;
        yield return new WaitForSeconds(p.guardHoldTime);
        if (!state.InBlockStun) state.isGuarding = false;
    }

    IEnumerator Rest()
    {
        // 강공을 노리는 상대 앞에서는 숨을 고르지 않고 막음
        if (Dist() <= TargetHeavyReach + 0.5f && Random.value < ReadHeavy)
        {
            yield return GuardIfReadHeavy();
            yield break;
        }
        if (p.restAfterBigMove <= 0f) yield break;
        thinking = "숨 고르기";
        moveMode = Move.Stop;
        yield return new WaitForSeconds(p.restAfterBigMove);
    }

    // ----- 딜캐 계산기 -----
    // window초 안에 닿는 기술 중 가장 아픈 것을 고름. 멀면 대시로 파고드는 시간까지 계산.
    // 찾으면 실행하고 true
    // earliestHit: 이 시각 전에 맞히면 안 됨 (상대 판정이 아직 살아 있음). 0이면 상관없음
    bool TryPunish(float window, string label, float earliestHit)
    {
        if (window <= 0.05f) return false;
        float now = Time.time;
        float gap = Dist();
        const float margin = 0.03f;   // 반 박자 여유 (빠듯하면 안 함)

        AttackData bestAttack = null;
        bool bestIsGrab = false;
        float bestDash = 0f;
        int bestDamage = -1;

        // 잡기: 후딜 중인 상대는 앉을 수 없으니 거리만 맞으면 확정
        bool grabbable = targetState == null || (!targetState.IsGrabImmune && !targetState.InBlockStun);
        if (grabbable)
        {
            float dash = DashTimeFor(grab.reach, gap);
            if (dash >= 0f && dash + grab.startup + margin <= window && grab.damage > bestDamage)
            {
                bestDamage = grab.damage; bestIsGrab = true; bestAttack = null; bestDash = dash;
            }
        }

        AttackData[] attacks = { curHeavy, curMedium, curLight };
        foreach (AttackData a in attacks)
        {
            float reach = a.hitBoxOffset.x + a.hitBoxSize.x * 0.5f - HitBox.DesignHalfWidth;
            float dash = DashTimeFor(reach, gap);
            if (dash < 0f) continue;
            if (dash + a.startup + margin > window) continue;
            if (a.damage > bestDamage)
            {
                bestDamage = a.damage; bestIsGrab = false; bestAttack = a; bestDash = dash;
            }
        }

        if (bestDamage < 0) return false;

        // 너무 일찍 도착하면 상대 판정에 맞으니, 후딜이 시작될 때 맞도록 출발을 늦춤
        float startup = bestIsGrab ? grab.startup : bestAttack.startup;
        float delay = Mathf.Max(0f, earliestHit - (now + bestDash + startup));
        // 대시로 파고드는 경우: 맞히는 순간만이 아니라 "주먹이 닿는 곳에 들어서는 순간"도 상대 판정이 끝난 뒤여야 함
        // (이게 없으면 휘두르는 주먹 안으로 뛰어들어 스스로 맞음)
        if (bestDash > 0f && earliestHit > 0f)
        {
            float enter = Mathf.Max(0f, gap - perceivedReach) / Mathf.Max(1f, p.dashSpeed);   // 주먹이 닿는 곳까지 들어가는 데 걸리는 시간
            delay = Mathf.Max(delay, earliestHit + 0.03f - (now + enter));
        }
        if (bestDash + delay + startup + margin > window) return false;

        Begin(ActPunish(bestAttack, bestIsGrab, bestDash, delay), label, false);
        return true;
    }

    // reach까지 다가가는 데 필요한 대시 시간 (이미 닿으면 0, 너무 멀면 -1)
    float DashTimeFor(float reach, float gap)
    {
        if (gap <= reach) return 0f;
        float t = (gap - reach + 0.05f) / Mathf.Max(1f, p.dashSpeed);
        return (t <= 0.35f) ? t : -1f;
    }

    IEnumerator ActPunish(AttackData a, bool useGrab, float dashTime, float delay)
    {
        if (delay > 0f)
        {
            moveMode = Move.Stop;
            yield return new WaitForSeconds(delay);
        }
        if (dashTime > 0f)
        {
            moveMode = Move.Toward;
            moveSpeedNow = p.dashSpeed;
            yield return new WaitForSeconds(dashTime);
        }
        moveMode = Move.Stop;

        if (useGrab) yield return GrabSteps(0f);
        else yield return AttackSteps(a, 0f);    // 딜캐는 예고 없이 + 맞으면 콤보로 이어짐
        yield return GuardIfReadHeavy();
        EndAction();
    }

    // ----- 거리 계산 -----
    // 모든 거리는 "중심끼리"가 아니라 "몸 끝과 몸 끝 사이 간격"
    // (덩치가 큰 적은 중심끼리 가까워질 수 없어서, 중심 거리로 재면 근접 구간에 영영 못 들어감)
    float Dist()
    {
        if (target == null) return 999f;
        float center = Mathf.Abs(target.position.x - transform.position.x);
        return Mathf.Max(0f, center - myHalfWidth - targetHalfWidth);
    }

    // 이 공격이 지금 간격에서 닿는가 (HitBox가 몸 폭만큼 앞으로 밀어주므로 몸 크기와 무관)
    bool CanReach(AttackData a, float gap)
    {
        float reach = a.hitBoxOffset.x + a.hitBoxSize.x * 0.5f - HitBox.DesignHalfWidth;
        return gap <= reach;
    }

    float GrabReach()
    {
        return grab.reach;
    }

    void SetWindup(EnemyState.Windup w)
    {
        if (visual != null) visual.windup = w;
    }

    // 씬 뷰: 몸 앞 끝에서부터의 간격 표시
    // 초록 = 근접 구간 끝, 노랑 = 중거리 구간 끝, 하늘 = 좋아하는 간격
    void OnDrawGizmosSelected()
    {
        BossProfile g = (p != null) ? p : profile;
        if (g == null) return;
        Collider2D body = GrabHandler.GetBody(transform);
        float half = (body != null) ? body.bounds.extents.x : HitBox.DesignHalfWidth;
        float dir = facingRight ? 1f : -1f;
        Vector3 edge = transform.position + new Vector3(dir * half, 0f, 0f);

        DrawMark(edge, dir, g.closeRange, new Color(0.3f, 1f, 0.3f, 0.8f));
        DrawMark(edge, dir, g.midRange, new Color(1f, 0.9f, 0.2f, 0.6f));
        DrawMark(edge, dir, g.preferredDistance, new Color(0.4f, 0.8f, 1f, 0.8f));
    }

    void DrawMark(Vector3 edge, float dir, float gap, Color c)
    {
        Gizmos.color = c;
        Vector3 x = edge + new Vector3(dir * gap, 0f, 0f);
        Gizmos.DrawLine(x + new Vector3(0f, -1.5f, 0f), x + new Vector3(0f, 1.5f, 0f));
    }
}