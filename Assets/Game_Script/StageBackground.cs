using UnityEngine;
using UnityEngine.SceneManagement;

// 보스(라운드)마다 배경 바꾸기. 씬에 아무것도 붙이지 않아도 됨.
//
// [하는 일] 전투 씬이 열릴 때마다
//  1. 지금 보스가 누구인지 보고, Resources/Backgrounds에서 이름이 맞는 그림을 꺼냄
//  2. 그림 속 바닥선을 실제 땅 높이에 맞추고, 화면을 꽉 채우게 키움
//  3. 회색 땅 네모는 안 보이게 함 (그림만 숨김. 충돌은 그대로라서 캐릭터는 똑같이 서 있음)
//
// [그림 바꾸기] 640x360 PNG를 같은 이름으로 덮어쓰면 끝. 바닥선은 위에서 278픽셀
//  Stage0_Riverside = 튜토리얼 / Stage1_Alley = 1보스 / Stage2_Bar = 2보스 / Stage3_Rooftop = 3보스
public class StageBackground : MonoBehaviour
{
    const float FloorFromTop = 278f;      // 그림에서 바닥선의 위치 (픽셀)
    const int Order = -100;               // 캐릭터(0, 10)보다 훨씬 뒤

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnemyBase enemy = FindFirstObjectByType<EnemyBase>();
        if (enemy == null) return;        // 타이틀처럼 싸우지 않는 씬

        string file = FileFor(enemy);
        Sprite picture = Resources.Load<Sprite>("Backgrounds/" + file);
        if (picture == null)
        {
            Debug.LogWarning("[StageBackground] Resources/Backgrounds/" + file + " 그림이 없어서 배경 없이 진행함");
            return;
        }

        GameObject go = new GameObject("Background (auto)");
        go.AddComponent<StageBackground>().Show(picture);
        Debug.Log("[StageBackground] 배경: " + file);
    }

    static string FileFor(EnemyBase enemy)
    {
        if (enemy.GetComponent<SandbagTutorial>() != null) return "Stage0_Riverside";

        // 타이틀에서 시작했으면 지금 순서의 보스, 전투 씬에서 바로 ▶를 눌렀으면 Inspector의 Preset
        BossPreset boss = StageFlow.Running ? StageFlow.CurrentBoss : enemy.preset;
        switch (boss)
        {
            case BossPreset.Outboxer: return "Stage2_Bar";
            case BossPreset.Dirty:
            case BossPreset.DirtyDagger: return "Stage3_Rooftop";
            default: return "Stage1_Alley";
        }
    }

    void Show(Sprite picture)
    {
        SpriteRenderer sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = picture;
        sr.sortingOrder = Order;

        float floorY = HideGround();

        // 화면보다 조금 크게 (카메라가 흔들려도 가장자리가 안 보이게)
        Camera cam = Camera.main;
        float width = picture.bounds.size.x, height = picture.bounds.size.y;
        float scale = 1.03f, centerX = 0f;
        if (cam != null && cam.orthographic)
        {
            scale = Mathf.Max(scale, (cam.orthographicSize * cam.aspect * 2f + 0.4f) / width);
            centerX = cam.transform.position.x;
        }

        // 그림 한가운데에서 바닥선까지의 거리만큼 위로 올려서, 바닥선 = 진짜 땅
        float floorBelowCenter = (FloorFromTop / picture.rect.height - 0.5f) * height * scale;
        transform.localScale = new Vector3(scale, scale, 1f);
        transform.position = new Vector3(centerX, floorY + floorBelowCenter, 0f);
    }

    // 땅 = 콜라이더는 있는데 싸우는 캐릭터가 아닌 그림. 숨기고 윗면 높이를 돌려줌
    static float HideGround()
    {
        float top = -0.5f;
        float widest = 0f;
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
        {
            Collider2D c = r.GetComponent<Collider2D>();
            if (c == null || c.isTrigger || r.GetComponentInParent<CombatantState>() != null) continue;
            r.enabled = false;
            if (c.bounds.size.x > widest) { widest = c.bounds.size.x; top = c.bounds.max.y; }
        }
        return top;
    }
}