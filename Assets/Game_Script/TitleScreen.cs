using UnityEngine;

// 타이틀 화면. Title 씬의 빈 오브젝트 하나에 붙이면 끝.
//  Enter : 시작 (튜토리얼 -> 1보스 -> 2보스 -> 3보스)
//  S     : 튜토리얼 건너뛰고 바로 1보스 (해 본 사람용)
//  B     : 부스 모드 켜기/끄기 (2보스까지만, 줄이 길 때)
//  ←/→   : 난이도 0.1씩 (0.0 ~ 9.9, 누르고 있으면 빠르게)
//  1/2/3 : 난이도 바로 고르기 (쉬움 2.0 / 보통 5.0 / 어려움 8.0)
// 글자는 HudText(정식 UI 글자)로 그림. 폰트는 Resources/Fonts/GameFont를 자동으로 씀
public class TitleScreen : MonoBehaviour
{
    public string gameTitle = "STREET RESCUE";
    public string subtitle = "딸을 구하러 골목으로";
    [Tooltip("비워두면 Resources/Fonts/GameFont를 자동으로 씀")]
    public Font font;
    public Color backgroundColor = new Color(0.08f, 0.08f, 0.1f);

    void Start()
    {
        Time.timeScale = 1f;
        if (font == null) font = Resources.Load<Font>("Fonts/GameFont");

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
        {
            StageFlow.StartRun();   // 튜토리얼이 끝나면 SandbagTutorial의 Next Scene(Main scene)으로 1보스 시작
            StageFlow.Load(StageFlow.TutorialScene);
        }
        if (Input.GetKeyDown(KeyCode.S))
        {
            StageFlow.StartRun();
            StageFlow.Load(StageFlow.BattleScene);
        }
        if (Input.GetKeyDown(KeyCode.B)) StageFlow.BoothMode = !StageFlow.BoothMode;

        float lv = Level;
        lv += ArrowStep();   // ←/→ 0.1씩 (누르고 있으면 계속 바뀜)
        if (Input.GetKeyDown(KeyCode.Alpha1)) lv = 2f;
        if (Input.GetKeyDown(KeyCode.Alpha2)) lv = 5f;
        if (Input.GetKeyDown(KeyCode.Alpha3)) lv = 8f;
        lv = Mathf.Round(Mathf.Clamp(lv, 0f, BossProfile.MaxLevel) * 10f) / 10f;
        if (lv != Level) EnemyBase.LevelOverride = lv;
    }

    // ←/→ 한 번 누르면 0.1, 누르고 있으면 0.35초 뒤부터 빠르게 0.1씩 계속 (0.0 -> 9.9를 몇 초 안에)
    private float holdTime = 0f, repeatTimer = 0f;
    float ArrowStep()
    {
        int dir = 0;
        if (Input.GetKey(KeyCode.LeftArrow)) dir -= 1;
        if (Input.GetKey(KeyCode.RightArrow)) dir += 1;
        if (dir == 0) { holdTime = 0f; return 0f; }

        bool first = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow);
        if (first) { holdTime = 0f; repeatTimer = 0f; return dir * 0.1f; }

        holdTime += Time.unscaledDeltaTime;
        if (holdTime < 0.35f) return 0f;
        repeatTimer += Time.unscaledDeltaTime;
        if (repeatTimer < 0.05f) return 0f;
        repeatTimer = 0f;
        return dir * 0.1f;
    }

    // 지금 고른 난이도 (아무도 안 정했으면 보통 5.0)
    static float Level { get { return EnemyBase.LevelOverride.HasValue ? EnemyBase.LevelOverride.Value : 5f; } }

    void OnGUI()
    {
        float u = Screen.height / 100f;

        Label("title", new Rect(0, Screen.height * 0.22f, Screen.width, 16f * u), gameTitle, 11f, Color.white, u);
        Label("subtitle", new Rect(0, Screen.height * 0.22f + 15f * u, Screen.width, 6f * u),
              subtitle, 3.2f, new Color(1f, 1f, 1f, 0.7f), u);

        // 깜빡이는 시작 안내 (꺼진 동안은 안 그림 -> HudText가 자동으로 숨김)
        bool blink = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
        if (blink)
            Label("start", new Rect(0, Screen.height * 0.55f, Screen.width, 7f * u),
                  "Enter 키를 눌러 시작", 4.6f, new Color(1f, 0.95f, 0.6f), u);

        Label("skip", new Rect(0, Screen.height * 0.64f, Screen.width, 5f * u),
              "S  튜토리얼 건너뛰고 바로 1보스", 3.0f, Color.white, u);

        string info = "난이도 " + Level.ToString("0.0") + " " + BossProfile.LevelName(Level) + " (←/→, 1/2/3)      부스 모드 " +
                      (StageFlow.BoothMode ? "켜짐: 2보스까지" : "꺼짐") + " (B)";
        Label("info", new Rect(0, Screen.height - 8f * u, Screen.width, 5f * u), info, 2.4f, new Color(1f, 1f, 1f, 0.6f), u);
    }

    void Label(string id, Rect r, string text, float size, Color color, float u)
    {
        HudText.Draw("title-" + id, r, text, Mathf.RoundToInt(size * u), TextAnchor.MiddleCenter, color, font, true);
    }

    static string DifficultyName(AIDifficulty d)
    {
        switch (d)
        {
            case AIDifficulty.Easy: return "쉬움";
            case AIDifficulty.Hard: return "어려움";
            default: return "보통";
        }
    }
}
