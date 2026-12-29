using UnityEngine;

// 랭킹 화면 (Title 씬에서 TitleScreen이 자동으로 붙임. 직접 붙일 필요 없음)
//
// [흐름] 판이 끝나면 타이틀로 돌아옴 -> 점수가 있으면 이름 3글자 -> 랭킹판 -> 타이틀
//   타이틀에서 R 키로 랭킹판만 볼 수도 있음
// [이름] 영어 1~12글자. 키보드로 치고 Backspace로 지움 (한/영 키가 영어여야 함), Enter 등록
//   ↑/↓ 커서 자리 글자 바꾸기, ←/→ 커서 옮기기 (키보드 없이 방향키만으로도 쓸 수 있게)
//   비워 두고 등록하면 "???"
//   30초 동안 아무 키도 안 누르면 지금 이름 그대로 등록 (손님이 그냥 가 버린 경우)
// [랭킹판] Enter/Space/Esc로 타이틀. 20초 지나면 저절로 타이틀
// [관리자] 랭킹판에서 Ctrl + Shift + Delete 를 2초 안에 두 번 -> 랭킹 전부 지우기
public class RankingScreen : MonoBehaviour
{
    public Font font;

    enum Mode { None, Name, Board }
    Mode mode = Mode.None;

    RankEntry entry;                  // 이름을 받는 중인 기록
    int highlight = -1;               // 랭킹판에서 반짝일 줄 (방금 등록한 기록)
    bool outOfBoard = false;          // 100위 밖이라 등록 못 함
    public const int MaxNameLength = 12;
    System.Text.StringBuilder nameText = new System.Text.StringBuilder();
    int cursor = 0;   // 0 ~ 글자 수 (글자 수 자리 = 다음에 쓸 빈칸)
    float idle = 0f;
    float lastClearPress = -10f;
    string notice = "";
    float noticeUntil = 0f;

    const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    const float NameTimeout = 30f, BoardTimeout = 20f;

    // 떠 있는 중, 또는 방금(이번·지난 프레임) 닫힘 -> 닫을 때 누른 Enter가 타이틀의 "시작"으로 이어지지 않게
    public bool Busy { get { return mode != Mode.None || Time.frameCount <= closedFrame + 1; } }
    private int closedFrame = -10;
    private float modeStart = 0f;   // 이름 칸이 뜨자마자 Enter가 눌려 AAA로 등록되는 것 막기

    public void BeginEntry(RankEntry e)
    {
        entry = e;
        nameText.Length = 0;
        cursor = 0;
        idle = 0f;
        mode = Mode.Name;
        modeStart = Time.unscaledTime;
    }

    public void ShowBoard(int highlightIndex)
    {
        highlight = highlightIndex;
        idle = 0f;
        mode = Mode.Board;
    }

    void Update()
    {
        if (mode == Mode.None) return;
        if (Input.anyKeyDown) idle = 0f; else idle += Time.unscaledDeltaTime;

        if (mode == Mode.Name) UpdateName();
        else UpdateBoard();
    }

    void UpdateName()
    {
        // 키보드로 바로 치기: 커서 자리 글자를 바꾸거나, 끝이면 뒤에 붙임
        foreach (char c in Input.inputString)
        {
            if (c == '\b')
            {
                // 12글자가 꽉 찼을 때는 커서가 마지막 글자 위에 있으므로 그 글자를 지움
                if (nameText.Length == MaxNameLength && cursor == MaxNameLength - 1) nameText.Remove(cursor, 1);
                else if (cursor > 0) { nameText.Remove(cursor - 1, 1); cursor--; }
            }
            else if (c < 128 && char.IsLetter(c))
            {
                char up = char.ToUpperInvariant(c);
                if (cursor < nameText.Length) { nameText[cursor] = up; cursor++; }
                else if (nameText.Length < MaxNameLength) { nameText.Append(up); cursor++; }
            }
        }
        cursor = Mathf.Clamp(cursor, 0, Mathf.Min(nameText.Length, MaxNameLength - 1));

        // 방향키: 빈칸에서 ↑/↓를 누르면 A(또는 Z)를 새로 놓음
        int dir = Input.GetKeyDown(KeyCode.UpArrow) ? 1 : Input.GetKeyDown(KeyCode.DownArrow) ? -1 : 0;
        if (dir != 0)
        {
            if (cursor < nameText.Length) nameText[cursor] = Shift(nameText[cursor], dir);
            else if (nameText.Length < MaxNameLength) nameText.Append(dir > 0 ? 'A' : 'Z');
        }
        if (Input.GetKeyDown(KeyCode.LeftArrow)) cursor = Mathf.Max(0, cursor - 1);
        if (Input.GetKeyDown(KeyCode.RightArrow)) cursor = Mathf.Min(Mathf.Min(nameText.Length, MaxNameLength - 1), cursor + 1);

        bool confirm = (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                       && Time.unscaledTime - modeStart > 0.5f;
        if (confirm || idle > NameTimeout)
        {
            entry.name = nameText.Length > 0 ? nameText.ToString() : "???";
            entry.date = System.DateTime.Now.ToString("MM/dd HH:mm");
            int i = RankingBoard.Add(entry);
            outOfBoard = (i < 0);
            ShowBoard(i);
        }
    }

    static char Shift(char c, int d)
    {
        int i = Alphabet.IndexOf(c);
        if (i < 0) i = 0;
        i = (i + d + Alphabet.Length) % Alphabet.Length;
        return Alphabet[i];
    }

    void UpdateBoard()
    {
        // 관리자: Ctrl + Shift + Delete 두 번
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if (ctrl && shift && Input.GetKeyDown(KeyCode.Delete))
        {
            if (Time.unscaledTime - lastClearPress < 2f)
            {
                RankingBoard.Clear();
                highlight = -1;
                notice = "랭킹을 모두 지웠어요";
                noticeUntil = Time.unscaledTime + 2f;
                lastClearPress = -10f;
            }
            else
            {
                lastClearPress = Time.unscaledTime;
                notice = "한 번 더 누르면 랭킹을 모두 지워요";
                noticeUntil = Time.unscaledTime + 2f;
            }
            return;
        }

        bool back = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                 || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape);
        if (back || idle > BoardTimeout)
        {
            mode = Mode.None;
            closedFrame = Time.frameCount;
            entry = null;
            outOfBoard = false;
        }
    }

    // ---------------- 그리기 ----------------

    void OnGUI()
    {
        if (mode == Mode.None) return;
        float u = Screen.height / 100f;

        // 주의: OnGUI로 그린 막대는 HudText 글자보다 "위에" 그려짐 -> 글자 위에는 아무것도 칠하지 않음
        // (배경은 타이틀 카메라 색 그대로. 타이틀 글자는 TitleScreen이 안 그리니 저절로 숨음)

        if (mode == Mode.Name) DrawName(u);
        else DrawBoard(u);

        if (Time.unscaledTime < noticeUntil)
            Label("notice", new Rect(0, Screen.height - 12f * u, Screen.width, 4f * u), notice, 2.4f, new Color(1f, 0.6f, 0.5f), TextAnchor.MiddleCenter, u);
    }

    void DrawName(float u)
    {
        int rank = RankingBoard.RankFor(entry) + 1;
        Label("n-title", new Rect(0, 12f * u, Screen.width, 8f * u), entry.clear ? "CLEAR!" : "GAME OVER", 6f, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, u);
        Label("n-score", new Rect(0, 22f * u, Screen.width, 10f * u), entry.score.ToString("N0"), 8f, Color.white, TextAnchor.MiddleCenter, u);
        string rankText = rank <= RankingBoard.MaxEntries ? rank + "위" : "100위 밖";
        Label("n-rank", new Rect(0, 32f * u, Screen.width, 5f * u), rankText + "   ·   " + RankingBoard.ReachedText(entry) + "   ·   난이도 " + entry.startLevel.ToString("0.0"),
              2.8f, Gray(0.8f), TextAnchor.MiddleCenter, u);

        Label("n-ask", new Rect(0, 42f * u, Screen.width, 5f * u), "이름을 남겨 주세요 (영어 " + MaxNameLength + "글자까지)", 3.2f, Gray(0.85f), TextAnchor.MiddleCenter, u);

        // 글자 칸 12개 (화면 폭에 맞춰 칸 크기를 정함)
        float gap = 1f * u;
        float box = Mathf.Min(7f * u, (Screen.width * 0.8f - gap * (MaxNameLength - 1)) / MaxNameLength);
        float x0 = (Screen.width - (box * MaxNameLength + gap * (MaxNameLength - 1))) * 0.5f, y = 51f * u;
        bool blink = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.55f;
        for (int i = 0; i < MaxNameLength; i++)
        {
            Rect r = new Rect(x0 + i * (box + gap), y, box, box * 1.3f);
            bool filled = i < nameText.Length;
            // 칸 테두리만 (안을 칠하면 글자를 덮음)
            Border(r, Mathf.Max(1f, Mathf.Round(0.25f * u)),
                   (i == cursor) ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 1f, 1f, filled ? 0.35f : 0.12f));
            if (i == cursor && blink)
            {
                GUI.color = new Color(1f, 0.85f, 0.3f);
                GUI.DrawTexture(new Rect(r.x, r.yMax + 0.8f * u, r.width, 0.7f * u), Texture2D.whiteTexture);   // 칸 아래 밑줄
            }
            GUI.color = Color.white;
            if (filled)
                Label("n-letter" + i, r, nameText[i].ToString(), box / u * 0.75f, i == cursor ? new Color(1f, 0.9f, 0.4f) : Color.white, TextAnchor.MiddleCenter, u);
        }

        Label("n-help", new Rect(0, 72f * u, Screen.width, 4f * u), "키보드로 치기 (영어)   Backspace 지우기   ↑↓ 글자 바꾸기   ←→ 자리 옮기기", 2.2f, Gray(0.6f), TextAnchor.MiddleCenter, u);
        Label("n-enter", new Rect(0, 78f * u, Screen.width, 5f * u), "Enter 등록", 3.4f, new Color(1f, 0.95f, 0.6f), TextAnchor.MiddleCenter, u);
    }

    void DrawBoard(float u)
    {
        Label("b-title", new Rect(0, 6f * u, Screen.width, 8f * u), "RANKING", 6f, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, u);

        // 칸 위치 (화면 폭 비율)
        // 이름이 12글자까지라 이름 칸을 가장 넓게, 왼쪽 정렬
        float[] colX = { 0.14f, 0.22f, 0.44f, 0.62f, 0.74f, 0.84f };
        float[] colW = { 0.06f, 0.21f, 0.15f, 0.11f, 0.09f, 0.09f };
        TextAnchor[] colA = { TextAnchor.MiddleRight, TextAnchor.MiddleLeft, TextAnchor.MiddleRight, TextAnchor.MiddleCenter, TextAnchor.MiddleCenter, TextAnchor.MiddleCenter };
        string[] head = { "순위", "이름", "점수", "도달", "난이도", "시간" };

        float rowH = 5.2f * u, y0 = 17f * u;
        for (int c = 0; c < head.Length; c++)
            Label("b-h" + c, new Rect(Screen.width * colX[c], y0, Screen.width * colW[c], rowH), head[c], 2.2f, Gray(0.55f), colA[c], u);

        var list = RankingBoard.Entries;
        int shown = Mathf.Min(10, list.Count);
        for (int i = 0; i < 11; i++)
        {
            // 0~9 = 1~10위, 10 = 방금 등록한 기록이 10위 밖일 때 그 줄
            int idx = i;
            if (i == 10) { if (highlight < 10) { HideRow(i, head.Length); continue; } idx = highlight; }
            else if (i >= shown) { HideRow(i, head.Length); continue; }

            RankEntry e = list[idx];
            float y = y0 + rowH * (i + 1) + (i == 10 ? rowH * 0.5f : 0f);
            bool hl = (idx == highlight);
            if (hl)
            {
                // 방금 등록한 줄: 왼쪽에 깜빡이는 막대 + 밑줄 (글자 위는 안 칠함)
                float a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 6f);
                GUI.color = new Color(1f, 0.85f, 0.3f, a);
                GUI.DrawTexture(new Rect(Screen.width * 0.13f, y + rowH * 0.15f, 0.6f * u, rowH * 0.7f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Screen.width * 0.15f, y + rowH - 0.25f * u, Screen.width * 0.70f, Mathf.Max(1f, Mathf.Round(0.2f * u))), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            Color col = hl ? new Color(1f, 0.9f, 0.4f) : (idx < 3 ? Color.white : Gray(0.85f));
            string[] cells = { (idx + 1) + "", e.name, e.score.ToString("N0"), RankingBoard.ReachedText(e), e.startLevel.ToString("0.0"), StageFlow.FormatTime(e.time) };
            for (int c = 0; c < cells.Length; c++)
                Label("b-" + i + "-" + c, new Rect(Screen.width * colX[c], y, Screen.width * colW[c], rowH), cells[c], 2.8f, col, colA[c], u);
        }

        if (list.Count == 0)
            Label("b-empty", new Rect(0, y0 + rowH * 3, Screen.width, rowH), "아직 기록이 없어요. 첫 번째 이름을 남겨 보세요!", 2.8f, Gray(0.7f), TextAnchor.MiddleCenter, u);
        if (outOfBoard)
            Label("b-out", new Rect(0, y0 + rowH * 12, Screen.width, rowH), "아쉽게 100위 밖이에요. 난이도를 올리면 점수가 커져요!", 2.6f, Gray(0.8f), TextAnchor.MiddleCenter, u);

        Label("b-back", new Rect(0, Screen.height - 7f * u, Screen.width, 4f * u), "Enter 타이틀로", 2.6f, Gray(0.6f), TextAnchor.MiddleCenter, u);
    }

    static void Border(Rect r, float t, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void HideRow(int i, int cols) { /* 안 그린 글자는 HudText가 다음 프레임에 자동으로 숨김 */ }

    Color Gray(float t) { return Color.Lerp(new Color(0.05f, 0.05f, 0.07f), Color.white, t); }

    void Label(string id, Rect r, string text, float size, Color color, TextAnchor anchor, float u)
    {
        HudText.Draw("rank-" + id, r, text, Mathf.RoundToInt(size * u), anchor, color, font, true);
    }
}
