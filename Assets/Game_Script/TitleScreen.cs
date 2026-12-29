using UnityEngine;

// 타이틀 화면. Title 씬의 빈 오브젝트 하나에 붙이면 끝.
//  Enter : 시작 (튜토리얼 -> 1보스 -> 2보스 -> 3보스)
//  S     : 튜토리얼 건너뛰고 바로 1보스 (해 본 사람용)
//  B     : 부스 모드 켜기/끄기 (2보스까지만, 줄이 길 때)
//  R     : 랭킹판 보기 (판이 끝나고 돌아오면 이름 입력 -> 랭킹판이 자동으로 뜸)
//  ←/→   : 난이도 0.1씩 (0.0 ~ 9.9, 누르고 있으면 빠르게). 켜질 때마다 startLevel(기본 2.0)로 돌아감
//  1/2/3 : 난이도 바로 고르기 (쉬움 2.0 / 보통 5.0 / 어려움 8.0)
// 글자는 HudText(정식 UI 글자)로 그림. 폰트는 Resources/Fonts/GameFont를 자동으로 씀
public class TitleScreen : MonoBehaviour
{
    public string gameTitle = "STREET RESCUE";
    public string subtitle = "딸을 구하러 골목으로";
    [Tooltip("비워두면 Resources/Fonts/GameFont를 자동으로 씀")]
    public Font font;
    public Color backgroundColor = new Color(0.08f, 0.08f, 0.1f);
    [Tooltip("타이틀이 켜질 때마다 이 난이도로 돌아감 (부스에서 다음 손님용)")]
    public float startLevel = 2f;

    void Start()
    {
        Time.timeScale = 1f;
        EnemyBase.LevelOverride = startLevel;
        if (font == null) font = Resources.Load<Font>("Fonts/GameFont");

        // 랭킹 화면 (판이 끝나고 돌아왔으면 이름부터 받음)
        ranking = GetComponent<RankingScreen>();
        if (ranking == null) ranking = gameObject.AddComponent<RankingScreen>();
        ranking.font = font;
        RankEntry finished = ScoreTracker.TakePending();
        if (finished != null) ranking.BeginEntry(finished);

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backgroundColor;
        }
    }

    const string Story = "이 남자는 한때 길거리에서\n잘나가던 파이터였지만,\n지금은 딸을 둔 아버지입니다.\n\n"
                       + "그러던 어느 날,\n수수께끼의 괴한들이\n딸을 납치해 갑니다.\n\n"
                       + "딸을 구할 방법은\n그 시절의 투쟁심에\n다시 불을 붙이는 것뿐.";

    private RankingScreen ranking;

    void Update()
    {
        if (ranking != null && ranking.Busy) return;   // 랭킹 화면이 떠 있는 동안 타이틀은 쉼
        if (Input.GetKeyDown(KeyCode.R)) { ranking.ShowBoard(-1); return; }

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
        float step = ArrowStep();   // ←/→ 0.1씩 (누르고 있으면 계속 바뀜)
        if (step < 0f) leftFlashTime = Time.unscaledTime;
        if (step > 0f) rightFlashTime = Time.unscaledTime;
        lv += step;
        if (Input.GetKeyDown(KeyCode.Alpha1)) lv = 2f;
        if (Input.GetKeyDown(KeyCode.Alpha2)) lv = 5f;
        if (Input.GetKeyDown(KeyCode.Alpha3)) lv = 8f;
        lv = Mathf.Round(Mathf.Clamp(lv, 0f, BossProfile.MaxLevel) * 10f) / 10f;
        if (lv != Level) { EnemyBase.LevelOverride = lv; popTime = Time.unscaledTime; }
    }

    private float popTime = -10f, leftFlashTime = -10f, rightFlashTime = -10f;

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

    // 지금 고른 난이도 (Start에서 startLevel로 정하니 보통은 값이 있음)
    static float Level { get { return EnemyBase.LevelOverride.HasValue ? EnemyBase.LevelOverride.Value : 5f; } }

    void OnGUI()
    {
        if (ranking != null && ranking.Busy) return;
        float u = Screen.height / 100f;
        float lv = Level;
        RefreshBossInfo(lv);
        Color tier = TierColor(lv);

        // 제목
        Label("title", new Rect(0, Screen.height * 0.08f, Screen.width, 14f * u), gameTitle, 10f, Color.white, u);
        Label("subtitle", new Rect(0, Screen.height * 0.08f + 12f * u, Screen.width, 5f * u),
              subtitle, 3.0f, Gray(0.75f), u);

        // ---------- 난이도 판 ----------
        float cy = Screen.height * 0.40f;   // 큰 숫자의 가운데 높이
        Label("diff-head", new Rect(0, cy - 13f * u, Screen.width, 4f * u), "난이도", 2.4f, Gray(0.7f), u);

        // 큰 숫자: 바뀐 직후 0.12초 동안 살짝 커짐 (버튼이 먹혔다는 손맛)
        float pop = Mathf.Clamp01(1f - (Time.unscaledTime - popTime) / 0.12f);
        Label("diff-num", new Rect(0, cy - 9f * u, Screen.width, 18f * u), lv.ToString("0.0"), 14f * (1f + 0.18f * pop), tier, u);
        Label("diff-name", new Rect(0, cy + 7f * u, Screen.width, 6f * u), BossProfile.LevelName(lv), 3.6f, tier, u);

        // 좌우 화살표: 누른 쪽이 잠깐 밝아짐
        float arrowX = 16f * u;
        Label("diff-left", new Rect(Screen.width * 0.5f - arrowX - 6f * u, cy - 5f * u, 12f * u, 10f * u), "◀",
              5f, ArrowColor(leftFlashTime), u);
        Label("diff-right", new Rect(Screen.width * 0.5f + arrowX - 6f * u, cy - 5f * u, 12f * u, 10f * u), "▶",
              5f, ArrowColor(rightFlashTime), u);

        // 게이지 (0.0 ~ 9.9)
        float barW = Screen.width * 0.5f, barH = 1.4f * u;
        Rect bar = new Rect((Screen.width - barW) * 0.5f, cy + 15f * u, barW, barH);
        GUI.color = new Color(1f, 1f, 1f, 0.15f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = tier;
        GUI.DrawTexture(new Rect(bar.x, bar.y, barW * (lv / BossProfile.MaxLevel), barH), Texture2D.whiteTexture);
        float[] marks = { 0f, 2f, 5f, 8f, BossProfile.MaxLevel };
        for (int i = 0; i < marks.Length; i++)
        {
            float x = bar.x + barW * (marks[i] / BossProfile.MaxLevel);
            if (i > 0 && i < marks.Length - 1)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.4f);
                GUI.DrawTexture(new Rect(x - 0.15f * u, bar.y - 0.5f * u, 0.3f * u, barH + 1f * u), Texture2D.whiteTexture);
            }
            Label("diff-mark" + i, new Rect(x - 5f * u, bar.y + barH + 0.4f * u, 10f * u, 3f * u),
                  marks[i].ToString("0.0"), 1.9f, Gray(0.6f), u);
        }
        GUI.color = Color.white;

        // 점수 배율 + 보스가 어떻게 바뀌는지
        Label("diff-mult", new Rect(0, cy + 21f * u, Screen.width, 5f * u),
              "점수 ×" + ScoreTracker.LevelMultiplier(lv).ToString("0.00"), 3.0f, new Color(0.98f, 0.78f, 0.46f), u);
        Label("diff-desc", new Rect(0, cy + 26f * u, Screen.width, 4f * u), TierLine(lv), 2.4f, Gray(0.85f), u);
        Label("diff-boss", new Rect(0, cy + 30f * u, Screen.width, 4f * u), bossInfo, 2.2f, Gray(0.68f), u);

        // 이야기: 왼쪽 빈 곳에 작게 (왼쪽 정렬)
        HudText.Draw("title-story", new Rect(Screen.width * 0.045f, cy - 9f * u, Screen.width * 0.2f, 18f * u), Story,
                     Mathf.RoundToInt(2.1f * u), TextAnchor.MiddleLeft, Gray(0.62f), font, true);

        // ---------- 시작 안내 ----------
        // 깜빡이는 시작 안내 (꺼진 동안은 안 그림 -> HudText가 자동으로 숨김)
        bool blink = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
        if (blink)
            Label("start", new Rect(0, Screen.height * 0.80f, Screen.width, 6f * u),
                  "Enter 키를 눌러 시작", 4.2f, new Color(1f, 0.95f, 0.6f), u);

        string info = "←/→ 난이도 0.1씩   1/2/3 쉬움·보통·어려움   S 튜토리얼 건너뛰기   R 랭킹   B 부스 모드 " +
                      (StageFlow.BoothMode ? "켜짐 (2보스까지)" : "꺼짐");
        Label("info", new Rect(0, Screen.height - 7f * u, Screen.width, 4f * u), info, 2.2f, Gray(0.62f), u);
    }

    // ---------- 난이도 판 도우미 ----------

    // 구간별 색: 처음이에요(청록) -> 쉬움(초록) -> 보통(주황) -> 어려움(살구) -> 프로 직전(빨강)
    static Color TierColor(float d)
    {
        if (d < 1.5f) return new Color(0.36f, 0.79f, 0.65f);
        if (d < 3.5f) return new Color(0.59f, 0.77f, 0.35f);
        if (d < 6.5f) return new Color(0.94f, 0.62f, 0.15f);
        if (d < 9f) return new Color(0.94f, 0.60f, 0.48f);
        return new Color(0.89f, 0.29f, 0.29f);
    }

    static string TierLine(float d)
    {
        if (d < 1.5f) return "보스가 자주 헛손질하고, 공격 전에 오래 번쩍여요";
        if (d < 3.5f) return "예고를 보고 막으면 이길 수 있어요";
        if (d < 6.5f) return "보스가 빈틈을 노리기 시작해요";
        if (d < 9f) return "헛친 공격은 거의 다 반격당해요";
        return "사람 반응 속도의 끝. 버릇까지 읽어요";
    }

    Color ArrowColor(float flashTime)
    {
        float f = Mathf.Clamp01(1f - (Time.unscaledTime - flashTime) / 0.12f);
        return Gray(Mathf.Lerp(0.4f, 1f, f));
    }

    // 불투명 회색 (0 = 배경색, 1 = 흰색). 반투명 흰색 대신 씀: 반투명 글자는 그림자가 비쳐 탁해 보임
    Color Gray(float t)
    {
        return Color.Lerp(backgroundColor, Color.white, t);
    }

    // 1보스의 실제 숫자 (BossProfile 계산식 그대로). 난이도가 바뀔 때만 다시 계산
    private float bossInfoLevel = -1f;
    private string bossInfo = "";
    void RefreshBossInfo(float lv)
    {
        if (Mathf.Approximately(lv, bossInfoLevel)) return;
        bossInfoLevel = lv;
        BossProfile p = BossProfile.FromPreset(BossPreset.Infighter).WithLevel(lv);
        bossInfo = "1보스 반응 " + p.reactionTime.ToString("0.00") + "초 · 실수 " + Mathf.RoundToInt(p.mistakeChance * 100f)
                 + "% · 예고 " + p.telegraphTime.ToString("0.00") + "초";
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