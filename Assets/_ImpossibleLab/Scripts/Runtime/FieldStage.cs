using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 分野の実験 15 種類（2026-12-25、docs/parts_200_plan.md）の舞台：発明・人・道具の置き場所と、人と発明で合わせる時間割。
    /// 見せ方だけを決める。計測は始めに計算済みで、ここの値は結果に入らない。
    /// 位置は実験場の座標（見る人は −z 側にいて +z を見る。+x が右）。
    /// </summary>
    public static class FieldStage
    {
        /// <summary>作業台の上の面の高さと大きさ（KIT_prop_table と同じ）。</summary>
        public const float TableTop = 0.75f, TableW = 1.2f, TableD = 0.7f;
        /// <summary>水槽（KIT_prop_basin と同じ）：長さ・高さ・奥行き、真ん中の z、水面の高さ、底の面の高さ。</summary>
        public const float BasinL = 3.4f, BasinH = 0.4f, BasinD = 1.4f, BasinZ = 0.75f, WaterY = 0.3f, BasinFloor = 0.042f;

        public struct Spot
        {
            /// <summary>この実験の舞台を使うか（分野の実験だけ true）。</summary>
            public bool On;
            /// <summary>発明の真下の床の点、発明の向き（前がこの向きを向く）、発明の底を載せる高さ。</summary>
            public Vector3 At;
            public float Yaw, BaseY;
            /// <summary>作業台を使うか。発明を台の上に置くか。</summary>
            public bool Table, OnTable;
            /// <summary>床・台に置く発明か（false は身に付ける・手に持つ・空から降りる・水に浮かべる）。</summary>
            public bool Placed;
            /// <summary>舞台の座標（x 右・z 前）をこの実験場の座標へ。</summary>
            public Vector3 P(float x, float y, float z) => new Vector3(At.x, 0f, At.z) + Rot * new Vector3(x, 0f, z) + Vector3.up * y;
            public Quaternion Rot => Quaternion.Euler(0f, Yaw, 0f);
            public Vector3 Front => Rot * Vector3.forward;
            public Vector3 Side => Rot * Vector3.right;
        }

        /// <summary>置き場所を決める。size は発明の見た目の大きさ（回す前）。</summary>
        public static Spot Of(string scenario, string mount, Vector3 size, ExperimentPlan plan)
        {
            var s = new Spot { On = FieldCatalog.Is(scenario) };
            if (!s.On) return s;
            bool placed = mount == "ground" || mount == "fixed";
            bool small = size.y <= 0.56f && Mathf.Max(size.x, size.z) <= 0.95f;
            if (scenario == FieldCatalog.AirDescent) return s;
            if (scenario == FieldCatalog.WaterSurface) { s.At = new Vector3(0f, 0f, BasinZ); s.Yaw = 90f; return s; }
            if (!placed)
            {
                // 手に持つ・身に付ける発明：人（向き 155°）の前に台を置き、台の前を人へ向ける
                const float yaw = 155f;
                s.Yaw = yaw + 180f;
                s.At = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.66f);
                s.Table = scenario == FieldCatalog.WaterClean || scenario == FieldCatalog.CookFood || scenario == FieldCatalog.ElectricCheck;
                return s;
            }
            s.Placed = true; s.Yaw = 30f; s.At = new Vector3(-0.25f, 0f, 0.35f);
            switch (scenario)
            {
                case FieldCatalog.RepeatMotion: case FieldCatalog.CookFood: case FieldCatalog.ReadText: case FieldCatalog.PlaySound:
                    s.OnTable = small; break;
                case FieldCatalog.ElectricCheck:
                    // 床に置く大きい発明では、横の台に電流計だけを載せる
                    s.OnTable = small; s.Table = true;
                    if (!small) s.At = new Vector3(-0.6f, 0f, 0.4f);
                    break;
                case FieldCatalog.WaterClean:
                    s.OnTable = small; s.Table = true;
                    if (!small) s.At = new Vector3(-0.6f, 0f, 0.4f);
                    break;
                case FieldCatalog.WashDry: s.OnTable = small && size.y < 0.4f; s.At = new Vector3(-0.3f, 0f, 0.4f); break;
                case FieldCatalog.PutTake:
                    s.BaseY = plan != null ? Mathf.Clamp(plan.Get("shelf_use", "shelfM"), 0f, 2.2f) : 1f; return s;
                case FieldCatalog.WindSite: s.At = new Vector3(0.6f, 0f, 0.5f); s.Yaw = -90f; return s;     // 前（羽根）を左の送風機へ
                case FieldCatalog.SoundBlock: s.At = new Vector3(-0.1f, 0f, 0.5f); s.Yaw = size.z <= size.x ? -90f : 0f; return s; // 薄い向きを左のスピーカーへ
                case FieldCatalog.AwayCare: s.At = new Vector3(-0.4f, 0f, 0.4f); return s;
                case FieldCatalog.BodyMove: s.At = new Vector3(-0.55f, 0f, 0.28f); return s;
            }
            if (s.OnTable) { s.Table = true; s.BaseY = TableTop; }
            return s;
        }

        /// <summary>作業台の真ん中（舞台の x）。発明を床に置くときは、台は発明の右に置く。</summary>
        public static float TableX(Spot s, Vector3 size) => s.OnTable || !s.Placed ? 0f : size.x * 0.5f + TableW * 0.5f + 0.12f;

        // ---------------- 人と発明で合わせる時間割（秒） ----------------

        public static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        /// <summary>a→b で 0 から 1 へ、c→d で 1 から 0 へ。</summary>
        public static float Pulse(float t, float a, float b, float c, float d) => Ease(a, b, t) * (1f - Ease(c, d, t));

        /// <summary>くり返し動かす：始めの 2.6 秒でクランクを回し、そのあと開け閉めをくり返す。開き具合（0〜1）と、開けている途中か。</summary>
        public const float WindUpSec = 2.6f;
        public static float RepeatOpen(float t, float closeSec, bool soft, out bool opening)
        {
            float close = soft ? Mathf.Clamp(closeSec, 0.4f, 3.5f) : 0.22f, period = 0.8f + 0.5f + close + 0.7f;
            opening = false;
            if (t < WindUpSec) return 0f;
            float u = Mathf.Repeat(t - WindUpSec, period);
            if (u < 0.8f) { opening = true; return Ease(0f, 0.8f, u); }
            if (u < 1.3f) return 1f;
            float k = Mathf.Clamp01((u - 1.3f) / close);
            return soft ? 1f - k : 1f - k * k;         // ゆっくり閉まる物は一定の速さ、ほかは勢いがついて閉まる
        }

        /// <summary>しまう・取り出す：1 回目で物を取り出し、2 回目で元へ戻す。</summary>
        public static float TakeOpen(float t) => Pulse(t, 1.0f, 1.7f, 4.0f, 4.7f) + Pulse(t, 5.8f, 6.5f, 8.4f, 9.1f);
        public const float TakeAt = 2.6f, ReturnAt = 7.5f;

        /// <summary>電気の実験で非常停止を押す時刻。</summary>
        public const float StopAt = 6f;

        /// <summary>洗って乾かす：i 番目の洗濯物を干す時刻。</summary>
        public static float ShirtAt(int i, bool wash) => wash ? 3.2f + i * 1.1f : 0.9f + i * 1.1f;

        /// <summary>留守：人が出て行き、終わりに戻る。</summary>
        public const float LeaveAt = 1.2f, BackAt = 7.4f;

        /// <summary>鳴らす・遊ぶ：1 打の長さ（秒）。速すぎる曲は、見える速さにそろえる。</summary>
        public static float BeatSec(ExperimentPlan plan) => Mathf.Clamp(60f / Mathf.Max(1f, plan != null ? plan.Get("play", "bpm") : 120f), 0.32f, 1f);
        static readonly int[] Tune = { 0, 1, 2, 3, 2, 1, 0, 2, 4, 5, 6, 7, 6, 5, 4, 2 };
        public static int Note(int beat) => Tune[((beat % Tune.Length) + Tune.Length) % Tune.Length];
    }
}
