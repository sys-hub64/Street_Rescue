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
//  Tab = 튜토리얼 단계 건너뛰기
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
    public int specialGrabMinDamage = 45;   // 특수 잡기 50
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
        new Step(Stance.Stand,  "U → I → O 를 빠르게!\n맞으면 약·중·강 3연타 콤보"),
        new Step(Stance.Guard,  "샌드백이 막고 있어요 (파란색). 공격은 안 통해요\nU + I 를 동시에 눌러 잡기!"),
        new Step(Stance.Guard,  "막는 상대에게 U → I → O = 특수 잡기\n(데미지 50, 주인공 전용)"),
        new Step(Stance.Crouch, "샌드백이 앉았어요 (납작). 잡기는 안 통해요\nO (강공)로 때리면 더 아파요!"),
    };
    private int stepIndex = 0;
    private bool finished = false;
    private float finishedTime;
    private float nextStepAt = -1f;   // 성공 후 잠깐 쉬었다 다음 단계로

    // ----- 부품 -----
    private CombatantState state;
    private Health health;
    private int prevHp = -1;
    private float lastHitTime = -99f;
    private readonly List<float> hitTimes = new List<float>();

    public bool InTutorial { get { return tutorial && !finished; } }

    void Start()
    {
        state = GetComponent<CombatantState>();
        health = GetComponent<Health>();
    }

    void Update()
    {
        HandleKeys();
        ApplyStance(CurrentStance());
        TrackDamage();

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
        if (Input.GetKeyDown(KeyCode.Tab) && InTutorial) AdvanceStep();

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

    void AdvanceStep()
    {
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

        GUIStyle s = new GUIStyle(GUI.skin.label);
        s.fontSize = Mathf.RoundToInt((InTutorial ? 3.4f : 2.4f) * u);
        s.alignment = TextAnchor.UpperCenter;
        s.fontStyle = FontStyle.Bold;
        if (MatchManager.Instance != null && MatchManager.Instance.font != null) s.font = MatchManager.Instance.font;

        Rect r = new Rect(0, 11f * u, Screen.width, 14f * u);
        s.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(r.x + 0.3f * u, r.y + 0.3f * u, r.width, r.height), text, s);
        s.normal.textColor = InTutorial ? new Color(1f, 0.95f, 0.6f) : Color.white;
        GUI.Label(r, text, s);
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
