using System.Collections.Generic;
using UnityEngine;

public class HitBox : MonoBehaviour
{
    [Header("주인 태그 (예비용)")]
    [Tooltip("보통은 Activate 때 넘겨받은 주인(owner)으로 자기 편을 자동 구분함. 주인 정보가 없을 때만 이 태그를 씀.")]
    public string ownerTag = "Player";

    private AttackData currentData;
    private Transform ownerTransform;
    private BoxCollider2D box;
    private List<Collider2D> alreadyHit = new List<Collider2D>();

    // 이번 공격이 누군가에게 닿았는가 (가드당한 것 포함). 콤보 이어가기 판정용.
    // 공격이 끝나도 유지되고, 다음 공격 시작(ClearHitConfirm / Activate) 때 지워짐
    public bool HitConfirmed { get; private set; }

    // 마지막으로 닿은 순간 상대가 막고 있었는가. U→I→O에서 콤보/특수 잡기를 고를 때 씀
    // (맞았으면 강공 콤보, 막혔으면 특수 잡기로 가드 뚫기)
    public bool LastHitGuarded { get; private set; }

    // AttackData의 사거리 숫자는 "몸 폭 1칸(반폭 0.5)" 캐릭터 기준으로 만들어져 있음.
    // 몸이 더 넓으면 그만큼 히트박스를 앞으로 밀어서, 몸 끝에서 같은 거리까지 닿게 함
    // (이게 없으면 덩치 큰 적의 약공 판정이 자기 몸 안에 갇혀서 아무도 못 때림)
    public const float DesignHalfWidth = 0.5f;

    public static float BodyHalfWidth(Transform owner)
    {
        if (owner == null) return DesignHalfWidth;
        foreach (Collider2D c in owner.GetComponents<Collider2D>())
            if (!c.isTrigger) return c.bounds.extents.x;
        return DesignHalfWidth;
    }
    public void ClearHitConfirm() { HitConfirmed = false; LastHitGuarded = false; }

    void Awake()
    {
        box = GetComponent<BoxCollider2D>();
    }

    // 공격 시작 - 이 공격 데이터에 맞춰 히트박스 크기/사거리까지 설정
    public void Activate(AttackData data, Transform owner, bool facingRight)
    {
        currentData = data;
        ownerTransform = owner;
        alreadyHit.Clear();
        HitConfirmed = false;
        LastHitGuarded = false;

        if (box == null) box = GetComponent<BoxCollider2D>();

        // 히트박스 오브젝트는 항상 캐릭터 한가운데에서 시작해야 함.
        // (프리팹에서 앞으로 0.7 밀려 있어서, 오른쪽을 볼 때 모든 공격이 약 1칸 더 멀리 닿았음.
        //  보스는 숫자에 적힌 사거리만 믿기 때문에 "안 닿는 거리"라고 생각한 곳에서 계속 맞았음)
        transform.localPosition = Vector3.zero;

        if (box != null && data != null)
        {
            // 부모(캐릭터)의 Scale이 1이 아니면 콜라이더 수치가 그만큼 줄거나 커짐.
            // 그래서 월드 Scale로 나눠서 보정해줌
            // -> AttackData의 숫자를 "실제 게임 월드 거리"로 쓸 수 있게 됨
            Vector3 worldScale = transform.lossyScale;
            float sx = Mathf.Abs(worldScale.x) < 0.0001f ? 1f : Mathf.Abs(worldScale.x);
            float sy = Mathf.Abs(worldScale.y) < 0.0001f ? 1f : Mathf.Abs(worldScale.y);

            float sign = facingRight ? 1f : -1f;
            float bodyShift = BodyHalfWidth(owner) - DesignHalfWidth;

            box.offset = new Vector2(
                ((data.hitBoxOffset.x + bodyShift) * sign) / sx,
                data.hitBoxOffset.y / sy
            );
            box.size = new Vector2(
                data.hitBoxSize.x / sx,
                data.hitBoxSize.y / sy
            );
        }

        gameObject.SetActive(true);
    }

    public void Deactivate()
    {
        alreadyHit.Clear();
        gameObject.SetActive(false);
    }

    // 자기 편(주인 본인 또는 주인의 자식 오브젝트)인가
    bool IsOwnSide(Collider2D other)
    {
        if (ownerTransform != null)
            return other.transform == ownerTransform || other.transform.IsChildOf(ownerTransform);

        return !string.IsNullOrEmpty(ownerTag) && other.CompareTag(ownerTag);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (currentData == null) return;
        if (IsOwnSide(other)) return;
        if (alreadyHit.Contains(other)) return;

        Health targetHealth = other.GetComponent<Health>();
        if (targetHealth != null)
        {
            alreadyHit.Add(other);
            HitConfirmed = true;
            // 맞고 나면 상태가 바뀔 수 있으니, 닿은 순간의 방어 여부를 먼저 기록
            CombatantState st = other.GetComponent<CombatantState>();
            LastHitGuarded = st != null && st.isGuarding;
            if (ownerTransform != null && ownerTransform.CompareTag("Player")) ScoreTracker.PlayerTried(!LastHitGuarded);
            targetHealth.TakeHit(currentData, ownerTransform != null ? ownerTransform : transform);
        }
    }

    void OnDrawGizmos()
    {
        BoxCollider2D b = GetComponent<BoxCollider2D>();
        if (b != null)
        {
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.4f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(b.offset, b.size);
        }
    }
}