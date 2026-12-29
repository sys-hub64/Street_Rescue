using UnityEngine;
using UnityEngine.SceneManagement;

// 한 판의 흐름: READY -> FIGHT! -> (누가 쓰러지면) K.O. -> 결과 -> R로 재시작.
// 임시 HUD(체력바, 조작 안내)도 여기서 그림. 정식 UI(3번 담당)가 나오면 HUD 부분만 끄면 됨.
//
// 씬에 직접 붙이지 않아도 됨: Player 태그 오브젝트와 EnemyBase가 있는 씬이면 자동 생성.
// (OnGUI를 써서 Canvas 같은 씬 작업 없이 화면에 바로 그려짐)
public class MatchManager : MonoBehaviour
{
    public static MatchManager Instance { get; private set; }

    // 다른 스크립트들이 "지금 싸워도 되나?"를 물어봄. MatchManager가 없으면 항상 true
    public static bool CanFight
    {
        get { return Instance == null || Instance.phase == Phase.Fight; }
    }

    [Header("참가자 (비워두면 자동으로 찾음)")]
    public Health player;
    public Health enemy;
    public string playerLabel = "주인공";

    [Header("시작 연출 (실제 시간, 초)")]
    public float readyTime = 1.0f;
    public float fightTextTime = 0.7f;

    [Header("결과")]
    [Tooltip("K.O. 후 결과 화면이 뜨기까지")]
    public float resultDelay = 1.6f;
    public KeyCode restartKey = KeyCode.R;
    [Tooltip("보스를 이긴 뒤 이 시간이 지나면 저절로 다음 보스로 (한 판 진행 중일 때)")]
    public float autoNextDelay = 3f;

    [Header("임시 HUD")]
    public bool showHud = true;
    public bool showControls = true;
    public KeyCode toggleControlsKey = KeyCode.H;
    [Tooltip("한글이 네모(□)로 나오면 여기에 한글 폰트(.ttf)를 넣어주세요")]
    public Font font;

    [Header("효과음 (비워두면 소리 없음)")]
    public AudioClip fightSound;
    public AudioClip koSound;

    private enum Phase { Ready, Fight, KO, Result }
    private Phase phase = Phase.Ready;
    private float phaseTimer = 0f;
    private bool playerWon = false;

    private string announceText = "";
    private float announceTimeLeft = 0f;

    private EnemyBase enemyAI;
    private Texture2D pixel;

    // 점수 (타이틀에서 시작한 한 판일 때만, 튜토리얼 샌드백은 제외)
    private int lastGain = 0;          // 이번 보스로 받은 점수
    private int challenge = 0;         // 졌을 때 도전 점수
    private bool phase1Scored = false; // 3보스 1페이즈 점수를 이 판에서 줬나
    private string popupText = "";
    private float popupTimeLeft = 0f;

    bool Scoring
    {
        get { return StageFlow.Running && enemyAI != null && enemyAI.GetComponent<SandbagTutorial>() == null; }
    }
    int PlayerHP { get { return player != null ? player.currentHealth : 0; } }
    int PlayerMaxHP { get { return player != null ? player.maxHealth : 0; } }

    // ---------------- 자동 생성 ----------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void HookSceneLoaded()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        MatchManager existing = FindFirstObjectByType<MatchManager>();
        if (existing != null && existing.gameObject.scene == scene) return;   // 새 장면에 이미 있음 (지워지는 중인 옛 장면 것은 무시)
        if (FindFirstObjectByType<EnemyBase>() == null) return;      // 전투 씬이 아님 (메뉴 등)
        if (GameObject.FindGameObjectWithTag("Player") == null) return;

        GameObject go = new GameObject("MatchManager (auto)");
        go.AddComponent<MatchManager>();
        if (FindFirstObjectByType<StageBounds>() == null) go.AddComponent<StageBounds>();
    }

    // 다른 스크립트가 화면 중앙에 짧은 문구를 띄울 때 (예: 보스 페이즈 전환)
    public static void Announce(string text, float seconds)
    {
        if (Instance == null) return;
        Instance.announceText = text;
        Instance.announceTimeLeft = seconds;
    }

    // ---------------- 흐름 ----------------
    void Awake()
    {
        // 종소리: 칸이 비어 있으면 Resources/Match 폴더에서 꺼내 씀 (이 오브젝트는 자동 생성이라 Inspector에 넣을 수 없음)
        if (fightSound == null) fightSound = Resources.Load<AudioClip>("Match/bell_start");
        if (koSound == null) koSound = Resources.Load<AudioClip>("Match/bell_ko");

        Instance = this;
        // 자동 생성되면 Inspector의 Font 칸을 채울 수 없으니, 한글 폰트를 자동으로 불러옴
        if (font == null) font = Resources.Load<Font>("Fonts/GameFont");
        if (font == null)
            Debug.LogWarning("한글 폰트가 없어서 글자가 깨질 수 있음: Assets/Resources/Fonts/GameFont.ttf 를 넣어 주세요");
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnEnable()
    {
        Health.Died += OnSomeoneDied;
    }

    void OnDisable()
    {
        Health.Died -= OnSomeoneDied;
    }

    void Start()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.GetComponent<Health>();
        }
        if (enemy == null)
        {
            EnemyBase e = FindFirstObjectByType<EnemyBase>();
            if (e != null) enemy = e.GetComponent<Health>();
        }
        if (enemy != null) enemyAI = enemy.GetComponent<EnemyBase>();

        pixel = Texture2D.whiteTexture;
        phase = Phase.Ready;
        phaseTimer = 0f;
    }

    void Update()
    {
        // 히트스톱/슬로모션과 상관없이 흘러야 하므로 실제 시간 사용
        float dt = Time.unscaledDeltaTime;
        phaseTimer += dt;
        if (announceTimeLeft > 0f) announceTimeLeft -= dt;
        if (popupTimeLeft > 0f) popupTimeLeft -= dt;

        // 3보스가 단검을 꺼낸 순간 = 3구간(1페이즈) 클리어
        if (Scoring && phase == Phase.Fight && !phase1Scored && enemyAI.IsPhase2)
        {
            phase1Scored = true;
            int gain = ScoreTracker.Clear(2, enemyAI.CurrentLevel, PlayerHP, PlayerMaxHP);
            if (gain > 0) { popupText = "+" + gain.ToString("N0"); popupTimeLeft = 2f; }
            ScoreTracker.BeginSegment(PlayerHP);   // 여기부터 2페이즈 구간
        }

        // 한 판 진행 중(타이틀에서 시작)일 때: 이기면 다음 보스 / 마지막이면 타이틀로
        bool runWin = StageFlow.Running && phase == Phase.Result && playerWon;
        if (runWin)
        {
            bool go = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
            if (StageFlow.IsFinalStage) { if (go) { ScoreTracker.FinishRun(0); StageFlow.GoToTitle(); } }
            else if (go || phaseTimer >= autoNextDelay) StageFlow.NextStage();
        }
        else if (Input.GetKeyDown(restartKey))
        {
            // 진짜 한 판 중에는 "졌을 때만" 다시 하기 (싸우다 질 것 같을 때 눌러 체력을 채우는 반칙 방지)
            bool lost = phase == Phase.Result && !playerWon;
            if (!StageFlow.Running || lost) Restart();
        }

        if (StageFlow.Running && Input.GetKeyDown(KeyCode.Escape))
        {
            // 지고 나서 그만두면 도전 점수까지 넣어서 끝
            bool lostHere = phase == Phase.Result && !playerWon && Scoring;
            ScoreTracker.FinishRun(lostHere ? challenge : 0);
            StageFlow.GoToTitle();
        }

        // 숫자키로 적 난이도 바꾸고 바로 새 판 (부스: 1, 친구: 3)
        // 타이틀에서 시작한 진짜 한 판 중에는 막음 (난이도는 타이틀에서만 고름)
        if (!StageFlow.Running)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetLevel(2f);   // 쉬움
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetLevel(5f);   // 보통
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetLevel(8f);   // 어려움
        }
        if (Input.GetKeyDown(toggleControlsKey)) showControls = !showControls;

        if (phase == Phase.Ready && phaseTimer >= readyTime)
        {
            phase = Phase.Fight;
            phaseTimer = 0f;
            CombatFeedback.Instance.PlaySound(fightSound);
            if (Scoring) ScoreTracker.BeginSegment(PlayerHP);   // 구간 시작: 시간·체력·명중을 여기서부터 잼
        }
        else if (phase == Phase.KO && phaseTimer >= resultDelay)
        {
            phase = Phase.Result;
            phaseTimer = 0f;
        }
    }

    void OnSomeoneDied(Health who)
    {
        if (phase != Phase.Fight) return;
        phase = Phase.KO;
        phaseTimer = 0f;
        playerWon = (who != player);
        CombatFeedback.Instance.PlaySound(koSound);

        if (Scoring)
        {
            float level = enemyAI.CurrentLevel;
            if (playerWon)
            {
                lastGain = 0;
                if (StageFlow.Stage >= 2)
                {
                    // 3보스: 1페이즈를 아직 안 받았으면(한 방에 둘 다 넘김) 같이 받음
                    int g2 = ScoreTracker.Clear(2, level, PlayerHP, PlayerMaxHP);
                    if (g2 > 0) ScoreTracker.BeginSegment(PlayerHP);
                    lastGain += g2;
                    lastGain += ScoreTracker.Clear(3, level, PlayerHP, PlayerMaxHP);
                }
                else lastGain += ScoreTracker.Clear(StageFlow.Stage, level, PlayerHP, PlayerMaxHP);
            }
            else
            {
                int segment = ScoreTracker.SegmentOf(StageFlow.Stage, enemyAI.IsPhase2);
                challenge = ScoreTracker.Challenge(segment, CutRatio(), level);
            }
        }
    }

    // 결과 화면의 보너스 한 줄 (마지막으로 깬 구간)
    string BonusLine()
    {
        ScoreTracker.Breakdown b = ScoreTracker.Last;
        if (b.continued) return "이어하기를 해서 이번 보너스는 0";
        string acc = (b.tried > 0) ? " (" + b.landed + "/" + b.tried + ")" : "";
        return "시간 +" + b.time.ToString("N0") + "   체력 +" + b.hp.ToString("N0") + "   명중 +" + b.accuracy.ToString("N0") + acc;
    }

    // 지금 구간에서 보스 체력을 얼마나 깎았나 (0~1)
    // 3보스는 1페이즈 = 100%->50%, 2페이즈 = 50%->0% 를 각각 한 구간으로 봄
    float CutRatio()
    {
        if (enemy == null || enemy.maxHealth <= 0) return 0f;
        float hp = Mathf.Clamp01((float)enemy.currentHealth / enemy.maxHealth);
        if (StageFlow.Stage < 2 || !enemyAI.usePhase2) return 1f - hp;
        float split = enemyAI.phase2HealthRatio;
        if (!enemyAI.IsPhase2) return (1f - hp) / Mathf.Max(0.01f, 1f - split);
        return (split - hp) / Mathf.Max(0.01f, split);
    }

    void SetLevel(float level)
    {
        EnemyBase.LevelOverride = level;
        Restart();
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

    public void Restart()
    {
        Time.timeScale = 1f;
        if (StageFlow.Running)
        {
            // 지고 나서 R = 이어하기 (같은 보스부터, 체력은 다시 꽉 참). 싸우는 중 R = 그냥 이 보스 다시
            if (phase == Phase.Result && !playerWon)
            {
                // 이어하기: 난이도 0.5 내려서 다시 (최소 0.0)
                float now = (enemyAI != null) ? enemyAI.CurrentLevel : 5f;
                EnemyBase.LevelOverride = Mathf.Max(0f, now - 0.5f);
                StageFlow.Continue();
            }
            else StageFlow.Load(SceneManager.GetActiveScene().name);
            return;
        }
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // ---------------- 임시 HUD ----------------
    void OnGUI()
    {
        if (!showHud) return;

        float u = Screen.height / 100f;   // 화면 높이의 1% = 1u (해상도와 상관없이 같은 비율)
        float margin = 2f * u;

        // 체력바
        float barW = Screen.width * 0.38f;
        float barH = 3.2f * u;
        string enemyLabel = (enemyAI != null) ? enemyAI.BossName : "적";
        DrawHealthBar(new Rect(margin, margin, barW, barH), player, playerLabel, false, u);
        DrawHealthBar(new Rect(Screen.width - margin - barW, margin, barW, barH), enemy, enemyLabel, true, u);

        // 난이도 (위쪽 가운데)
        if (enemyAI != null)
        {
            GUIStyle diff = MakeStyle(Mathf.RoundToInt(2.4f * u), TextAnchor.UpperCenter, new Color(1f, 1f, 1f, 0.85f));
            float lv = enemyAI.CurrentLevel;
            string top = "난이도 " + lv.ToString("0.0") + " " + BossProfile.LevelName(lv);
            if (Scoring) top += "\n" + (StageFlow.Stage + 1)   // 두 줄로 (한 줄이면 양옆이 체력바에 가려짐)
                               + " / " + StageFlow.StageCount + " 보스   SCORE " + ScoreTracker.Total.ToString("N0");
            DrawShadowLabel("difficulty", new Rect(0, margin - 0.5f * u, Screen.width, 8f * u), top, diff, u);

            // 3보스 1페이즈 점수가 들어왔을 때 잠깐
            if (popupTimeLeft > 0f)
            {
                GUIStyle pop = MakeStyle(Mathf.RoundToInt(3.2f * u), TextAnchor.UpperCenter, new Color(1f, 0.9f, 0.3f));
                DrawShadowLabel("score-pop", new Rect(0, margin + 8f * u, Screen.width, 5f * u), popupText, pop, u);
            }
        }

        // 가운데 큰 글씨
        string big = "";
        if (phase == Phase.Ready) big = "READY";
        else if (phase == Phase.Fight && phaseTimer < fightTextTime) big = "FIGHT!";
        else if (phase == Phase.KO) big = "K.O.";
        else if (phase == Phase.Result)
        {
            if (!playerWon) big = "YOU LOSE";
            else if (!StageFlow.Running) big = "YOU WIN";
            else big = StageFlow.IsFinalStage ? "CLEAR!" : (StageFlow.Stage + 1) + "보스 격파!";
        }
        else if (announceTimeLeft > 0f) big = announceText;

        if (big != "")
        {
            GUIStyle bigStyle = MakeStyle(Mathf.RoundToInt(12f * u), TextAnchor.MiddleCenter, Color.white);
            DrawShadowLabel("big", new Rect(0, Screen.height * 0.30f, Screen.width, 16f * u), big, bigStyle, u);
        }

        // 엔딩: 3보스까지 다 이겼을 때만 (부스 모드는 2보스에서 끝나므로 딸을 못 구함)
        if (phase == Phase.Result && playerWon && StageFlow.Running && StageFlow.IsFinalStage && !StageFlow.BoothMode)
        {
            GUIStyle end = MakeStyle(Mathf.RoundToInt(5f * u), TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.4f));
            DrawShadowLabel("ending", new Rect(0, 14f * u, Screen.width, 15f * u), "축하합니다!\n당신은 딸을 구출했습니다!", end, u);
        }

        if (phase == Phase.Result)
        {
            GUIStyle sub = MakeStyle(Mathf.RoundToInt(4f * u), TextAnchor.MiddleCenter, Color.white);
            string subText = restartKey + " 키: 다시 하기";
            if (StageFlow.Running)
            {
                if (!playerWon)
                    subText = "도전 점수 +" + challenge.ToString("N0") + "  (여기서 끝내면 총점 " + (ScoreTracker.Total + challenge).ToString("N0") + ")\n"
                            + restartKey + ": " + (StageFlow.Stage + 1) + "보스부터 이어하기 (난이도 -0.5)     Esc: 끝내기";
                else if (StageFlow.IsFinalStage)
                    subText = "최종 점수 " + ScoreTracker.Total.ToString("N0") + "   (+" + lastGain.ToString("N0") + ")\n"
                            + BonusLine() + "\n"
                            + "클리어 시간 " + StageFlow.FormatTime(StageFlow.RunTime) + "     이어하기 " + StageFlow.Continues + "번     Enter: 타이틀로";
                else
                    subText = "+" + lastGain.ToString("N0") + "   총점 " + ScoreTracker.Total.ToString("N0") + "\n"
                            + BonusLine() + "\n"
                            + "Enter: 다음 보스 (" + Mathf.Max(0, Mathf.CeilToInt(autoNextDelay - phaseTimer)) + ")";
            }
            DrawShadowLabel("restart", new Rect(0, Screen.height * 0.30f + 16f * u, Screen.width, 16f * u), subText, sub, u);
        }

        // 조작 안내
        if (showControls)
        {
            GUIStyle small = MakeStyle(Mathf.RoundToInt(2.6f * u), TextAnchor.LowerLeft, Color.white);
            string text =
                "A/D 이동   W 점프   앞키 두 번 대시   뒤키 유지 방어   S 앉기\n" +
                "U 약공   I 중공   O 강공   U+I 잡기   U→I→O 특수 잡기\n" +
                (StageFlow.Running ? "Esc 그만두기   "
                                   : restartKey + " 재시작   1/2/3 난이도(쉬움 2.0/보통 5.0/어려움 8.0)   ") + toggleControlsKey + " 안내 숨기기";
            DrawShadowLabel("controls", new Rect(margin, Screen.height - margin - 12f * u, Screen.width, 12f * u), text, small, u);
        }
    }

    void DrawHealthBar(Rect r, Health h, string label, bool rightSide, float u)
    {
        float ratio = 0f;
        string number = "-";
        if (h != null && h.maxHealth > 0)
        {
            ratio = Mathf.Clamp01((float)h.currentHealth / h.maxHealth);
            number = h.currentHealth + " / " + h.maxHealth;
        }

        Color old = GUI.color;

        GUI.color = new Color(0f, 0f, 0f, 0.6f);                 // 배경
        GUI.DrawTexture(new Rect(r.x - 0.3f * u, r.y - 0.3f * u, r.width + 0.6f * u, r.height + 0.6f * u), pixel);
        GUI.color = new Color(0.35f, 0.08f, 0.08f, 1f);           // 빈 칸
        GUI.DrawTexture(r, pixel);

        GUI.color = (ratio > 0.3f) ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.3f, 0.2f);
        float w = r.width * ratio;
        Rect fill = rightSide ? new Rect(r.xMax - w, r.y, w, r.height)   // 적은 오른쪽에서 줄어듦
                              : new Rect(r.x, r.y, w, r.height);
        GUI.DrawTexture(fill, pixel);
        GUI.color = old;

        GUIStyle s = MakeStyle(Mathf.RoundToInt(2.6f * u),
                               rightSide ? TextAnchor.UpperRight : TextAnchor.UpperLeft, Color.white);
        DrawShadowLabel(rightSide ? "hp-enemy" : "hp-player", new Rect(r.x, r.yMax + 0.5f * u, r.width, 4f * u), label + "   " + number, s, u);
    }

    GUIStyle MakeStyle(int size, TextAnchor anchor, Color color)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label);
        s.fontSize = Mathf.Max(8, size);
        s.alignment = anchor;
        s.fontStyle = (font != null) ? FontStyle.Normal : FontStyle.Bold;   // 폰트가 이미 굵어서 두 번 굵게 하지 않음
        s.normal.textColor = color;
        if (font != null) s.font = font;
        return s;
    }

    // 글자는 정식 UI 글자(HudText)로 그림. OnGUI의 GUI.Label은 한글에 상자가 생기고 받침이 잘려서 안 씀
    // id: 글자 칸 이름 (칸마다 달라야 함)
    void DrawShadowLabel(string id, Rect r, string text, GUIStyle style, float u)
    {
        HudText.Draw(id, r, text, style.fontSize, style.alignment, style.normal.textColor, font, true);
    }
}