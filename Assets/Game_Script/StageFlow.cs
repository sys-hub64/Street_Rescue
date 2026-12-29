using UnityEngine;
using UnityEngine.SceneManagement;

// 한 판(타이틀 -> 1보스 -> 2보스 -> 3보스 -> 끝)의 진행 상황.
// static이라 씬을 다시 불러와도 값이 남음 = 씬과 씬 사이를 건너가는 "가방".
//
// [흐름]
//  타이틀: StartRun() -> 전투 씬
//  전투 씬: EnemyBase가 CurrentBoss로 보스를 정함 / 이기면 NextStage() -> 같은 씬 다시 불러오기
//  지면: Continue() -> 같은 보스부터 다시 (이어하기 횟수 +1)
//  마지막 보스를 이기면: 끝 화면 -> GoToTitle()
//
// 타이틀을 거치지 않고 전투 씬에서 바로 ▶를 누르면 Running = false
// -> 예전처럼 EnemyBase Inspector의 Preset으로 싸움 (테스트용)
public static class StageFlow
{
    // 씬 이름 (Build Profiles의 Scene List에 들어 있어야 함)
    public const string TitleScene = "Title";
    public const string TutorialScene = "Tutorial";
    public const string BattleScene = "Main scene";

    // 보스 순서 (기획서: 인파이터 -> 아웃복서 -> 더티)
    public static readonly BossPreset[] Bosses = { BossPreset.Infighter, BossPreset.Outboxer, BossPreset.Dirty };

    public static bool Running { get; private set; }     // 타이틀에서 시작한 진짜 한 판인가
    public static int Stage { get; private set; }        // 0 = 1보스
    public static bool BoothMode = false;                 // 켜면 2보스까지만 (줄이 길 때)
    public static int Continues { get; private set; }    // 이어하기 횟수
    private static float runStartTime;

    public static int LastStage { get { return BoothMode ? 1 : Bosses.Length - 1; } }
    public static int StageCount { get { return LastStage + 1; } }
    public static bool IsFinalStage { get { return Stage >= LastStage; } }
    public static BossPreset CurrentBoss { get { return Bosses[Mathf.Clamp(Stage, 0, Bosses.Length - 1)]; } }
    public static float RunTime { get { return Time.realtimeSinceStartup - runStartTime; } }

    public static void StartRun()
    {
        ScoreTracker.Reset();   // 앞사람 점수를 지우고, 시작 난이도를 적어 둠
        Running = true;
        Running = true;
        Stage = 0;
        Continues = 0;
        runStartTime = Time.realtimeSinceStartup;
    }

    public static void NextStage()
    {
        Stage = Mathf.Min(Stage + 1, LastStage);
        Load(BattleScene);
    }

    public static void Continue()
    {
        Continues++;
        ScoreTracker.MarkContinued();
        Load(BattleScene);
    }

    public static void GoToTitle()
    {
        Running = false;
        Load(TitleScene);
    }

    // 씬이 Build Profiles 목록에 없으면 지금 씬을 다시 불러옴 (에러로 멈추지 않게)
    public static void Load(string sceneName)
    {
        Time.timeScale = 1f;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
        else
        {
            Debug.LogWarning("[StageFlow] '" + sceneName + "' 씬이 Build Profiles의 Scene List에 없음. 지금 씬을 다시 불러옴");
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    public static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
