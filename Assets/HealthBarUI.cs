using UnityEngine;
using UnityEngine.UI;

// 격투게임 스타일 체력바. Canvas와 바를 코드로 직접 만들기 때문에
// 빈 오브젝트에 이 컴포넌트 하나만 붙이면 끝 (Inspector 연결 불필요).
// 프로토타입용 임시 UI - 나중에 3번 담당자가 제대로 된 UI로 교체하면 됨.
public class HealthBarUI : MonoBehaviour
{
    [Header("대상 (비워두면 태그로 자동 탐색)")]
    public Health playerHealth;
    public Health enemyHealth;

    [Header("바 크기/위치")]
    public Vector2 barSize = new Vector2(700f, 38f);
    public Vector2 barMargin = new Vector2(60f, 60f);

    [Header("색상")]
    public Color playerColor = new Color(0.30f, 0.85f, 0.40f);
    public Color enemyColor = new Color(0.90f, 0.35f, 0.30f);
    public Color delayedColor = new Color(0.95f, 0.80f, 0.20f);  // 뒤따라오는 노란 바
    public Color lowHealthColor = new Color(0.95f, 0.15f, 0.15f);
    public Color backColor = new Color(0.08f, 0.08f, 0.10f, 0.90f);

    [Header("연출")]
    public float delayedBarSpeed = 0.5f;              // 노란 바가 따라오는 속도
    [Range(0f, 1f)] public float lowHealthRatio = 0.3f; // 이 아래면 빨갛게

    private Image playerFill, playerDelayed;
    private Image enemyFill, enemyDelayed;
    private float playerDelayedValue = 1f;
    private float enemyDelayedValue = 1f;

    private Sprite whiteSprite;

    void Start()
    {
        // 대상 자동 탐색
        if (playerHealth == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerHealth = p.GetComponent<Health>();
        }
        if (enemyHealth == null)
        {
            GameObject e = GameObject.FindGameObjectWithTag("Enemy");
            if (e != null) enemyHealth = e.GetComponent<Health>();
        }

        whiteSprite = CreateWhiteSprite();
        BuildUI();
    }

    void Update()
    {
        UpdateBar(playerHealth, playerFill, playerDelayed, ref playerDelayedValue, playerColor);
        UpdateBar(enemyHealth, enemyFill, enemyDelayed, ref enemyDelayedValue, enemyColor);
    }

    void UpdateBar(Health hp, Image fill, Image delayed, ref float delayedValue, Color baseColor)
    {
        if (hp == null || fill == null) return;

        float ratio = (hp.maxHealth > 0)
            ? Mathf.Clamp01((float)hp.currentHealth / hp.maxHealth)
            : 0f;

        fill.fillAmount = ratio;
        fill.color = (ratio <= lowHealthRatio) ? lowHealthColor : baseColor;

        // 노란 바는 천천히 따라 내려오고, 회복할 때는 즉시 맞춤
        if (delayedValue > ratio)
            delayedValue = Mathf.MoveTowards(delayedValue, ratio, delayedBarSpeed * Time.unscaledDeltaTime);
        else
            delayedValue = ratio;

        if (delayed != null) delayed.fillAmount = delayedValue;
    }

    // ---------------- UI 생성 ----------------

    void BuildUI()
    {
        GameObject canvasGo = new GameObject("HealthBar Canvas");
        canvasGo.transform.SetParent(transform, false);

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;   // 다른 UI보다 위에

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 플레이어: 왼쪽 위, 체력이 왼쪽에 남고 오른쪽부터 깎임
        CreateBar(canvasGo.transform, "PlayerBar",
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(barMargin.x, -barMargin.y),
                  playerColor, 0,
                  out playerDelayed, out playerFill);

        // 적: 오른쪽 위, 거울처럼 반대 방향
        CreateBar(canvasGo.transform, "EnemyBar",
                  new Vector2(1f, 1f), new Vector2(1f, 1f),
                  new Vector2(-barMargin.x, -barMargin.y),
                  enemyColor, 1,
                  out enemyDelayed, out enemyFill);
    }

    void CreateBar(Transform parent, string name,
                   Vector2 anchor, Vector2 pivot, Vector2 pos,
                   Color fillColor, int fillOrigin,
                   out Image delayedImg, out Image fillImg)
    {
        // 배경 (테두리 역할)
        GameObject root = new GameObject(name, typeof(RectTransform));
        root.transform.SetParent(parent, false);

        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = barSize;

        Image backImg = root.AddComponent<Image>();
        backImg.sprite = whiteSprite;
        backImg.color = backColor;

        // 노란 바 (뒤에서 천천히 따라옴)
        delayedImg = CreateFillImage("Delayed", root.transform, delayedColor, fillOrigin);

        // 실제 체력 바 (위에 그려짐)
        fillImg = CreateFillImage("Fill", root.transform, fillColor, fillOrigin);
    }

    Image CreateFillImage(string name, Transform parent, Color color, int fillOrigin)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        // 부모 안쪽에 4px 여백 두고 꽉 채우기
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(4f, 4f);
        rt.offsetMax = new Vector2(-4f, -4f);

        Image img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = fillOrigin;   // 0 = 왼쪽부터, 1 = 오른쪽부터
        img.fillAmount = 1f;

        return img;
    }

    // Image의 Filled 모드는 스프라이트가 있어야 제대로 작동해서 흰색 1픽셀을 만들어 씀
    Sprite CreateWhiteSprite()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
    }
}
