using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 화면 글자를 유니티 정식 UI 글자(Text 컴포넌트)로 그려 줌.
//
// [왜 만들었나]
//  OnGUI의 GUI.Label은 이 유니티 버전에서 한글 글자마다 어두운 상자가 생기고 받침이 잘렸음.
//  정식 UI 글자는 그런 문제가 없어서, 글자만 이쪽으로 옮김 (체력바 막대는 OnGUI 그대로).
//
// [쓰는 법]
//  OnGUI 안에서 GUI.Label 대신 HudText.Draw("이름", 영역, 글자, 크기, 정렬, 색, 폰트)를 부름.
//  - "이름"은 글자 칸마다 달라야 함 (같은 이름이면 같은 칸을 고쳐 씀)
//  - 영역(Rect)은 OnGUI와 같은 화면 좌표 (왼쪽 위가 0,0)
//  - 이번 프레임에 안 부른 글자 칸은 자동으로 숨김
//  씬에 직접 붙일 필요 없음. 처음 부를 때 "HudText (auto)" 캔버스가 저절로 생김.
public class HudText : MonoBehaviour
{
    private static HudText inst;

    private class Label
    {
        public Text text;
        public Shadow shadow;
        public int lastFrame;
    }
    private readonly Dictionary<string, Label> labels = new Dictionary<string, Label>();
    private Font defaultFont;

    static HudText Get()
    {
        if (inst == null)   // 씬을 다시 불러오면 사라지므로 그때마다 새로 만듦
        {
            GameObject go = new GameObject("HudText (auto)");
            inst = go.AddComponent<HudText>();
            Canvas c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 100;
            c.pixelPerfect = true;   // 글자를 화면 픽셀 칸에 딱 맞춤 (반 픽셀에 걸치면 번져 보임)
            inst.defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        return inst;
    }

    public static void Draw(string id, Rect r, string s, int size, TextAnchor anchor, Color color, Font font, bool shadow = true)
    {
        // OnGUI는 한 프레임에 여러 번 불림 (Layout, Repaint...). 한 번만 처리
        if (Event.current != null && Event.current.type != EventType.Repaint) return;

        HudText h = Get();
        Label l;
        if (!h.labels.TryGetValue(id, out l))
        {
            l = h.Create(id);
            h.labels[id] = l;
        }

        RectTransform rt = l.text.rectTransform;
        // 위치·크기를 정수 픽셀로 (Screen.height * 0.4 같은 값은 소수가 나와서 글자가 픽셀 사이에 걸쳐 흐려짐)
        rt.anchoredPosition = new Vector2(Mathf.Round(r.x), -Mathf.Round(r.y));   // OnGUI는 아래로 +, UI는 위로 +
        rt.sizeDelta = new Vector2(Mathf.Round(r.width), Mathf.Round(r.height));

        l.text.font = (font != null) ? font : h.defaultFont;
        l.text.fontSize = Mathf.Max(8, size);
        l.text.alignment = anchor;
        l.text.color = color;
        l.text.text = s;

        // 그림자: 글자 크기에 비례해서 살짝 오른쪽 아래로. 정수 픽셀만큼만 (1.4픽셀처럼 소수면 그림자가 번짐)
        l.shadow.enabled = shadow;
        float d = Mathf.Max(1f, Mathf.Round(size * 0.06f));
        l.shadow.effectDistance = new Vector2(d, -d);

        l.lastFrame = Time.frameCount;
        if (!l.text.gameObject.activeSelf) l.text.gameObject.SetActive(true);
    }

    Label Create(string id)
    {
        GameObject go = new GameObject("Text: " + id);
        go.transform.SetParent(transform, false);

        Text t = go.AddComponent<Text>();
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;   // 칸보다 길어도 자르지 않음
        t.verticalOverflow = VerticalWrapMode.Overflow;

        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);    // 화면 왼쪽 위 기준
        rt.pivot = new Vector2(0f, 1f);

        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.8f);

        return new Label { text = t, shadow = sh, lastFrame = -1 };
    }

    // 지난 프레임에 그려지지 않은 글자는 숨김 (예: FIGHT! 글자가 사라질 때)
    void LateUpdate()
    {
        foreach (Label l in labels.Values)
        {
            if (l.lastFrame < Time.frameCount - 1 && l.text.gameObject.activeSelf)
                l.text.gameObject.SetActive(false);
        }
    }
}