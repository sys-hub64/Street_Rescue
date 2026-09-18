using System.Collections.Generic;
using UnityEngine;

public class HitBox : MonoBehaviour
{
    [Header("주인 태그 (자기 자신은 안 때리게)")]
    public string ownerTag = "Player";

    private AttackData currentData;
    private Transform ownerTransform;
    private BoxCollider2D box;
    private List<Collider2D> alreadyHit = new List<Collider2D>();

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

        if (box == null) box = GetComponent<BoxCollider2D>();

        if (box != null && data != null)
        {
            // 부모(캐릭터)의 Scale이 1이 아니면 콜라이더 수치가 그만큼 줄거나 커짐.
            // 그래서 월드 Scale로 나눠서 보정해줌
            // -> AttackData의 숫자를 "실제 게임 월드 거리"로 쓸 수 있게 됨
            Vector3 worldScale = transform.lossyScale;
            float sx = Mathf.Abs(worldScale.x) < 0.0001f ? 1f : Mathf.Abs(worldScale.x);
            float sy = Mathf.Abs(worldScale.y) < 0.0001f ? 1f : Mathf.Abs(worldScale.y);

            float sign = facingRight ? 1f : -1f;

            box.offset = new Vector2(
                (data.hitBoxOffset.x * sign) / sx,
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

    void OnTriggerEnter2D(Collider2D other)
    {
        if (currentData == null) return;
        if (other.CompareTag(ownerTag)) return;
        if (alreadyHit.Contains(other)) return;

        Health targetHealth = other.GetComponent<Health>();
        if (targetHealth != null)
        {
            alreadyHit.Add(other);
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