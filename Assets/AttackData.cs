using UnityEngine;

// 공격 하나의 모든 속성을 한 곳에 모아둔 데이터 묶음.
// 새 공격을 추가하거나 밸런스를 고칠 때 이 데이터만 건드리면 됨.
[System.Serializable]
public class AttackData
{
    public string attackName = "공격";

    [Header("데미지")]
    public int damage = 12;
    public bool isHeavy = false;           // 앉은 상대에게 추가 데미지 판정 (기획서 4.3)

    [Header("프레임 (초)")]
    public float startup = 0.05f;          // 선딜 - 입력 후 판정 나오기까지
    public float active = 0.08f;           // 판정 지속
    public float recovery = 0.12f;         // 후딜 - 다음 행동까지

    [Header("히트박스 (캐릭터 앞쪽 기준)")]
    public Vector2 hitBoxOffset = new Vector2(0.7f, 0f);  // x가 클수록 사거리 김
    public Vector2 hitBoxSize = new Vector2(0.8f, 0.5f);

    [Header("타격 반응")]
    public float knockbackForce = 3f;      // 상대가 뒤로 밀리는 힘
    public float knockbackUp = 0f;         // 살짝 띄우기 (강공용)
    public float hitStopDuration = 0.04f;  // 맞는 순간 화면 정지 시간
    public float stunDuration = 0.18f;     // 상대 피격 경직 시간
    public float shakeStrength = 0f;       // 카메라 흔들림 세기

    [Header("효과음 (비워두면 소리 없음)")]
    public AudioClip swingSound;           // 휘두를 때 (공격을 시작하는 순간)
    public AudioClip hitSound;             // 맞았을 때 (가드당하면 상대의 가드 소리가 남)

    // 보스 보정(데미지/사거리/속도)을 원본에 영향 없이 적용하려고 사본을 만듦
    public AttackData Clone()
    {
        return (AttackData)MemberwiseClone();
    }
}
