using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("상대 (비워두면 씬의 EnemyBase를 자동으로 찾음)")]
    public Transform opponent;

    [Header("이동")]
    public float moveSpeed = 5f;

    // 예전 jumpForce(씬에 5로 저장돼 있었음)는 일부러 없앰 -> 아래 값이 새로 적용됨
    [Header("점프 (높이와 꼭대기까지 시간으로 정함 - 중력·점프 힘은 자동 계산)")]
    [Tooltip("최고 높이 (칸). 플레이어 키는 2칸")]
    public float jumpHeight = 2.5f;
    [Tooltip("꼭대기까지 걸리는 시간 (초). 작을수록 휙 뜨고 빨리 떨어짐")]
    public float jumpTimeToApex = 0.32f;
    [Tooltip("착지 직전·공격 끝나기 직전에 이 시간 안에 누른 W도 기억했다가 바로 뜀")]
    public float jumpBufferTime = 0.12f;
    [Tooltip("발이 땅에서 막 떨어진 뒤에도 이 시간 동안은 점프 가능")]
    public float coyoteTime = 0.08f;
    public Transform groundCheck;
    public float groundCheckRadius = 0.2f;
    public LayerMask groundLayer;

    [Header("대시")]
    public float dashSpeed = 15f;
    public float dashDuration = 0.15f;
    public float dashCooldown = 0.5f;
    public float doubleTapTime = 0.3f;

    [Header("방향 전환")]
    // 상대와 거의 겹쳐 있을 때 방향이 매 프레임 뒤집히며 떨리는 걸 막는 여유 거리
    public float turnDeadZone = 0.1f;

    private Rigidbody2D rb;
    private bool isGrounded;
    private float lastJumpPressTime = -999f;
    private float lastGroundedTime = -999f;
    private float lastJumpTime = -999f;
    private float appliedJumpHeight = -1f, appliedJumpTime = -1f;

    // 높이 H를 시간 T 만에 올라가려면: 중력 g = 2H/T², 처음 속도 v = 2H/T
    float JumpGravity { get { return 2f * jumpHeight / (jumpTimeToApex * jumpTimeToApex); } }
    float JumpVelocity { get { return 2f * jumpHeight / jumpTimeToApex; } }

    void ApplyJumpPhysics()
    {
        if (rb == null || jumpTimeToApex <= 0.01f) return;
        if (appliedJumpHeight == jumpHeight && appliedJumpTime == jumpTimeToApex) return;   // 바뀐 게 없으면 생략
        float worldGravity = Mathf.Abs(Physics2D.gravity.y);
        if (worldGravity > 0.01f) rb.gravityScale = JumpGravity / worldGravity;
        appliedJumpHeight = jumpHeight;
        appliedJumpTime = jumpTimeToApex;
    }
    private bool facingRight = true;

    private bool isDashing = false;
    private float dashTimeLeft = 0f;
    private float dashCooldownLeft = 0f;
    private float dashDir = 1f;              // 대시 시작 순간의 방향을 고정
    private float lastForwardPressTime = -1f;
    private KeyCode lastForwardKey = KeyCode.None;

    private CombatantState state;
    private PlayerCombat combat;

    // 히트박스 방향/스프라이트 반전에서 참조함
    public bool FacingRight { get { return facingRight; } }

    // "앞/뒤"는 화면 기준이 아니라 상대 기준 (격투 게임 표준)
    // 상대가 오른쪽에 있으면 앞=D, 뒤=A / 왼쪽에 있으면 앞=A, 뒤=D
    public KeyCode ForwardKey { get { return facingRight ? KeyCode.D : KeyCode.A; } }
    public KeyCode BackKey { get { return facingRight ? KeyCode.A : KeyCode.D; } }

    bool HasOpponent { get { return opponent != null && opponent.gameObject.activeInHierarchy; } }

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        state = GetComponent<CombatantState>();
        combat = GetComponent<PlayerCombat>();

        // 가만히 서있을 때 물리 엔진이 재워버려서 트리거가 씹히는 문제 방지
        if (rb != null) rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

        if (opponent == null)
        {
            EnemyBase enemy = FindFirstObjectByType<EnemyBase>();
            if (enemy != null) opponent = enemy.transform;
        }
    }

    void Update()
    {
        if (groundCheck != null)
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        // 막 뛴 직후 잠깐은 발이 아직 땅에 걸쳐 있어도 착지로 치지 않음 (이중 점프 방지)
        if (isGrounded && Time.time - lastJumpTime > 0.1f) lastGroundedTime = Time.time;

        // W는 언제 눌렀든 기억 (경직·공격이 끝나는 순간 바로 뛸 수 있게)
        if (Input.GetKeyDown(KeyCode.W)) lastJumpPressTime = Time.time;

        ApplyJumpPhysics();   // Inspector에서 높이/시간을 바꾸면 플레이 중에도 바로 반영

        if (dashCooldownLeft > 0f) dashCooldownLeft -= Time.deltaTime;

        // 경직/잡힘 중엔 입력 전부 무시 (넉백에 몸을 맡김)
        if (state != null && !state.CanAct)
        {
            isDashing = false;
            return;
        }

        // 라운드 시작 전 / KO 후엔 조작 불가
        if (!MatchManager.CanFight)
        {
            isDashing = false;
            return;
        }

        bool attacking = (combat != null && combat.IsAttacking);

        // 공격/잡기 중이면 대시 즉시 종료 (대시로 공격 캔슬 방지)
        if (attacking) isDashing = false;

        // 방향은 공격·대시 중이 아닐 때만 갱신 (휘두르는 도중에 몸이 돌아가지 않게)
        if (!attacking && !isDashing) UpdateFacing();

        bool canAct = !attacking && (state == null || !state.isCrouching);

        // 앞 방향키 더블탭 = 앞 대시
        if (canAct)
        {
            KeyCode fwd = ForwardKey;
            if (Input.GetKeyDown(fwd))
            {
                bool sameKey = (lastForwardKey == fwd);
                if (sameKey && Time.time - lastForwardPressTime <= doubleTapTime && dashCooldownLeft <= 0f)
                    StartDash();
                lastForwardPressTime = Time.time;
                lastForwardKey = fwd;
            }
        }

        // 점프 (버퍼 + 코요테 타임)
        bool jumpQueued = Time.time - lastJumpPressTime <= jumpBufferTime;
        bool onGround = Time.time - lastGroundedTime <= coyoteTime;
        if (jumpQueued && onGround && !isDashing && canAct)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, JumpVelocity);
            lastJumpPressTime = -999f;
            lastGroundedTime = -999f;
            lastJumpTime = Time.time;
        }

        if (isDashing)
        {
            dashTimeLeft -= Time.deltaTime;
            if (dashTimeLeft <= 0f) isDashing = false;
        }
    }

    void UpdateFacing()
    {
        if (HasOpponent)
        {
            // 항상 상대를 바라봄
            float diff = opponent.position.x - transform.position.x;
            if (diff > turnDeadZone) facingRight = true;
            else if (diff < -turnDeadZone) facingRight = false;
            // 데드존 안이면 이전 방향 유지
        }
        else
        {
            // 상대가 없거나 쓰러졌으면 이동 방향을 바라봄 (예전 방식)
            if (Input.GetKey(KeyCode.D)) facingRight = true;
            else if (Input.GetKey(KeyCode.A)) facingRight = false;
        }
    }

    void FixedUpdate()
    {
        // 경직 중이면 속도를 건드리지 않음 - 안 그러면 넉백이 즉시 지워짐
        if (state != null && state.IsStunned) return;

        bool canMove = MatchManager.CanFight;
        if (state != null && state.isCrouching) canMove = false;
        if (combat != null && combat.IsAttacking) canMove = false;

        // 대시보다 먼저 검사해야 공격/잡기 중 대시 이동이 안 섞임
        if (!canMove)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        if (isDashing)
        {
            rb.linearVelocity = new Vector2(dashDir * dashSpeed, rb.linearVelocity.y);
            return;
        }

        // 걷기는 화면 기준 그대로 (A=왼쪽, D=오른쪽)
        float moveInput = 0f;
        if (Input.GetKey(KeyCode.D)) moveInput = 1f;
        if (Input.GetKey(KeyCode.A)) moveInput = -1f;

        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
    }

    void StartDash()
    {
        isDashing = true;
        dashTimeLeft = dashDuration;
        dashCooldownLeft = dashCooldown;
        dashDir = facingRight ? 1f : -1f;
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}
