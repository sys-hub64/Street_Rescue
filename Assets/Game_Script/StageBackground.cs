using UnityEngine;

// 보스(스테이지)마다 배경 바꾸기. 배경 SpriteRenderer가 붙은 오브젝트에 같이 붙임.
//  Stage Sprites: 1보스 골목 / 2보스 지하 기지 / 3보스 결전장 순서로 넣기
//  칸이 비어 있으면 그림은 그대로 두고 색(Stage Tints)만 바꿈
//  -> 배경 그림이 늦으면 골목 한 장을 색만 바꿔 세 스테이지에 쓰는 비상 계획 그대로
public class StageBackground : MonoBehaviour
{
    public Sprite[] stageSprites = new Sprite[3];
    public Color[] stageTints =
    {
        Color.white,                       // 1보스: 그대로
        new Color(0.65f, 0.7f, 0.85f),     // 2보스: 푸르스름 (지하)
        new Color(0.95f, 0.7f, 0.6f),      // 3보스: 붉은 기 (결전)
    };

    void Start()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;

        int i = StageFlow.Running ? StageFlow.Stage : 0;
        if (i < stageSprites.Length && stageSprites[i] != null) sr.sprite = stageSprites[i];
        if (i < stageTints.Length) sr.color = stageTints[i];
    }
}
