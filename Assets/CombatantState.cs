using UnityEngine;

// 방어/앉기/경직/잡힘 상태를 가진 모든 대상의 공통 기반.
public class CombatantState : MonoBehaviour
{
    [Header("현재 상태 (확인용)")]
    public bool isGuarding = false;
    public bool isCrouching = false;

    [Header("피격 경직 (남은 시간)")]
    public float stunTimeLeft = 0f;

    [Header("잡힌 상태")]
    public bool isGrabbed = false;
    public Transform grabbedBy;

    public bool IsStunned { get { return stunTimeLeft > 0f; } }

    // 가드 경직: 막은 공격의 짧은 경직. 이 동안은 행동은 못 하지만 방어는 유지됨
    // (이게 없으면 첫 공격을 막자마자 방어가 풀려서 연타 두 번째부터 다 맞음)
    public bool InBlockStun { get { return inBlockStun && stunTimeLeft > 0f; } }
    private bool inBlockStun = false;

    // 잡기 무적: 던져진 직후 잠깐은 다시 잡히지 않음 (잡기 -> 잡기 무한 반복 방지)
    public bool IsGrabImmune { get { return grabImmuneLeft > 0f; } }
    private float grabImmuneLeft = 0f;
    public void SetGrabImmune(float duration)
    {
        if (duration > grabImmuneLeft) grabImmuneLeft = duration;
    }

    // 모든 스크립트가 "지금 행동 가능?"을 이걸로 물어봄
    public bool CanAct { get { return stunTimeLeft <= 0f && !isGrabbed; } }

    protected virtual void Awake()
    {
        // 한 오브젝트에 CombatantState와 EnemyState(또는 PlayerState)를 같이 붙이면
        // 다른 스크립트들이 GetComponent로 엉뚱한 쪽을 집어서 색 표현 등이 안 됨
        if (GetComponents<CombatantState>().Length > 1)
            Debug.LogWarning(name + ": CombatantState 계열이 2개 이상 붙어 있음! " +
                             "EnemyState/PlayerState 하나만 남기고 일반 CombatantState는 지워주세요.");
    }

    // 자식 클래스가 Update를 쓸 때는 반드시 base.Update() 호출해야 함
    protected virtual void Update()
    {
        if (grabImmuneLeft > 0f) grabImmuneLeft -= Time.deltaTime;

        if (stunTimeLeft > 0f)
        {
            stunTimeLeft -= Time.deltaTime;
            if (stunTimeLeft <= 0f)
            {
                stunTimeLeft = 0f;
                inBlockStun = false;
            }
        }
    }

    public void ApplyStun(float duration)
    {
        if (duration <= 0f) return;
        if (duration > stunTimeLeft) stunTimeLeft = duration;

        inBlockStun = false;   // 진짜로 맞음 -> 방어 풀림
        isGuarding = false;
        isCrouching = false;
    }

    // 막았을 때 (Health가 호출). 방어 자세 그대로 짧게 굳음
    public void ApplyBlockStun(float duration)
    {
        if (duration <= 0f) return;
        if (stunTimeLeft > 0f && !inBlockStun)
        {
            // 이미 진짜 피격 경직 중이면 그쪽이 우선
            if (duration > stunTimeLeft) stunTimeLeft = duration;
            return;
        }
        if (duration > stunTimeLeft) stunTimeLeft = duration;
        inBlockStun = true;
        isGuarding = true;
        isCrouching = false;
    }

    // GrabHandler가 호출
    public void BeginGrabbed(Transform grabber)
    {
        isGrabbed = true;
        inBlockStun = false;   // 잡기는 방어를 뚫음
        grabbedBy = grabber;
        isGuarding = false;
        isCrouching = false;
    }

    public void EndGrabbed()
    {
        isGrabbed = false;
        grabbedBy = null;
    }

    // ===== 앉기 연출 (PlayerState / EnemyState 공용) =====
    // 세로로 납작하게 만들되, 줄어든 만큼 위치를 내려서 발이 땅에 붙어 있게 함.
    // (그냥 스케일만 바꾸면 피벗이 가운데라서 앉을 때 발이 뜨고, 일어설 때 땅에 박혀 튀어오름)
    private Vector3 crouchNormalScale;
    private float footOffsetY;            // 피벗에서 발바닥까지 높이 (평상시 기준, 보통 음수)
    private bool crouchVisualReady = false;
    private bool crouchVisualOn = false;

    // Start에서 한 번 호출 (앉기 전 평상시 크기를 기억)
    protected void InitCrouchVisual()
    {
        crouchNormalScale = transform.localScale;
        Collider2D col = GetComponent<Collider2D>();
        footOffsetY = (col != null) ? col.bounds.min.y - transform.position.y : 0f;
        crouchVisualReady = true;
    }

    protected void UpdateCrouchVisual(float crouchScaleY)
    {
        if (!crouchVisualReady) InitCrouchVisual();

        bool want = isCrouching;
        float y = want ? crouchNormalScale.y * crouchScaleY : crouchNormalScale.y;
        transform.localScale = new Vector3(crouchNormalScale.x, y, crouchNormalScale.z);

        // 앉기/일어서기가 바뀌는 순간에만 위치 보정
        if (want != crouchVisualOn)
        {
            float shift = footOffsetY * (1f - crouchScaleY);   // 발이 떠오르는 높이 (음수)
            transform.position += new Vector3(0f, want ? shift : -shift, 0f);
            crouchVisualOn = want;
        }
    }
}
