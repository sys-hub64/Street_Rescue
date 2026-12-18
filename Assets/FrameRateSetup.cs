using UnityEngine;

// 화면 60fps + 물리(판정) 초당 60번으로 고정.
// 씬에 붙일 필요 없음 - 게임이 켜질 때 자동으로 실행됨 (MatchManager 자동 생성과 같은 방식).
//
// 왜 60인가 (개발정리 9번 6)
// - 부스 PC마다 프레임이 달라도 같은 게임이 되게
//   (예전엔 약공 선딜 0.04초가 60fps에선 0.05초, 30fps에선 0.067초로 실제 시간이 달라졌음)
// - 격투 게임 프레임 데이터의 기준 단위 = 1/60초
// - 히트박스 판정은 물리 단계에서 검사함 -> 화면과 판정을 같은 박자(1/60초)로 맞춤
//
// Project Settings > Time의 Fixed Timestep은 0.02로 보여도 실행할 때 이 코드가 1/60로 덮어씀.
public static class FrameRateSetup
{
    public const int TargetFps = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        // 물리(판정) 간격: 기본 0.02초(초당 50번) -> 1/60초(초당 60번)
        Time.fixedDeltaTime = 1f / TargetFps;

#if UNITY_EDITOR
        // 에디터 Game 창은 VSync 설정을 무시할 때가 있어서 항상 "VSync 끄고 60 제한"
        UseFrameLimit();
#else
        // 모니터가 60의 배수(60, 120, 240Hz)면 VSync로 정확히 60 -> 화면 찢어짐 없음
        //   (120Hz에서 vSyncCount = 2 = 화면이 두 번 바뀔 때 한 번 그림 = 60)
        // 아니면(75, 144, 165Hz 등) VSync를 끄고 60으로 제한
        double hz = Screen.currentResolution.refreshRateRatio.value;
        int ratio = Mathf.RoundToInt((float)(hz / TargetFps));
        bool multipleOf60 = ratio >= 1 && ratio <= 4
                            && System.Math.Abs(hz - TargetFps * ratio) < 1.0;

        if (multipleOf60)
        {
            QualitySettings.vSyncCount = ratio;
            Application.targetFrameRate = -1;   // VSync가 정하므로 따로 제한 안 함
        }
        else
        {
            UseFrameLimit();
        }
#endif

        Debug.Log("[FrameRateSetup] 화면 " + TargetFps + "fps / 판정 간격 " +
                  Time.fixedDeltaTime.ToString("0.0000") + "초 / VSync " + QualitySettings.vSyncCount +
                  " / 모니터 " + Screen.currentResolution.refreshRateRatio.value.ToString("0.##") + "Hz");
    }

    static void UseFrameLimit()
    {
        QualitySettings.vSyncCount = 0;          // VSync가 켜져 있으면 targetFrameRate가 무시됨
        Application.targetFrameRate = TargetFps;
    }
}
