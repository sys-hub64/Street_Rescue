using UnityEngine;

// AI(EnemyBase)가 상태값을 직접 켜고 끔. 여기서는 시각 표현만 담당.
public class EnemyState : CombatantState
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
    private Health hp;
    private EnemyBase ai;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) normalColor = sr.color;

        normalScale = transform.localScale;
        hp = GetComponent<Health>();
        ai = GetComponent<EnemyBase>();
    }

    void LateUpdate()
    {
        float targetY = isCrouching ? normalScale.y * crouchScaleY : normalScale.y;
        transform.localScale = new Vector3(normalScale.x, targetY, normalScale.z);

        if (sr == null) return;

        if (ai != null) sr.flipX = !ai.FacingRight;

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
