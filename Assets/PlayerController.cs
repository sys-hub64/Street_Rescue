using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [Header("이동")]
    public float moveSpeed = 5f;

    [Header("점프")]
    public float jumpForce = 8f;
    public Transform groundCheck;
    public float groundCheckRadius = 0.2f;
    public LayerMask groundLayer;

    [Header("대시")]
    public float dashSpeed = 15f;
    public float dashDuration = 0.15f;
    public float dashCooldown = 0.5f;
    public float doubleTapTime = 0.3f;

    private Rigidbody2D rb;
    private bool isGrounded;
    private bool facingRight = true;

    private bool isDashing = false;
    private float dashTimeLeft = 0f;
    private float dashCooldownLeft = 0f;
    private float lastDPressTime = -1f;

    private CombatantState state;
    private PlayerCombat combat;

    // 히트박스 방향/스프라이트 반전에서 참조함
    public bool FacingRight { get { return facingRight; } }

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        state = GetComponent<CombatantState>();
        combat = GetComponent<PlayerCombat>();

        // 가만히 서있을 때 물리 엔진이 재워버려서 트리거가 씹히는 문제 방지
        if (rb != null) rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
    }

    void Update()
    {
        if (groundCheck != null)
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

        if (dashCooldownLeft > 0f) dashCooldownLeft -= Time.deltaTime;

        // 경직 중엔 입력 전부 무시 (넉백에 몸을 맡김)
        if (state != null && state.IsStunned)
        {
            isDashing = false;
            return;
        }

        bool canAct = (state == null || !state.isCrouching);

        // D 더블탭 = 앞 대시
        if (Input.GetKeyDown(KeyCode.D) && canAct)
        {
            if (Time.time - lastDPressTime <= doubleTapTime && dashCooldownLeft <= 0f)
                StartDash();
            lastDPressTime = Time.time;
        }

        // 점프
        if (Input.GetKeyDown(KeyCode.W) && isGrounded && !isDashing && canAct)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);

        if (isDashing)
        {
            dashTimeLeft -= Time.deltaTime;
            if (dashTimeLeft <= 0f) isDashing = false;
        }
    }

    void FixedUpdate()
    {
        // 경직 중이면 속도를 건드리지 않음 - 안 그러면 넉백이 즉시 지워짐
        if (state != null && state.IsStunned) return;

        if (isDashing)
        {
            float dashDir = facingRight ? 1f : -1f;
            rb.linearVelocity = new Vector2(dashDir * dashSpeed, rb.linearVelocity.y);
            return;
        }

        bool canMove = true;
        if (state != null && state.isCrouching) canMove = false;
        if (combat != null && combat.IsAttacking) canMove = false;

        if (!canMove)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        float moveInput = 0f;
        if (Input.GetKey(KeyCode.D)) moveInput = 1f;
        if (Input.GetKey(KeyCode.A)) moveInput = -1f;

        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);

        if (moveInput > 0f) facingRight = true;
        else if (moveInput < 0f) facingRight = false;
    }

    void StartDash()
    {
        isDashing = true;
        dashTimeLeft = dashDuration;
        dashCooldownLeft = dashCooldown;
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
