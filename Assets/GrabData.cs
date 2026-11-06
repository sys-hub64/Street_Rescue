using UnityEngine;

// 잡기 기술 하나의 속성 묶음. AttackData의 잡기 버전.
[System.Serializable]
public class GrabData
{
    public string grabName = "일반 잡기";
    public int damage = 35;
    [Tooltip("내 몸 앞 끝에서 상대 몸까지 이 간격 안이면 잡힘 (몸 크기와 상관없음)")]
    public float reach = 0.3f;

    [Header("프레임 (초)")]
    public float startup = 0.08f;       // 손 뻗는 시간
    public float holdDuration = 0.40f;  // 붙잡고 있는 시간
    public float recovery = 0.25f;      // 성공 후 후딜

    [Header("실패 패널티 (기획서 4.3)")]
    public float whiffRecovery = 0.30f;        // 거리 부족 - 상대 약공 확정
    public float crouchDodgeRecovery = 0.55f;  // 앉기로 회피당함 - 상대 강공 확정

    [Header("붙잡은 상대 위치")]
    [Tooltip("붙잡은 상대를 내 몸 앞 끝에서 이만큼 떨어뜨려 둠 (몸과 몸 사이 간격)")]
    public float holdGap = 0.05f;
    public float holdHeightOffset = 0f;    // 높이 보정 (상대의 원래 높이 기준)

    [Header("던지기")]
    public float throwForce = 8f;   // 옆으로 날리는 힘
    public float throwUp = 4f;      // 위로 띄우는 힘
    public float throwStun = 0.6f;  // 던져진 후 상대 경직

    [Header("연출")]
    public float catchHitStop = 0.06f;   // 붙잡는 순간 정지
    public float finishHitStop = 0.14f;  // 마무리 타격 정지
    public float shake = 0.15f;

    [Header("효과음 (비워두면 소리 없음)")]
    public AudioClip catchSound;    // 붙잡는 순간
    public AudioClip finishSound;   // 내던지는 순간
}
