using UnityEngine;

// 한 판의 점수. StageFlow처럼 static이라 장면이 바뀌어도 남음 (= 점수 가방).
//
// [구간] 1보스(0) / 2보스(1) / 3보스 1페이즈(2, 단검 꺼낼 때까지) / 3보스 2페이즈(3)
// [구간 점수] (기본 10,000 + 보너스) x 구간 가중치(1 / 1.5 / 2 / 2.5) x 난이도 배율(1 + 0.15 x 난이도)
//   -> 난이도는 그 구간을 깬 순간의 값 (이어하기로 내려갔으면 내려간 값)
// [보너스] 구간마다 따로 잼
//   시간 (최대 1,000): (90초 - 걸린 시간) x 20
//   체력 (최대 1,500): 이 구간에서 지킨 체력 % x 15
//   명중 (최대   500): 맞힌 수 ÷ 시도한 수 x 500 (공격 + 잡기, 막힌 건 실패)
//   -> 이 구간에서 이어하기를 했으면 보너스 0
//   (기술 보너스는 다음 조각)
// [도전 점수] 졌을 때: 그 구간에서 깎은 보스 체력 % x 50 x 가중치 x 배율
//   -> 그 자리에서 그만둘 때만 총점에 들어감. 이어하면 버림
//
// [누가 알려 주나] ScoreTracker는 계산만 함. 일어난 일은 다른 스크립트가 알려 줌
//   HitBox      : 주인공 공격이 닿음 (막혔나 아닌가)
//   PlayerCombat: 주인공 공격이 헛침
//   GrabHandler : 주인공 잡기 성공 / 실패
//   MatchManager: 구간 시작 / 구간 클리어
//   StageFlow   : 이어하기
// [판이 끝나면] FinishRun -> Pending(랭킹 기록) -> 타이틀의 RankingScreen이 이름을 받아 RankingBoard에 저장
public static class ScoreTracker
{
    public const int BasePoints = 10000;
    public const float ChallengePerPercent = 50f;
    public const float LevelBonusPerPoint = 0.15f;
    static readonly float[] Weights = { 1f, 1.5f, 2f, 2.5f };

    public const float ParTime = 90f;          // 임시값. 난이도 5.0에서 팀원 평균 클리어 시간으로 바꿀 것
    public const float TimePointsPerSecond = 20f;
    public const int TimeMax = 1000;
    public const float HpPointsPerPercent = 15f;
    public const int AccuracyMax = 500;

    // 구간 하나를 깼을 때의 내역 (결과 화면에 보여 줌)
    public struct Breakdown
    {
        public int time, hp, accuracy, bonus, gain;
        public int tried, landed;
        public bool continued;   // 이 구간에서 이어하기를 했나 (보너스 0)
    }

    public static int Total { get; private set; }        // 지금까지 깬 구간의 합
    public static int LastRunScore { get; private set; } // 끝난 판의 최종 점수 (타이틀에 보여줄 때 씀)
    public static Breakdown Last { get; private set; }   // 마지막으로 깬 구간의 내역
    static bool[] cleared = new bool[4];                 // 이미 점수를 받은 구간 (이어하기로 두 번 받지 않게)

    // 이번 구간 기록
    static float segmentStartTime;
    static int segmentStartHP;
    static int tried, landed;
    static bool continuedThisSegment;

    // 랭킹판에 넘길 끝난 판 (타이틀이 받아 가면 비움)
    public static RankEntry Pending { get; private set; }
    public static float StartLevel { get; private set; }   // 이 판을 시작한 난이도

    public static void Reset()
    {
        Total = 0;
        StartLevel = EnemyBase.LevelOverride.HasValue ? EnemyBase.LevelOverride.Value : 5f;
        Pending = null;
        cleared = new bool[4];
        Last = new Breakdown();
        tried = landed = 0;
        continuedThisSegment = false;
    }

    // ---------------- 알림 받기 ----------------

    // 구간 시작 (FIGHT! 순간, 3보스가 단검을 꺼낸 순간)
    public static void BeginSegment(int playerHP)
    {
        segmentStartTime = Time.time;
        segmentStartHP = playerHP;
        tried = landed = 0;
    }

    // 주인공이 공격·잡기를 한 번 함. landed = 제대로 맞혔나
    public static void PlayerTried(bool hit)
    {
        tried++;
        if (hit) landed++;
    }

    // 지고 이어하기를 누름 -> 이 구간은 깨도 보너스 0
    public static void MarkContinued()
    {
        continuedThisSegment = true;
    }

    // ---------------- 계산 ----------------

    // 보스 순서 번호 + 2페이즈인가 -> 구간 번호
    public static int SegmentOf(int stage, bool phase2)
    {
        if (stage < 2) return stage;
        return phase2 ? 3 : 2;
    }

    public static float Weight(int segment) { return Weights[Mathf.Clamp(segment, 0, Weights.Length - 1)]; }
    public static float LevelMultiplier(float level) { return 1f + LevelBonusPerPoint * level; }

    // 구간을 깼을 때. 받은 점수를 돌려줌 (이미 받은 구간이면 0)
    public static int Clear(int segment, float level, int playerHP, int playerMaxHP)
    {
        if (segment < 0 || segment >= cleared.Length || cleared[segment]) return 0;
        cleared[segment] = true;

        Breakdown b = new Breakdown();
        b.tried = tried;
        b.landed = landed;
        b.continued = continuedThisSegment;

        if (!continuedThisSegment)
        {
            float seconds = Time.time - segmentStartTime;
            b.time = Mathf.Clamp(Mathf.RoundToInt((ParTime - seconds) * TimePointsPerSecond), 0, TimeMax);

            float lost = Mathf.Max(0, segmentStartHP - playerHP);
            float keptPercent = (playerMaxHP > 0) ? Mathf.Clamp01(1f - lost / playerMaxHP) * 100f : 0f;
            b.hp = Mathf.RoundToInt(keptPercent * HpPointsPerPercent);

            b.accuracy = (tried > 0) ? Mathf.RoundToInt((float)landed / tried * AccuracyMax) : 0;
        }
        continuedThisSegment = false;

        b.bonus = b.time + b.hp + b.accuracy;
        b.gain = Mathf.RoundToInt((BasePoints + b.bonus) * Weight(segment) * LevelMultiplier(level));
        Total += b.gain;
        Last = b;
        return b.gain;
    }

    // 졌을 때의 도전 점수. cutRatio = 이 구간에서 깎은 비율 (0~1)
    public static int Challenge(int segment, float cutRatio, float level)
    {
        float percent = Mathf.Clamp01(cutRatio) * 100f;
        return Mathf.RoundToInt(percent * ChallengePerPercent * Weight(segment) * LevelMultiplier(level));
    }

    // 판이 끝날 때 (클리어 = extra 0 / 지고 그만둠 = extra에 도전 점수)
    public static void FinishRun(int extra)
    {
        LastRunScore = Total + extra;

        // 점수가 있으면 랭킹판에 넘길 기록을 만들어 둠 (튜토리얼에서 그만둔 0점은 안 올림)
        if (LastRunScore > 0)
        {
            int finalSegment = StageFlow.BoothMode ? 1 : 3;
            Pending = new RankEntry
            {
                id = System.DateTime.Now.Ticks.ToString(),
                score = LastRunScore,
                startLevel = StartLevel,
                reached = StageFlow.Stage + 1,
                clear = cleared[finalSegment],
                time = StageFlow.RunTime,
                continues = StageFlow.Continues,
                booth = StageFlow.BoothMode
            };
        }
        else Pending = null;
    }

    // 타이틀이 랭킹 기록을 받아 감 (한 번만)
    public static RankEntry TakePending()
    {
        RankEntry e = Pending;
        Pending = null;
        return e;
    }
}