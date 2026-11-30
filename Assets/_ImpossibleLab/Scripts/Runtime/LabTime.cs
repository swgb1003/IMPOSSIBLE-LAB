using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 演出（暗転・計器の明滅・輪の中の試作品の回転）に使う時間。ふだんは実時間（一時停止や Time.timeScale の影響を受けない）。
    /// 発表用の録画（DemoRecorder）では 1 コマ = 1/30 秒のゲームの時間にそろえ、動画の中で速さがむらにならないようにする。
    /// </summary>
    public static class LabTime
    {
        public static bool Recording;
        public static float Delta => Recording ? Time.deltaTime : Time.unscaledDeltaTime;
        public static float Now => Recording ? Time.time : Time.unscaledTime;
    }
}
