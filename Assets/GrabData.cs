using UnityEngine;

// 잡기 기술 하나의 속성 묶음. AttackData의 잡기 버전.
[System.Serializable]
public class GrabData
{
    public string grabName = "일반 잡기";
    public int damage = 35;
    public float range = 1.0f;          // 잡기 성립 사거리

    [Header("프레임 (초)")]
    public float startup = 0.08f;       // 손 뻗는 시간
    public float holdDuration = 0.40f;  // 붙잡고 있는 시간
    public float recovery = 0.25f;      // 성공 후 후딜

    [Header("실패 패널티 (기획서 4.3)")]
    public float whiffRecovery = 0.30f;        // 거리 부족 - 상대 약공 확정
    public float crouchDodgeRecovery = 0.55f;  // 앉기로 회피당함 - 상대 강공 확정

    [Header("붙잡은 상대 위치")]
    public float holdOffset = 0.7f;        // 내 앞 몇 칸에 붙여둘지
    public float holdHeightOffset = 0f;    // 높이 보정 (상대가 땅에 박히면 조절)

    [Header("던지기")]
    public float throwForce = 8f;   // 옆으로 날리는 힘
    public float throwUp = 4f;      // 위로 띄우는 힘
    public float throwStun = 0.6f;  // 던져진 후 상대 경직

    [Header("연출")]
    public float catchHitStop = 0.06f;   // 붙잡는 순간 정지
    public float finishHitStop = 0.14f;  // 마무리 타격 정지
    public float shake = 0.15f;
}
