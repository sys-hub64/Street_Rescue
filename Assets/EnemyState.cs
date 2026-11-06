using UnityEngine;

// AI(EnemyBase)가 상태값을 직접 켜고 끔. 여기서는 시각 표현만 담당.
public class EnemyState : CombatantState
{
    // 공격 직전 예고 동작 (AI가 켜고 끔). 노랑 번쩍임 = 공격이 온다, 보라 번쩍임 = 잡기가 온다
    public enum Windup { None, Attack, Grab }
    [HideInInspector] public Windup windup = Windup.None;

    [Header("연출 색상")]
    public Color guardColor = new Color(0.4f, 0.7f, 1f);
    public Color crouchColor = new Color(0.9f, 0.8f, 0.3f);
    public Color stunColor = new Color(1f, 0.55f, 0.55f);
    public Color grabbedColor = new Color(0.8f, 0.3f, 0.9f);
    public Color attackWindupColor = new Color(1f, 0.95f, 0.25f);
    public Color grabWindupColor = new Color(0.7f, 0.3f, 1f);
    [Tooltip("예고 동작 번쩍임 간격 (초)")]
    public float windupBlinkInterval = 0.08f;

    [Header("앉기 (1보다 작아야 납작해짐)")]
    public float crouchScaleY = 0.55f;

    private SpriteRenderer sr;
    private Color normalColor;
    private Health hp;
    private EnemyBase ai;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) normalColor = sr.color;

        InitCrouchVisual();
        hp = GetComponent<Health>();
        ai = GetComponent<EnemyBase>();
    }

    void LateUpdate()
    {
        UpdateCrouchVisual(crouchScaleY);

        if (sr == null) return;

        if (ai != null) sr.flipX = !ai.FacingRight;

        if (hp == null || !hp.IsFlashing)
        {
            if (isGrabbed) sr.color = grabbedColor;
            else if (IsStunned && !InBlockStun) sr.color = stunColor;
            else if (windup != Windup.None)
            {
                // 번쩍번쩍 - 그냥 색만 바뀌는 것보다 눈에 훨씬 잘 띔
                bool on = Mathf.Repeat(Time.time, windupBlinkInterval * 2f) < windupBlinkInterval;
                Color wc = (windup == Windup.Grab) ? grabWindupColor : attackWindupColor;
                sr.color = on ? wc : normalColor;
            }
            else if (isCrouching) sr.color = crouchColor;
            else if (isGuarding) sr.color = guardColor;
            else sr.color = normalColor;
        }
    }
}
