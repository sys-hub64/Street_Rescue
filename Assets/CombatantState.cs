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

    // 모든 스크립트가 "지금 행동 가능?"을 이걸로 물어봄
    public bool CanAct { get { return stunTimeLeft <= 0f && !isGrabbed; } }

    // 자식 클래스가 Update를 쓸 때는 반드시 base.Update() 호출해야 함
    protected virtual void Update()
    {
        if (stunTimeLeft > 0f)
        {
            stunTimeLeft -= Time.deltaTime;
            if (stunTimeLeft < 0f) stunTimeLeft = 0f;
        }
    }

    public void ApplyStun(float duration)
    {
        if (duration <= 0f) return;
        if (duration > stunTimeLeft) stunTimeLeft = duration;

        isGuarding = false;
        isCrouching = false;
    }

    // GrabHandler가 호출
    public void BeginGrabbed(Transform grabber)
    {
        isGrabbed = true;
        grabbedBy = grabber;
        isGuarding = false;
        isCrouching = false;
    }

    public void EndGrabbed()
    {
        isGrabbed = false;
        grabbedBy = null;
    }
}
