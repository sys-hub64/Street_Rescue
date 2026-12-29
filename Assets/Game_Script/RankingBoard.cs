using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 랭킹 한 줄
[Serializable]
public class RankEntry
{
    public string id;           // 기록마다 다른 번호 (나중에 그림 파일 이름으로 씀)
    public string name;         // 영어 3글자
    public int score;
    public float startLevel;    // 시작 난이도
    public int reached;         // 몇 번째 보스까지 갔나 (1부터)
    public bool clear;          // 끝까지 깼나
    public float time;          // 걸린 시간 (초)
    public int continues;       // 이어하기 횟수
    public bool booth;          // 부스 모드(2보스까지)였나
    public string date;         // 등록한 시각
}

// 랭킹판 저장소. 화면은 RankingScreen이 그림.
//
// [저장] 등록할 때마다 바로 파일로 씀 (축제가 이틀이라 중간에 게임이 꺼져도 기록이 남아야 함)
//   위치: Application.persistentDataPath/ranking.json
//   (윈도우에서는 보통 C:\Users\이름\AppData\LocalLow\회사이름\게임이름\)
//   임시 파일에 다 쓴 뒤 바꿔치기 -> 쓰는 도중 전원이 나가도 원래 파일은 안 망가짐
// [순서] 점수 높은 순, 같으면 걸린 시간이 짧은 쪽이 위
// [크기] 100위까지. 밀려난 기록은 지움
public static class RankingBoard
{
    public const int MaxEntries = 100;

    [Serializable]
    public class RankFile { public List<RankEntry> entries = new List<RankEntry>(); }   // JsonUtility가 읽고 쓰는 묶음

    static RankFile data;

    static string FilePath { get { return Path.Combine(Application.persistentDataPath, "ranking.json"); } }

    public static List<RankEntry> Entries { get { Load(); return data.entries; } }

    static void Load()
    {
        if (data != null) return;
        try
        {
            if (File.Exists(FilePath)) data = JsonUtility.FromJson<RankFile>(File.ReadAllText(FilePath));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RankingBoard] 랭킹 파일을 못 읽었음, 빈 랭킹으로 시작: " + e.Message);
        }
        if (data == null || data.entries == null) data = new RankFile();
    }

    static void Save()
    {
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RankingBoard] 랭킹 저장 실패: " + e.Message);
        }
    }

    // a가 b보다 위인가
    static bool Better(RankEntry a, RankEntry b)
    {
        if (a.score != b.score) return a.score > b.score;
        return a.time < b.time;
    }

    // 이 기록이 들어가면 몇 번째(0부터)가 되나. 100위 밖이면 MaxEntries 이상
    public static int RankFor(RankEntry e)
    {
        Load();
        int i = 0;
        while (i < data.entries.Count && !Better(e, data.entries[i])) i++;
        return i;
    }

    // 등록. 들어간 순위(0부터)를 돌려줌. 100위 밖이면 -1 (저장 안 함)
    public static int Add(RankEntry e)
    {
        int i = RankFor(e);
        if (i >= MaxEntries) return -1;
        data.entries.Insert(i, e);
        if (data.entries.Count > MaxEntries) data.entries.RemoveRange(MaxEntries, data.entries.Count - MaxEntries);
        Save();
        return i;
    }

    // 관리자용: 전부 지우기
    public static void Clear()
    {
        Load();
        data.entries.Clear();
        Save();
    }

    public static string ReachedText(RankEntry e)
    {
        if (e.clear) return e.booth ? "CLEAR (부스)" : "CLEAR";
        return e.reached + "보스";
    }
}
