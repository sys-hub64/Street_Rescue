using UnityEngine;

public class Health : MonoBehaviour
{
    [Header("체력")]
    public int maxHealth = 100;
    public int currentHealth;

    [Header("가드")]
    [Range(0f, 1f)]
    public float guardDamageReduction = 1.0f;  // 1.0 = 완전 무효
    public float guardKnockbackRatio = 0.5f;   // 가드해도 절반은 밀림 (가드백)
    public float guardStunRatio = 0.35f;       // 가드 경직은 짧게

    [Header("앉기 페널티")]
    public float crouchHeavyMultiplier = 1.2f; // 앉은 상태 강공 피격 시 데미지 배율

    [Header("피격 연출")]
    public float hitFlashDuration = 0.1f;

    [Header("효과음 (비워두면 소리 없음)")]
    public AudioClip guardSound;   // 완전히 막았을 때

    // 누군가 쓰러지면 알림 (MatchManager가 승패 판정에 씀)
    public static event System.Action<Health> Died;

    private SpriteRenderer sr;
    private Color originalColor;
    private float flashTimeLeft = 0f;

    private CombatantState state;
    private Rigidbody2D rb;

    public bool IsFlashing { get { return flashTimeLeft > 0f; } }
    public bool IsDead { get; private set; }

    void Start()
    {
        currentHealth = maxHealth;

        sr = GetComponent<SpriteRenderer>();
        if (sr != null) originalColor = sr.color;

        state = GetComponent<CombatantState>();
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        if (flashTimeLeft > 0f)
        {
            // 히트스톱(timeScale=0) 중에도 흘러야 하므로 unscaled 사용
            flashTimeLeft -= Time.unscaledDeltaTime;

            if (flashTimeLeft <= 0f && sr != null && state == null)
                sr.color = originalColor;
        }
    }

    // ===== 일반 공격 피격 =====
    public void TakeHit(AttackData data, Transform attacker)
    {
        if (IsDead) return;   // KO 연출 중 추가타 무시

        int damage = data.damage;
        float knockback = data.knockbackForce;
        float stun = data.stunDuration;
        float upForce = data.knockbackUp;
        bool guarded = false;

        // --- 가드 판정 ---
        if (state != null && state.isGuarding)
        {
            guarded = true;
            int blocked = Mathf.RoundToInt(damage * guardDamageReduction);
            damage -= blocked;

            knockback *= guardKnockbackRatio;
            stun *= guardStunRatio;
            upForce = 0f;   // 가드 중엔 안 뜸

            Debug.Log(gameObject.name + " 가드! 막음: " + blocked + " / 관통: " + damage);
        }
        // --- 앉기 + 강공 판정 (기획서 4.3) ---
        else if (state != null && state.isCrouching && data.isHeavy)
        {
            damage = Mathf.RoundToInt(damage * crouchHeavyMultiplier);
            Debug.Log(gameObject.name + " 앉기 중 강공 피격! 추가 데미지");
        }

        // --- 타격 반응 ---
        ApplyKnockback(attacker, knockback, upForce);
        if (state != null)
        {
            if (guarded) state.ApplyBlockStun(stun);   // 막았으면 방어 자세 유지
            else state.ApplyStun(stun);
        }

        CombatFeedback.Instance.HitStop(data.hitStopDuration);
        if (!guarded && data.shakeStrength > 0f)
            CombatFeedback.Instance.Shake(data.shakeStrength, 0.12f);

        // --- 데미지 적용 ---
        if (damage > 0)
        {
            CombatFeedback.Instance.PlaySound(data.hitSound);
            ApplyDamage(damage, Color.red);
        }
        else
        {
            CombatFeedback.Instance.PlaySound(guardSound);
            FlashColor(Color.cyan);   // 완전 가드 성공
        }
    }

    // ===== 잡기 피격 (가드를 무시하고 관통) =====
    public void TakeGrabDamage(int damage)
    {
        if (IsDead) return;
        Debug.Log(gameObject.name + " 잡혔다!");
        ApplyDamage(damage, Color.magenta);
    }

    void ApplyKnockback(Transform attacker, float force, float upForce)
    {
        if (rb == null || attacker == null || force <= 0f) return;

        // 공격자 반대 방향으로 밀려남
        float dir = (transform.position.x - attacker.position.x) >= 0f ? 1f : -1f;
        float y = (upForce > 0f) ? upForce : rb.linearVelocity.y;

        rb.linearVelocity = new Vector2(dir * force, y);
    }

    void ApplyDamage(int damage, Color flashColor)
    {
        currentHealth -= damage;
        Debug.Log(gameObject.name + " 피격! 데미지: " + damage + " / 남은 체력: " + currentHealth);
        FlashColor(flashColor);

        if (currentHealth <= 0) Die();
    }

    void FlashColor(Color c)
    {
        if (sr != null)
        {
            sr.color = c;
            flashTimeLeft = hitFlashDuration;
        }
    }

    void Die()
    {
        if (IsDead) return;
        IsDead = true;
        currentHealth = 0;
        Debug.Log(gameObject.name + " 쓰러짐!");

        // 바로 사라지지 않고 KO 연출(정지 -> 슬로모션) 뒤에 사라짐.
        // 그 사이 움직이지 못하게 아주 긴 경직
        if (state != null) state.ApplyStun(9999f);

        if (Died != null) Died(this);
        CombatFeedback.Instance.KO(gameObject);
    }
}
