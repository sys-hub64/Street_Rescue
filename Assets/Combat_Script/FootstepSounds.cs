using UnityEngine;

// 발소리와 착지 소리 (플레이어·보스 공통). 어디에 붙일 필요 없이 게임을 켜면 자동으로 생김.
//
// [원리] 만보기와 같음
//  실제로 움직인 거리를 재다가, 한 걸음(stride)만큼 쌓이면 발소리를 한 번 냄
//  => 빨리 걸으면 자주, 천천히 걸으면 드문드문 남. 벽에 막혀 제자리걸음이면 안 남
//
// 소리: Assets/Resources/Footsteps 의 step_1~4, land (Kenney, CC0)
public class FootstepSounds : MonoBehaviour
{
    const float Stride = 2.2f;         // 한 걸음 거리 (작을수록 발소리가 잦음)
    const float StepVolume = 0.45f;
    const float LandVolume = 0.6f;
    const float EnemyVolume = 0.7f;    // 보스 발소리는 조금 작게

    // 걷는 사람 한 명의 기록
    class Walker
    {
        public Rigidbody2D rb;
        public CombatantState state;
        public Health health;
        public float volume, lastX, walked, fallSpeed;
    }

    Walker player, enemy;
    AudioClip[] steps;
    AudioClip land;
    AudioSource source;
    int lastStep = -1;
    float nextSearch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        GameObject go = new GameObject("FootstepSounds (auto)");
        DontDestroyOnLoad(go);         // 씬이 바뀌어도 하나로 계속 씀
        go.AddComponent<FootstepSounds>();
    }

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        steps = new AudioClip[4];
        for (int i = 0; i < steps.Length; i++) steps[i] = Resources.Load<AudioClip>("Footsteps/step_" + (i + 1));
        land = Resources.Load<AudioClip>("Footsteps/land");
    }

    void FixedUpdate()
    {
        // 씬이 바뀌면 옛 캐릭터가 사라지므로 다시 찾음 (0.3초에 한 번만)
        if ((Gone(player) || Gone(enemy)) && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 0.3f;
            if (Gone(player)) player = Make(FindFirstObjectByType<PlayerCombat>(), 1f);
            if (Gone(enemy)) enemy = Make(FindFirstObjectByType<EnemyBase>(), EnemyVolume);
        }
        Track(player);
        Track(enemy);
    }

    static bool Gone(Walker w) { return w == null || w.rb == null; }

    static Walker Make(Component c, float volume)
    {
        if (c == null) return null;
        Rigidbody2D rb = c.GetComponent<Rigidbody2D>();
        if (rb == null) return null;
        return new Walker
        {
            rb = rb, volume = volume, lastX = rb.position.x,
            state = c.GetComponent<CombatantState>(), health = c.GetComponent<Health>()
        };
    }

    void Track(Walker w)
    {
        if (Gone(w)) return;

        float moved = Mathf.Abs(w.rb.position.x - w.lastX);
        w.lastX = w.rb.position.x;
        float vy = w.rb.linearVelocity.y;
        bool canAct = (w.state == null || w.state.CanAct) && (w.health == null || !w.health.IsDead);

        // 공중: 떨어지는 속도만 기억
        if (Mathf.Abs(vy) > 0.5f)
        {
            w.fallSpeed = Mathf.Max(w.fallSpeed, -vy);
            w.walked = 0f;
            return;
        }

        // 방금 땅에 닿음
        if (w.fallSpeed > 4f) Play(land, LandVolume * w.volume);
        w.fallSpeed = 0f;

        // 맞아서 밀리거나 던져진 건 걸음이 아님. 순간이동(씬 시작 등)도 뺌
        if (!canAct || moved > 1.5f) { w.walked = 0f; return; }

        // 멈추면 반 걸음 남겨 둠 -> 다시 걸으면 첫 발소리가 금방 남
        if (moved < 0.005f) { w.walked = Stride * 0.6f; return; }

        w.walked += moved;
        if (w.walked < Stride) return;
        w.walked = 0f;

        // 같은 발소리가 연달아 안 나오게
        int i = Random.Range(0, steps.Length);
        if (i == lastStep) i = (i + 1) % steps.Length;
        lastStep = i;
        Play(steps[i], StepVolume * w.volume);
    }

    void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(clip, volume);
    }
}
