using UnityEngine;

// 공격 종류 (그림 고르기용). PlayerCombat과 EnemyBase가 지금 하는 기술을 이걸로 알려줌
public enum AnimMove { None, Light, Medium, Heavy, Grab }

// 상태에 맞춰 캐릭터 그림을 갈아 끼움. 플레이어·보스 공통.
//
// [쓰는 법]
//  1. Player(또는 Enemy) 프리팹에 이 컴포넌트를 붙임
//  2. Inspector의 칸에 그림을 끌어다 놓음. 칸이 비어 있으면 기본자세(Idle) 그림을 씀
//  3. 그림은 "오른쪽을 보는" 그림. 왼쪽은 자동으로 뒤집음
//
// [공격 그림 장수와 쓰이는 구간] (약=잽, 중=스트레이트, 강=어퍼컷)
//  1장 : 선딜·판정·후딜 모두 같은 그림
//  2장 : 0번 = 선딜, 1번 = 판정·후딜
//  3장 : 0번 = 선딜, 1번 = 판정, 2번 = 후딜   <- 추천 (준비 / 뻗음 / 거둠)
//  4장+: 기술 전체 시간에 고르게 나눠 재생
//  => 그림이 공격 판정 시간에 딱 맞춰 바뀜. 손님 눈에 "주먹이 닿는 순간"과 실제 판정이 일치
//
// [크기·위치]
//  게임을 시작할 때 몸 충돌 박스(Box Collider 2D) 높이를 재서 그림 크기를 자동으로 맞춤
//  그림 발 = 충돌 박스 바닥. 안 맞으면 Size Multiplier / Foot Offset으로 조절
//  (그림은 자식 오브젝트 "Visual (auto)"가 그리고, 원래 네모 그림은 숨김.
//   충돌 박스와 히트박스는 그대로라서 판정은 하나도 안 바뀜)
//
// [색 신호는 그대로]
//  방어 파랑, 경직 빨강, 공격 예고 노랑 번쩍임 등은 원래 네모에 칠해지던 색을 그림에 옮겨 칠함
[DefaultExecutionOrder(100)]   // 상태·색이 다 정해진 뒤에 그림을 고름
public class CharacterSprites : MonoBehaviour
{
    [Header("기본")]
    [Tooltip("기본자세. 여러 장이면 Idle Fps 속도로 반복 (숨쉬기 등)")]
    public Sprite[] idle;
    public float idleFps = 4f;
    [Tooltip("걷기. 여러 장을 Walk Fps 속도로 반복. 비어 있으면 기본자세")]
    public Sprite[] walk;
    public float walkFps = 10f;
    public Sprite jump;

    [Header("공격 (준비 / 뻗음 / 거둠 순서)")]
    public Sprite[] lightAttack;    // 잽
    public Sprite[] mediumAttack;   // 스트레이트
    public Sprite[] heavyAttack;    // 어퍼컷
    [Tooltip("잡기 (손 뻗기 / 붙잡기). 비어 있으면 스트레이트의 뻗은 그림을 씀")]
    public Sprite[] grab;

    [Header("방어·피격")]
    public Sprite guard;
    [Tooltip("비어 있으면 기본자세를 납작하게 눌러서 보여줌 (지금처럼)")]
    public Sprite crouch;
    public Sprite hit;
    public Sprite ko;

    [Header("크기·위치 (플레이 중에 바꿔 보며 맞추기)")]
    [Tooltip("그림 캔버스 높이 = 몸 충돌 박스 높이 x 이 값")]
    public float sizeMultiplier = 1.25f;
    [Tooltip("그림을 위(+)/아래(-)로 옮김. 그림 아래에 빈 공간이 있으면 음수로")]
    public float footOffset = 0f;
    [Tooltip("그림을 앞(+)/뒤(-)로 옮김. 바라보는 방향 기준")]
    public float forwardOffset = 0f;

    [Header("확인용")]
    [SerializeField] private string showing = "";

    // ----- 부품 -----
    private SpriteRenderer rootSr;     // 원래 네모 (숨기고 색·방향만 읽음)
    private SpriteRenderer sr;         // 그림을 그리는 자식
    private Collider2D body;
    private Rigidbody2D rb;
    private CombatantState state;
    private Health health;
    private PlayerCombat playerCombat;
    private EnemyBase enemyAI;

    private Color baseColor;           // 원래 네모 색 = "아무 신호 없음"
    private float bodyHeight = 1f;     // 시작할 때 잰 몸 높이 (앉기로 눌려도 안 바뀜)
    private float baseScaleY = 1f;
    private bool ready = false;

    // ----- 보스 그림 묶음 (Resources/Bosses)을 쓸 때만 바뀌는 값 -----
    // 묶음 그림은 900칸 캔버스 전체를 쓰고, 예전 그림은 캐릭터만 잘라 쓴 것(794칸)이라 크기를 맞춰 줌
    private float setScale = 1f;       // 그림을 몇 배로 키울까
    private float setFootGap = 0f;     // 그림 아래쪽 빈 공간 (캔버스 높이의 몇 %인지)

    void Awake()
    {
        rootSr = GetComponent<SpriteRenderer>();
        if (rootSr != null) baseColor = rootSr.color;   // 다른 스크립트가 색을 바꾸기 전에 기억
    }

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        state = GetComponent<CombatantState>();
        health = GetComponent<Health>();
        playerCombat = GetComponent<PlayerCombat>();
        enemyAI = GetComponent<EnemyBase>();
        body = GrabHandler.GetBody(transform);

        if (idle == null || idle.Length == 0 || idle[0] == null)
        {
            Debug.LogWarning(name + ": CharacterSprites의 Idle 칸이 비어 있어서 원래 그림을 그대로 씀");
            enabled = false;
            return;
        }

        if (body != null) bodyHeight = body.bounds.size.y;
        baseScaleY = transform.lossyScale.y;

        GameObject v = new GameObject("Visual (auto)");
        v.transform.SetParent(transform, false);
        sr = v.AddComponent<SpriteRenderer>();
        if (rootSr != null)
        {
            sr.sortingLayerID = rootSr.sortingLayerID;
            sr.sortingOrder = rootSr.sortingOrder;
            rootSr.enabled = false;   // 네모는 숨기고, 색·방향 계산에만 씀
        }
        ready = true;
    }

    // =========================================================
    // 보스 그림 묶음으로 갈아입기. 예: LoadSet("Infighter")
    // Resources/Bosses/이름 폴더에서 그림을 전부 꺼내, 파일 이름을 보고 칸을 채움
    public void LoadSet(string setName)
    {
        Sprite[] all = Resources.LoadAll<Sprite>("Bosses/" + setName);
        if (all.Length == 0)
        {
            Debug.LogWarning(name + ": Resources/Bosses/" + setName + " 폴더에 그림이 없어서 원래 그림을 그대로 씀");
            return;
        }

        idle = Frames(all, "idle_1", "idle_2");
        walk = Frames(all, "walk_1", "walk_2", "walk_3", "walk_2");
        lightAttack = Frames(all, "jab_1", "jab_2", "jab_1");
        mediumAttack = Frames(all, "straight_1", "straight_2", "straight_3");
        heavyAttack = Frames(all, "upper_1", "upper_2", "upper_3", "upper_4", "upper_5");
        jump = Find(all, "jump");
        guard = Find(all, "guard");
        crouch = Find(all, "crouch_3");

        setScale = 900f / 794f;
        setFootGap = 80f / 900f;
        Debug.Log(name + ": 보스 그림 '" + setName + "' " + all.Length + "장 불러옴");
    }

    // 이름 여러 개 -> 그림 여러 장
    Sprite[] Frames(Sprite[] all, params string[] names)
    {
        Sprite[] result = new Sprite[names.Length];
        for (int i = 0; i < names.Length; i++) result[i] = Find(all, names[i]);
        return result;
    }

    // 이름이 같은 그림 하나 찾기
    Sprite Find(Sprite[] all, string spriteName)
    {
        foreach (Sprite s in all)
            if (s.name == spriteName) return s;
        Debug.LogWarning(name + ": 그림 '" + spriteName + "'을 못 찾음");
        return null;
    }

    void LateUpdate()
    {
        if (!ready) return;

        bool squashFallback;
        Sprite s = Choose(out squashFallback);
        sr.sprite = s;

        // 방향·색: 원래 네모에 정해진 값을 그대로 옮김
        bool faceRight = true;
        if (rootSr != null)
        {
            faceRight = !rootSr.flipX;
            sr.flipX = rootSr.flipX;
            sr.color = (rootSr.color == baseColor) ? Color.white : rootSr.color;
        }

        Place(faceRight, squashFallback);
    }

    // =========================================================
    // 지금 보여줄 그림 고르기 (위에 있을수록 우선)
    Sprite Choose(out bool squashFallback)
    {
        squashFallback = false;
        Sprite idle0 = idle[0];

        // 1. 쓰러짐
        if (health != null && health.IsDead) return Pick(ko, idle0, "KO");

        if (state != null)
        {
            // 2. 잡힘·맞고 휘청임
            if (state.isGrabbed || (state.IsStunned && !state.InBlockStun)) return Pick(hit, idle0, "피격");
            // 3. 방어 (막는 중 경직 포함)
            if (state.isGuarding || state.InBlockStun) return Pick(guard, idle0, "방어");
        }

        // 4. 공격·잡기
        AnimMove move; float start; AttackData data;
        ReadMove(out move, out start, out data);
        if (move == AnimMove.Grab)
        {
            Sprite[] g = (grab != null && grab.Length > 0) ? grab : null;
            if (g != null)
            {
                // 붙잡은 뒤에는 마지막 그림
                bool holding = IsHolding();
                showing = "잡기";
                Sprite gs = g[holding ? g.Length - 1 : 0];
                return gs != null ? gs : idle0;
            }
            showing = "잡기 (스트레이트 그림)";
            return AttackFrame(mediumAttack, 1, -1f, idle0);
        }
        if (move != AnimMove.None && data != null)
        {
            Sprite[] frames = move == AnimMove.Light ? lightAttack : move == AnimMove.Medium ? mediumAttack : heavyAttack;
            float t = Time.time - start;           // 음수 = 아직 예고 중 (선딜 그림 유지)
            int phase = t < data.startup ? 0 : (t < data.startup + data.active ? 1 : 2);
            float total = data.startup + data.active + data.recovery;
            showing = (move == AnimMove.Light ? "잽" : move == AnimMove.Medium ? "스트레이트" : "어퍼컷")
                      + " " + (phase == 0 ? "준비" : phase == 1 ? "판정" : "거둠");
            return AttackFrame(frames, phase, total > 0f ? t / total : 0f, idle0);
        }

        // 5. 앉기
        if (state != null && state.isCrouching)
        {
            if (crouch != null) { showing = "앉기"; return crouch; }
            squashFallback = true;
            showing = "앉기 (그림 없음: 납작하게)";
            return Loop(idle, idleFps);
        }

        // 6. 공중
        if (rb != null && Mathf.Abs(rb.linearVelocity.y) > 0.5f && jump != null) { showing = "점프"; return jump; }

        // 7. 걷기
        if (rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.3f && walk != null && walk.Length > 0)
        {
            showing = "걷기";
            return Loop(walk, walkFps);
        }

        showing = "기본";
        return Loop(idle, idleFps);
    }

    // 공격 그림 장수에 따라 구간 배치 (위 설명 참고)
    Sprite AttackFrame(Sprite[] f, int phase, float progress, Sprite fallback)
    {
        if (f == null || f.Length == 0) return fallback;
        int i;
        if (f.Length == 1) i = 0;
        else if (f.Length == 2) i = phase == 0 ? 0 : 1;
        else if (f.Length == 3 || progress < 0f) i = Mathf.Min(phase, f.Length - 1);
        else i = Mathf.Clamp(Mathf.FloorToInt(progress * f.Length), 0, f.Length - 1);
        return f[i] != null ? f[i] : fallback;
    }

    Sprite Loop(Sprite[] f, float fps)
    {
        if (f.Length == 1 || fps <= 0f) return f[0];
        int i = Mathf.FloorToInt(Time.time * fps) % f.Length;
        return f[i] != null ? f[i] : f[0];
    }

    Sprite Pick(Sprite s, Sprite fallback, string label)
    {
        showing = (s != null) ? label : label + " (그림 없음: 기본자세)";
        return s != null ? s : fallback;
    }

    void ReadMove(out AnimMove move, out float start, out AttackData data)
    {
        move = AnimMove.None; start = 0f; data = null;
        if (playerCombat != null)
        {
            move = playerCombat.CurrentAnimMove;
            start = playerCombat.AnimMoveStart;
            data = playerCombat.AnimAttack;
        }
        else if (enemyAI != null)
        {
            move = enemyAI.CurrentAnimMove;
            start = enemyAI.AnimMoveStart;
            data = enemyAI.AnimAttack;
        }
    }

    bool IsHolding()
    {
        GrabHandler g = GetComponent<GrabHandler>();
        return g != null && g.IsHolding;
    }

    // =========================================================
    // 크기: 몸 높이에 맞춤 / 위치: 그림 바닥 = 충돌 박스 바닥
    // 부모(네모)의 Scale (예: 세로 2배, 앉기 납작)은 그림에 영향 없게 되돌림
    void Place(bool faceRight, bool squashFallback)
    {
        Sprite refSprite = idle[0];
        float refH = refSprite.bounds.size.y;
        if (refH <= 0f) return;

        float scale = bodyHeight * sizeMultiplier * setScale / refH;   // 월드 기준 그림 배율
        Vector3 parent = transform.lossyScale;
        float sy = scale;
        if (squashFallback) sy *= parent.y / baseScaleY;    // 앉기 그림이 없으면 지금처럼 눌러서 보여줌

        sr.transform.localScale = new Vector3(scale / Mathf.Abs(parent.x), sy / Mathf.Abs(parent.y), 1f);

        Bounds b = (body != null) ? body.bounds : new Bounds(transform.position, Vector3.one);
        float x = b.center.x + (faceRight ? forwardOffset : -forwardOffset);
        float y = b.min.y + footOffset - (refSprite.bounds.min.y + refH * setFootGap) * sy;   // 피벗이 어디든 그림 바닥을 발에 맞춤
        sr.transform.position = new Vector3(x, y, transform.position.z);
    }
}