using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 샌드백 = 공격하지 않는 적. 튜토리얼과 테스트용.
//
// [쓰는 법]
//  적 오브젝트(EnemyBase가 붙은 것)에 이 컴포넌트를 같이 붙이면 그 적은 샌드백이 됨.
//  EnemyBase는 이 컴포넌트를 보면 공격·이동 생각을 멈추고, 자세는 여기서 정함.
//
// [튜토리얼 모드] (tutorial 체크)
//  단계마다 샌드백 자세가 바뀌고, 맞는 기술을 쓰면 다음 단계로 넘어감
//  1. 아무 공격이나 맞히기          (서기)
//  2. U→I→O 3연타 콤보             (서기, 마지막이 강공이어야 함. 약공 연타로는 안 넘어감)
//  3. 막는 상대에게 일반 잡기 U+I    (방어 = 파랑)
//  4. 막는 상대에게 특수 잡기 U→I→O  (방어)
//  5. 앉은 상대에게 강공 O           (앉기 = 납작, 잡기 안 통함)
//  끝나면 nextScene이 있으면 그 씬으로, 없으면 자유 연습으로 바뀜
//
// [자유 연습 모드] (tutorial 끔, 또는 튜토리얼이 끝난 뒤) - 테스트용
//  F1 서기 / F2 막기 / F3 앉기 / F4 번갈아 (2.5초마다)
//
// [건너뛰기] (화면 아래쪽에 안내가 나옴)
//  Tab = 이번 단계만 넘기기 / Backspace = 튜토리얼 전체 건너뛰고 바로 싸우기
//
// 체력은 절반 아래로 내려가거나 1.5초 동안 안 맞으면 다시 꽉 참 (절대 안 쓰러짐)
// 기술 판별은 "한 번에 깎인 체력"으로 함
//  - 막는 중엔 공격 데미지가 0이므로, 막는 샌드백의 체력이 깎이면 = 잡기
//  - 앉은 상대에게 강공은 1.2배(32 -> 38). 약공 12, 중공 22라서 35 이상이면 = 강공
public class SandbagTutorial : MonoBehaviour
{
    public enum Stance { Stand, Guard, Crouch, Cycle }

    [Header("모드")]
    public bool tutorial = true;
    [Tooltip("튜토리얼이 끝나면 불러올 씬 이름. 비워두면 자유 연습으로 바뀜")]
    public string nextScene = "";

    [Header("자유 연습 자세 (F1~F4로도 바꿀 수 있음)")]
    public Stance practiceStance = Stance.Stand;
    public float cycleInterval = 2.5f;

    [Header("체력")]
    public float refillDelay = 1.5f;

    [Header("기술 판별 기준 (한 번에 깎인 체력)")]
    public int grabMinDamage = 30;          // 일반 잡기 35
    public int specialGrabMinDamage = 45;   // 특수 잡기 45
    public int crouchHeavyMinDamage = 35;   // 앉은 상대 강공 38
    public float comboWindow = 1.2f;        // 이 시간 안에 3번 맞으면 콤보

    // ----- 단계 -----
    private struct Step
    {
        public Stance stance;
        public string text;
        public Step(Stance s, string t) { stance = s; text = t; }
    }
    private readonly Step[] steps =
    {
        new Step(Stance.Stand,  "A/D로 다가가서 U를 눌러 때려 보세요"),
        new Step(Stance.Stand,  "3연타 콤보!\n바짝 붙어서 U, I, O 를 하나씩  톡 - 톡 - 톡"),
        new Step(Stance.Guard,  "막는 상대에게는 잡기!\n바짝 붙어서 U 와 I 를 한 번에 같이!"),
        new Step(Stance.Guard,  "더 강한 특수 잡기!\n바짝 붙어서 U → I → O 를 피아노 치듯 드르륵!"),
        new Step(Stance.Crouch, "앉은 상대에게는 잡기가 안 통해요\nO (강공)로 때리면 더 아파요!"),
    };
    private int stepIndex = 0;
    private bool finished = false;
    private float finishedTime;
    private float nextStepAt = -1f;   // 성공 후 잠깐 쉬었다 다음 단계로
    private float stepStartTime;      // 이번 단계를 시작한 시각 (오래 막히면 건너뛰기 안내를 크게)

    [Header("건너뛰기")]
    [Tooltip("한 단계에서 이 시간(초)이 넘게 막히면 건너뛰기 안내가 커짐")]
    public float stuckTime = 15f;

    // ----- 코치: 왜 안 됐는지 바로 알려 줌 -----
    private PlayerCombat player;
    private GrabHandler playerGrab;
    private string hint = "";
    private float hintUntil = -1f;
    private float uTime = -99f, iTime = -99f, oTime = -99f;
    private float grabStartTime = -99f;       // 마지막으로 잡기가 나간 시각
    private bool wasGrabbing, heldThisGrab;

    // ----- 부품 -----
    private CombatantState state;
    private Health health;
    private int prevHp = -1;
    private float lastHitTime = -99f;
    private readonly List<float> hitTimes = new List<float>();

    public bool InTutorial { get { return tutorial && !finished; } }

    void Awake()
    {
        WearDummy();
    }

    // 개발 초기의 초록 임시 그림(DUMMY)을 입힘.
    // Enemy 프리팹의 원래 Sprite가 아직 DUMMY라서 그걸 그대로 꺼내 씀
    // 막기 그림만 따로 둠: 초록 몸에 파란 신호를 칠하면 진초록이 되어 막는 게 안 보여서
    void WearDummy()
    {
        SpriteRenderer root = GetComponent<SpriteRenderer>();
        CharacterSprites look = GetComponent<CharacterSprites>();
        if (root == null || root.sprite == null || look == null) return;

        look.idle = new Sprite[] { root.sprite };
        look.walk = null;
        look.jump = null;
        look.hit = null;
        look.ko = null;
        look.crouch = null;      // 비워 두면 납작하게 눌러서 보여줌
        look.guard = Resources.Load<Sprite>("Sandbag/guard");   // 없으면 기본 그림
    }

    void Start()
    {
        state = GetComponent<CombatantState>();
        health = GetComponent<Health>();
        stepStartTime = Time.time;
    }

    void Update()
    {
        HandleKeys();
        ApplyStance(CurrentStance());
        TrackDamage();
        Coach();

        // 성공 후 잠깐 기다렸다 다음 단계
        if (nextStepAt > 0f && Time.time >= nextStepAt)
        {
            nextStepAt = -1f;
            AdvanceStep();
        }

        // 튜토리얼 끝 -> 다음 씬
        if (tutorial && finished && nextScene != "" && Time.time - finishedTime > 2f)
            SceneManager.LoadScene(nextScene);
    }

    // =========================================================
    Stance CurrentStance()
    {
        if (InTutorial) return steps[stepIndex].stance;
        if (practiceStance != Stance.Cycle) return practiceStance;

        // 번갈아: 서기 -> 막기 -> 앉기
        int i = Mathf.FloorToInt(Time.time / cycleInterval) % 3;
        return i == 0 ? Stance.Stand : (i == 1 ? Stance.Guard : Stance.Crouch);
    }

    void ApplyStance(Stance s)
    {
        if (state == null) return;

        // 잡혀 있거나 맞고 휘청이는 중엔 앉지 않음 (막기는 가드 경직 중에도 유지)
        bool free = state.CanAct || state.InBlockStun;
        state.isGuarding = (s == Stance.Guard) && free;
        state.isCrouching = (s == Stance.Crouch) && state.CanAct;
    }

    void HandleKeys()
    {
        if (InTutorial)
        {
            if (Input.GetKeyDown(KeyCode.Backspace)) { SkipAll(); return; }
            if (Input.GetKeyDown(KeyCode.Tab)) AdvanceStep();
        }

        // 다음 씬이 정해진 튜토리얼에선 F키를 막음 (손님이 잘못 누르면 자유 연습에 갇혀 게임으로 못 넘어감)
        if (tutorial && nextScene != "") return;

        if (Input.GetKeyDown(KeyCode.F1)) SetPractice(Stance.Stand);
        if (Input.GetKeyDown(KeyCode.F2)) SetPractice(Stance.Guard);
        if (Input.GetKeyDown(KeyCode.F3)) SetPractice(Stance.Crouch);
        if (Input.GetKeyDown(KeyCode.F4)) SetPractice(Stance.Cycle);
    }

    void SetPractice(Stance s)
    {
        practiceStance = s;
        if (InTutorial) { finished = true; finishedTime = Time.time; nextScene = ""; }   // 테스트 키를 누르면 튜토리얼은 끔
    }

    // =========================================================
    // 체력이 깎인 순간 = 맞은 순간. 깎인 양으로 무슨 기술인지 판단
    void TrackDamage()
    {
        if (health == null) return;
        if (prevHp < 0) prevHp = health.currentHealth;

        int lost = prevHp - health.currentHealth;
        if (lost > 0) OnHit(lost);

        // 체력 다시 채우기 (안 쓰러지게)
        bool tooLow = health.currentHealth <= health.maxHealth / 2;
        bool rested = Time.time - lastHitTime > refillDelay && health.currentHealth < health.maxHealth;
        if (tooLow || rested) health.currentHealth = health.maxHealth;

        prevHp = health.currentHealth;
    }

    void OnHit(int damage)
    {
        lastHitTime = Time.time;
        hitTimes.Add(Time.time);
        hitTimes.RemoveAll(t => Time.time - t > comboWindow);

        if (!InTutorial || nextStepAt > 0f || !MatchManager.CanFight) return;

        bool success = false;
        switch (stepIndex)
        {
            case 0: success = true; break;                                     // 아무 공격
            case 1: success = hitTimes.Count >= 3 && damage >= 30; break;     // 3연타, 마지막이 강공(32)
            case 2: success = damage >= grabMinDamage; break;                  // 막는 상대 잡기
            case 3: success = damage >= specialGrabMinDamage; break;           // 특수 잡기
            case 4: success = damage >= crouchHeavyMinDamage; break;           // 앉은 상대 강공
        }

        if (success)
        {
            MatchManager.Announce("좋아요!", 0.9f);
            nextStepAt = Time.time + 1.0f;
        }
    }

    // =========================================================
    // 몸 끝과 몸 끝 사이 간격 (잡기 사거리와 같은 기준)
    float GapToPlayer()
    {
        if (player == null) return 99f;
        Collider2D a = GrabHandler.GetBody(player.transform);
        Collider2D b = GrabHandler.GetBody(transform);
        if (a == null || b == null) return 99f;
        return Mathf.Abs(a.bounds.center.x - b.bounds.center.x) - a.bounds.extents.x - b.bounds.extents.x;
    }

    bool NeedsGrab { get { return stepIndex == 2 || stepIndex == 3; } }
    bool CloseEnough { get { return player != null && GapToPlayer() < player.specialGrab.reach - 0.03f; } }

    void Hint(string t)
    {
        hint = t;
        hintUntil = Time.time + 2.5f;
    }

    // 플레이어의 입력과 결과를 보고 한마디
    void Coach()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) { player = p.GetComponent<PlayerCombat>(); playerGrab = p.GetComponent<GrabHandler>(); }
            if (player == null || playerGrab == null) return;
        }

        if (Input.GetKeyDown(KeyCode.U)) uTime = Time.time;
        if (Input.GetKeyDown(KeyCode.I)) iTime = Time.time;
        if (Input.GetKeyDown(KeyCode.O)) oTime = Time.time;

        bool grabbing = playerGrab.IsGrabbing;
        if (grabbing && !wasGrabbing) { grabStartTime = Time.time; heldThisGrab = false; }
        if (playerGrab.IsHolding) heldThisGrab = true;
        bool grabEnded = wasGrabbing && !grabbing;
        wasGrabbing = grabbing;

        if (!InTutorial || nextStepAt > 0f) { hint = ""; return; }

        switch (stepIndex)
        {
            case 1:   // 콤보: U와 I를 너무 붙여 누르면 잡기가 나감
                if (grabEnded) Hint("너무 빨라서 잡기가 나갔어요!  하나씩  톡 - 톡 - 톡");
                break;

            case 2:   // 일반 잡기
                if (grabEnded && !heldThisGrab) Hint("잡기는 잘 나갔어요!  조금만 더 붙으세요");
                else if (LateNoGrab(Mathf.Max(uTime, iTime)) && Mathf.Abs(uTime - iTime) < 0.8f) Hint("U 와 I 를 더 딱 맞춰서  같이!");
                break;

            case 3:   // 특수 잡기
                if (grabEnded && !heldThisGrab) Hint("기술은 잘 나갔어요!  조금만 더 붙으세요");
                else if (grabEnded && oTime < grabStartTime - 0.5f) Hint("그건 일반 잡기!  U → I 다음에 O 까지!");
                else if (LateNoGrab(oTime) && oTime - uTime < 2f) Hint("U → I → O 를 더 빠르게  드르륵!");
                break;

            case 4:   // 앉은 상대
                if (grabEnded) Hint("앉으면 잡기를 피해요!  O 하나만 누르세요");
                break;
        }
    }

    // 마지막 키를 누르고 0.25초가 막 지났는데, 그동안 잡기가 안 나갔나
    bool LateNoGrab(float keyTime)
    {
        float since = Time.time - keyTime;
        return since >= 0.25f && since - Time.deltaTime < 0.25f && !playerGrab.IsGrabbing && grabStartTime < keyTime - 0.5f;
    }

    // 튜토리얼 전체 건너뛰기
    void SkipAll()
    {
        stepIndex = steps.Length - 1;
        AdvanceStep();
        finishedTime = Time.time - 1.2f;   // 끝나고 2초 기다리는 걸 0.8초로 줄임
    }

    void AdvanceStep()
    {
        nextStepAt = -1f;              // "좋아요!" 뒤에 Tab을 눌러도 두 단계가 넘어가지 않게
        stepStartTime = Time.time;
        hint = "";
        hitTimes.Clear();
        stepIndex++;
        if (stepIndex >= steps.Length)
        {
            stepIndex = steps.Length - 1;
            finished = true;
            finishedTime = Time.time;
            MatchManager.Announce(nextScene != "" ? "준비 끝!" : "튜토리얼 끝!", 2f);
        }
    }

    // =========================================================
    // 안내 글 (MatchManager의 임시 HUD와 같은 방식)
    void OnGUI()
    {
        float u = Screen.height / 100f;
        string text;
        if (InTutorial)
            text = "튜토리얼 " + (stepIndex + 1) + " / " + steps.Length + "\n" + steps[stepIndex].text;
        else
            text = "자유 연습   F1 서기   F2 막기   F3 앉기   F4 번갈아   (지금: " + StanceName(CurrentStance()) + ")";

        // 글자는 정식 UI 글자(HudText)로 그림 (OnGUI의 GUI.Label은 한글에 상자가 생김)
        int size = Mathf.RoundToInt((InTutorial ? 3.4f : 2.4f) * u);
        Color color = InTutorial ? new Color(1f, 0.95f, 0.6f) : Color.white;
        Font font = (MatchManager.Instance != null) ? MatchManager.Instance.font : null;
        Rect r = new Rect(0, 11f * u, Screen.width, 14f * u);
        HudText.Draw("tutorial", r, text, size, TextAnchor.UpperCenter, color, font, true);

        // 코치의 한마디. 할 말이 없으면 잡기 단계에선 거리를 알려 줌
        if (InTutorial && nextStepAt < 0f)
        {
            string line = "";
            Color lineColor = new Color(1f, 0.6f, 0.35f);
            if (hint != "" && Time.time < hintUntil) line = hint;
            else if (NeedsGrab)
            {
                bool close = CloseEnough;
                line = close ? "딱 좋은 거리!  지금 누르세요!" : "더 가까이!";
                if (close) lineColor = new Color(0.5f, 1f, 0.55f);
            }
            if (line != "")
                HudText.Draw("tutorial coach", new Rect(0, 28f * u, Screen.width, 6f * u), line, Mathf.RoundToInt(3.6f * u), TextAnchor.UpperCenter, lineColor, font, true);
        }

        // 건너뛰기 안내 (화면 맨 아래). 한 단계에서 오래 막히면 노랗고 크게
        if (InTutorial)
        {
            bool stuck = Time.time - stepStartTime > stuckTime;
            string skip = (stuck ? "어려우면 넘어가도 돼요!   " : "") + "[Tab] 이번 단계 넘기기     [Backspace] 바로 싸우러 가기";
            int skipSize = Mathf.RoundToInt((stuck ? 3.2f : 2.4f) * u);
            Color skipColor = stuck ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 1f, 1f, 0.8f);
            HudText.Draw("tutorial skip", new Rect(0, 92f * u, Screen.width, 5f * u), skip, skipSize, TextAnchor.UpperCenter, skipColor, font, true);
        }
    }

    string StanceName(Stance s)
    {
        switch (s)
        {
            case Stance.Guard: return "막기";
            case Stance.Crouch: return "앉기";
            default: return "서기";
        }
    }
}