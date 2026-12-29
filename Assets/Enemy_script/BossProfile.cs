using UnityEngine;

// 난이도: 같은 보스라도 반응속도·실수율·예고 시간·딜캐 확률을 한꺼번에 조절
public enum AIDifficulty { Easy, Normal, Hard }

public enum BossPreset
{
    Custom,       // Inspector에 적힌 Profile 값을 그대로 씀
    Infighter,    // 1보스: 근접 난타형 - 방어/앉기 타이밍을 가르침
    Outboxer,     // 2보스: 긴 사거리형 - 대시 접근을 가르침
    Dirty,        // 3보스 1페이즈: 너클 - 가위바위보 전체 (2페이즈 자동)
    DirtyDagger   // 3보스 2페이즈: 단검
}

// 보스 "성격표". 같은 몸(EnemyBase)에 이 표만 갈아끼우면 다른 보스가 됨.
// 숫자는 전부 Inspector에서 조절 가능 (preset을 Custom으로 두면 Inspector 값 사용).
[System.Serializable]
public class BossProfile
{
    public string bossName = "보스";

    [Header("거리 감각 (전부 몸 끝과 몸 끝 사이 간격)")]
    [Tooltip("간보기할 때 유지하고 싶은 간격 (0 = 딱 붙음)")]
    public float preferredDistance = 0.2f;
    [Tooltip("간격이 이 안 = 근접 구간 (공격·잡기·방어)")]
    public float closeRange = 0.6f;
    [Tooltip("간격이 이 안 = 중거리 구간, 밖 = 먼 거리")]
    public float midRange = 3.0f;

    [Header("이동")]
    public float moveSpeed = 3f;
    public float dashSpeed = 10f;
    public float dashDuration = 0.2f;
    public float backstepSpeed = 6f;
    public float backstepDuration = 0.15f;

    [Header("판단 간격 (초)")]
    public float thinkInterval = 0.35f;
    public float thinkRandomness = 0.15f;

    [Header("사람다움 (난이도 손잡이)")]
    [Tooltip("상대 행동을 알아채기까지 걸리는 시간. 사람은 보통 0.2~0.3초")]
    public float reactionTime = 0.25f;
    [Tooltip("반응해야 할 때 일부러 놓칠 확률")]
    [Range(0f, 1f)] public float mistakeChance = 0.3f;
    [Tooltip("딜캐 확률: 상대가 헛치거나 막혀서 후딜이 남았을 때, 그 시간 안에 닿는 기술로 확정 반격")]
    [Range(0f, 1f)] public float punishChance = 0.6f;
    [Tooltip("상대가 공격 중이면 방어로 전환할 확률")]
    [Range(0f, 1f)] public float reactGuardChance = 0.3f;
    [Tooltip("맞고 경직이 풀리는 순간 바로 막을 확률. 낮으면 약공 연타에 계속 맞음")]
    [Range(0f, 1f)] public float guardAfterHitChance = 0.6f;
    [Tooltip("공격 직전 예고 동작(번쩍임) 시간. 길수록 보고 막기 쉬움 (딜캐·콤보엔 예고 없음)")]
    public float telegraphTime = 0.2f;
    [Tooltip("공격이 맞으면 더 강한 공격으로 이어갈 확률 (약→중→강)")]
    [Range(0f, 1f)] public float comboChance = 0.5f;
    [Tooltip("공격을 막게 한 뒤 잡기로 섞을 확률 (가드 압박)")]
    [Range(0f, 1f)] public float pressureGrabChance = 0.25f;
    [Tooltip("강공·잡기 뒤 숨 고르기. 플레이어의 반격 기회")]
    public float restAfterBigMove = 0.5f;

    [Header("근접 구간 가중치 (클수록 자주)")]
    public float wLight = 3f;
    public float wMedium = 2f;
    public float wHeavy = 1f;
    public float wGrab = 1f;
    public float wGuard = 2f;
    public float wCrouch = 1f;
    public float wBackstep = 0.5f;

    [Header("중거리 가중치")]
    public float wApproach = 3f;
    public float wDashIn = 1f;
    public float wPoke = 1f;       // 한 발 들어가며 긴 공격
    public float wWait = 1f;
    public float wRetreat = 0f;

    [Header("먼 거리 가중치")]
    public float wFarApproach = 3f;
    public float wFarDash = 1f;
    public float wFarWait = 0.3f;

    [Header("버릇 읽기")]
    [Tooltip("0 = 안 읽음, 1 = 강하게 읽음. 방어 많이 하면 잡기↑, 잡기 많이 하면 앉기↑ 등")]
    [Range(0f, 1f)] public float adaptStrength = 0.5f;
    [Tooltip("이 시간보다 오래된 버릇은 점점 잊음 (초)")]
    public float memoryTime = 6f;

    [Header("공격 보정 (기획서 3.2)")]
    public int damageBonus = 0;
    [Tooltip("사거리 % 증가")]
    public float rangeBonusPercent = 0f;
    [Tooltip("공격 속도 % (+면 빨라짐, -면 느려짐)")]
    public float attackSpeedPercent = 0f;

    [Header("유지 시간 (초)")]
    public float guardHoldTime = 0.6f;
    public float crouchHoldTime = 0.5f;
    public float waitTime = 0.4f;

    public BossProfile Clone()
    {
        return (BossProfile)MemberwiseClone();
    }

    // 난이도 0.0~9.9 (대난투 클래식 방식). 예전 쉬움/보통/어려움 = 2.0 / 5.0 / 8.0
    //  0.0 = 게임을 처음 해 보는 사람도 웃으며 이김 / 9.9 = 프로 약간 미만
    //  기준점(0, 2, 5, 8, 9.9)마다 값을 정하고, 그 사이는 고르게 섞음 (중간에 갑자기 어려워지지 않게)
    //  사람 한계: 반응속도는 0.2초 밑으로 안 내려감, 공격 예고는 짧아져도 없애지 않음 (0.05초 하한)
    public const float MaxLevel = 9.9f;
    static readonly float[] Anchors = { 0f, 2f, 5f, 8f, MaxLevel };

    static float AtLevel(float d, float v0, float v2, float v5, float v8, float v99)
    {
        float[] v = { v0, v2, v5, v8, v99 };
        d = Mathf.Clamp(d, 0f, MaxLevel);
        for (int i = 0; i < 4; i++)
            if (d <= Anchors[i + 1])
                return Mathf.Lerp(v[i], v[i + 1], (d - Anchors[i]) / (Anchors[i + 1] - Anchors[i]));
        return v99;
    }

    public BossProfile WithLevel(float d)
    {
        BossProfile b = this;
        BossProfile p = Clone();

        p.reactionTime = b.reactionTime * AtLevel(d, 1.6f, 1.35f, 1f, 0.7f, 0.6f);
        p.reactionTime = Mathf.Max(p.reactionTime, Mathf.Min(0.2f, b.reactionTime));   // 0.2초 하한 (원래 더 빠른 단검 더티는 그 값까지)

        p.mistakeChance = AtLevel(d, Mathf.Min(0.95f, b.mistakeChance + 0.45f), Mathf.Min(0.9f, b.mistakeChance + 0.25f),
                                     b.mistakeChance, b.mistakeChance * 0.3f, b.mistakeChance * 0.1f);
        p.telegraphTime = Mathf.Max(0.05f, b.telegraphTime * AtLevel(d, 2.2f, 1.6f, 1f, 0.45f, 0.35f));
        p.punishChance = AtLevel(d, b.punishChance * 0.15f, b.punishChance * 0.35f, b.punishChance,
                                    Mathf.Min(1f, b.punishChance + 0.3f), 1f);
        p.comboChance = AtLevel(d, b.comboChance * 0.1f, b.comboChance * 0.3f, b.comboChance,
                                   Mathf.Min(1f, b.comboChance + 0.3f), Mathf.Min(1f, b.comboChance + 0.45f));
        p.pressureGrabChance = AtLevel(d, b.pressureGrabChance * 0.2f, b.pressureGrabChance * 0.4f, b.pressureGrabChance,
                                          Mathf.Min(0.7f, b.pressureGrabChance + 0.15f), Mathf.Min(0.8f, b.pressureGrabChance + 0.25f));
        p.guardAfterHitChance = AtLevel(d, b.guardAfterHitChance * 0.4f, b.guardAfterHitChance * 0.6f, b.guardAfterHitChance,
                                           Mathf.Min(0.95f, b.guardAfterHitChance + 0.2f), Mathf.Min(0.97f, b.guardAfterHitChance + 0.25f));
        p.adaptStrength = AtLevel(d, b.adaptStrength * 0.5f, b.adaptStrength, b.adaptStrength,
                                     Mathf.Min(1f, b.adaptStrength + 0.2f), Mathf.Min(1f, b.adaptStrength + 0.4f));
        p.thinkInterval = b.thinkInterval * AtLevel(d, 1.6f, 1.35f, 1f, 0.75f, 0.65f);
        p.restAfterBigMove = b.restAfterBigMove * AtLevel(d, 1.8f, 1.4f, 1f, 0.6f, 0.5f);
        return p;
    }

    // 예전 방식 (쉬움/보통/어려움)도 그대로 쓸 수 있게: 2.0 / 5.0 / 8.0
    public static float LevelOf(AIDifficulty d)
    {
        switch (d)
        {
            case AIDifficulty.Easy: return 2f;
            case AIDifficulty.Hard: return 8f;
            default: return 5f;
        }
    }

    public BossProfile WithDifficulty(AIDifficulty d) { return WithLevel(LevelOf(d)); }

    // 화면에 보여 줄 난이도 이름
    public static string LevelName(float d)
    {
        if (d < 1.5f) return "처음이에요";
        if (d < 3.5f) return "쉬움";
        if (d < 6.5f) return "보통";
        if (d < 9f) return "어려움";
        return "프로 직전";
    }

    // 기획서 3.2의 보정 숫자는 단위가 없어서 "1 = 3%"로 해석함 (사거리, 공격속도)
    const float GddUnit = 3f;

    public static BossProfile FromPreset(BossPreset preset)
    {
        BossProfile p = new BossProfile();
        switch (preset)
        {
            case BossPreset.Infighter:
                // 붙어서 몰아치지만 예고가 크고 실수가 많음 -> 막고 반격하는 법을 배움
                p.bossName = "인파이터";
                p.preferredDistance = 0.05f; p.closeRange = 0.6f; p.midRange = 3.0f;
                p.moveSpeed = 3.2f; p.dashSpeed = 11f;
                p.thinkInterval = 0.25f;
                p.reactionTime = 0.26f; p.mistakeChance = 0.25f; p.punishChance = 0.6f; p.reactGuardChance = 0.25f;
                p.guardAfterHitChance = 0.85f;
                p.telegraphTime = 0.22f; p.restAfterBigMove = 0.45f;
                p.comboChance = 0.55f; p.pressureGrabChance = 0.2f;
                p.wLight = 3f; p.wMedium = 3f; p.wHeavy = 2f; p.wGrab = 0.6f;
                p.wGuard = 1f; p.wCrouch = 0.4f; p.wBackstep = 0.2f;
                p.wApproach = 3f; p.wDashIn = 1.5f; p.wPoke = 0.5f; p.wWait = 0.5f; p.wRetreat = 0f;
                p.wFarApproach = 3f; p.wFarDash = 1f; p.wFarWait = 0.2f;
                p.adaptStrength = 0.3f;
                p.damageBonus = 10;                       // 기획서: 데미지 +10
                break;

            case BossPreset.Outboxer:
                // 거리를 벌리고 긴 공격으로 견제 -> 대시로 파고들어야 이김
                p.bossName = "아웃복서";
                p.preferredDistance = 1.3f; p.closeRange = 0.5f; p.midRange = 3.2f;   // 플레이어 강공(1.2)이 헛치는 간격 -> 헛치면 딜캐
                p.moveSpeed = 3.0f; p.backstepSpeed = 7f; p.backstepDuration = 0.18f;
                p.thinkInterval = 0.3f;
                p.reactionTime = 0.22f; p.mistakeChance = 0.2f; p.punishChance = 0.75f; p.reactGuardChance = 0.4f;
                p.guardAfterHitChance = 0.65f;
                p.telegraphTime = 0.16f; p.restAfterBigMove = 0.35f;
                p.comboChance = 0.35f; p.pressureGrabChance = 0.15f;
                p.wLight = 2f; p.wMedium = 1f; p.wHeavy = 0.5f; p.wGrab = 0.5f;
                p.wGuard = 1.5f; p.wCrouch = 0.5f; p.wBackstep = 3f;
                p.wApproach = 0.3f; p.wDashIn = 0.3f; p.wPoke = 3f; p.wWait = 1.5f; p.wRetreat = 1f;
                p.wFarApproach = 3f; p.wFarDash = 0.5f; p.wFarWait = 0.5f;
                p.adaptStrength = 0.4f;
                p.rangeBonusPercent = 10 * GddUnit;       // 기획서: 사거리 +10
                break;

            case BossPreset.Dirty:
                // 플레이어 버릇을 강하게 읽음 -> 가위바위보 전체를 써야 이김
                p.bossName = "더티 (너클)";
                p.preferredDistance = 0.25f; p.closeRange = 0.6f; p.midRange = 3.0f;
                p.moveSpeed = 3.0f;
                p.thinkInterval = 0.25f;
                p.reactionTime = 0.2f; p.mistakeChance = 0.12f; p.punishChance = 0.8f; p.reactGuardChance = 0.45f;
                p.guardAfterHitChance = 0.75f;
                p.telegraphTime = 0.14f; p.restAfterBigMove = 0.3f;
                p.comboChance = 0.6f; p.pressureGrabChance = 0.35f;
                p.wLight = 2f; p.wMedium = 1.5f; p.wHeavy = 1f; p.wGrab = 2f;
                p.wGuard = 2f; p.wCrouch = 1.5f; p.wBackstep = 0.5f;
                p.wApproach = 2f; p.wDashIn = 1f; p.wPoke = 1f; p.wWait = 1f; p.wRetreat = 0.3f;
                p.wFarApproach = 3f; p.wFarDash = 1f; p.wFarWait = 0.3f;
                p.adaptStrength = 0.8f;
                p.damageBonus = 5;                        // 기획서: 너클 데미지 +5
                p.rangeBonusPercent = 3 * GddUnit;        //         사거리 +3
                p.attackSpeedPercent = -5 * GddUnit;      //         공격속도 -5
                break;

            case BossPreset.DirtyDagger:
                p = FromPreset(BossPreset.Dirty);
                p.bossName = "더티 (단검)";
                p.reactionTime = 0.17f; p.mistakeChance = 0.08f; p.punishChance = 0.9f;
                p.guardAfterHitChance = 0.8f;
                p.telegraphTime = 0.12f;
                p.comboChance = 0.7f; p.pressureGrabChance = 0.4f;
                p.wLight = 2.5f; p.wGrab = 2.5f;
                p.adaptStrength = 1f;
                p.damageBonus = 10;                       // 기획서: 단검 데미지 +10
                p.rangeBonusPercent = 10 * GddUnit;       //         사거리 +10
                p.attackSpeedPercent = -7 * GddUnit;      //         공격속도 -7
                break;
        }
        return p;
    }
}
