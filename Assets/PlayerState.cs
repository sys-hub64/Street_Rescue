using UnityEngine;

// 사람(키보드)이 조작하는 방어/앉기 상태 + 시각 표현.
// 상태값(isGuarding, isCrouching, 경직)은 CombatantState에 있음.
public class PlayerState : CombatantState
{
    [Header("연출 색상")]
    public Color guardColor = new Color(0.4f, 0.7f, 1f);
    public Color crouchColor = new Color(0.9f, 0.8f, 0.3f);
    public Color stunColor = new Color(1f, 0.55f, 0.55f);
    public Color grabbedColor = new Color(0.8f, 0.3f, 0.9f);

    [Header("앉기 (1보다 작아야 납작해짐)")]
    public float crouchScaleY = 0.55f;

    private SpriteRenderer sr;
    private Color normalColor;
    private Vector3 normalScale;

    private PlayerCombat combat;
    private Health hp;
    private PlayerController controller;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) normalColor = sr.color;

        normalScale = transform.localScale;

        combat = GetComponent<PlayerCombat>();
        hp = GetComponent<Health>();
        controller = GetComponent<PlayerController>();
    }

    protected override void Update()
    {
        base.Update();   // 경직 타이머 감소 (이거 빼먹으면 경직이 안 풀림)

        bool canChangeState = CanAct && (combat == null || !combat.IsAttacking);

        if (canChangeState)
        {
            isGuarding = Input.GetKey(KeyCode.A);
            isCrouching = Input.GetKey(KeyCode.S);
            if (isCrouching) isGuarding = false;   // 동시 입력 시 앉기 우선
        }
        else
        {
            isGuarding = false;
            isCrouching = false;
        }

        UpdateVisual();
    }

    void UpdateVisual()
    {
        // 앉기: 세로만 납작하게 (좌우 반전은 스케일이 아니라 flipX로 처리해서 충돌 없음)
        float targetY = isCrouching ? normalScale.y * crouchScaleY : normalScale.y;
        transform.localScale = new Vector3(normalScale.x, targetY, normalScale.z);

        if (sr == null) return;

        // 바라보는 방향
        if (controller != null) sr.flipX = !controller.FacingRight;

        // 색상 (피격 플래시 중에는 건드리지 않음)
        if (hp == null || !hp.IsFlashing)
        {
            if (isGrabbed) sr.color = grabbedColor;
            else if (IsStunned) sr.color = stunColor;
            else if (isCrouching) sr.color = crouchColor;
            else if (isGuarding) sr.color = guardColor;
            else sr.color = normalColor;
        }
    }
}
