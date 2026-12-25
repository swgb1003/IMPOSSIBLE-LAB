using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 研究室での試用（仕様 28.6）：実験と同じ MotionInterpreter を固定刻み（0.02 秒）で動かし、関節の値を試作品に反映する。
    /// センサー値は研究室内の簡易な値：対象までの距離＝プレイヤー（カメラ）までの水平距離、明るさ・気温は研究室の決まった値。
    /// 起動（試用）している間だけ動く。止めると関節を初期値に戻す。
    /// </summary>
    public sealed class ProgramRunner : MonoBehaviour, IInventionBehavior
    {
        public string BehaviorType => "program";
        InventionView _view;
        MotionInterpreter _it;
        LabSensors _sensors;
        float _acc;
        int _shownEvents;
        public bool Running { get; private set; }
        public MotionInterpreter Interpreter => _it;
        /// <summary>試用中に新しく起きた発火の説明（LabApp が通知に出す）。</summary>
        public event System.Action<ProgramEvent> Fired;
        /// <summary>検証用：カメラの代わりに使う「対象」の位置（null ならメインカメラ）。</summary>
        public Transform TargetOverride;
        /// <summary>座ったまま試用するための人型モデル。あればカメラ（あなた）と近い方を対象にする。</summary>
        public Transform ExtraTarget;

        /// <summary>あなた（カメラ）を対象として数える距離（m）。試用で目の前に置いたとき、もう反応する距離の中にいるなら、そこからさらに近づくまで数えない。</summary>
        [System.NonSerialized] public float CameraCountsWithin = float.MaxValue;

        /// <summary>試作品からあなた（カメラ）までの水平距離。カメラが無ければ float.MaxValue。</summary>
        public float CameraDistance()
        {
            var cam = Camera.main != null ? Camera.main.transform : null;
            var from = _view != null ? _view.transform.position : transform.position;
            return cam == null ? float.MaxValue : new Vector2(cam.position.x - from.x, cam.position.z - from.z).magnitude;
        }

        /// <summary>試作品から対象（あなた・人型モデルの近い方）までの水平距離。対象がなければ null。</summary>
        public float? TargetDistance()
        {
            var from = _view != null ? _view.transform.position : transform.position;
            float best = float.MaxValue;
            var cam = TargetOverride != null ? TargetOverride : (Camera.main != null ? Camera.main.transform : null);
            foreach (var t in new[] { cam, ExtraTarget })
            {
                if (t == null) continue;
                float d = new Vector2(t.position.x - from.x, t.position.z - from.z).magnitude;
                if (t == cam && TargetOverride == null && d >= CameraCountsWithin) continue;
                best = Mathf.Min(best, d);
            }
            return best == float.MaxValue ? (float?)null : best;
        }

        public void Configure(BehaviorSpec spec, InventionView view)
        {
            _view = view;
            _glows.Clear(); // 別の発明・作り直した試作品では探し直す
        }

        public void Activate()
        {
            if (_view == null || _view.Dna?.Program == null) return;
            _it = new MotionInterpreter(_view.Dna);
            _sensors = new LabSensors { Runner = this };
            _acc = 0f; _shownEvents = 0;
            Running = true;
        }

        public void Deactivate()
        {
            Running = false;
            _view?.ResetJoints();
            ShowBehaviors(null);
        }

        readonly Dictionary<string, List<Renderer>> _glows = new Dictionary<string, List<Renderer>>();

        /// <summary>機能のオン・オフ（照明など）を、その部品の光る飾りの表示で見せる。null なら全部オン（初期状態）に戻す。</summary>
        void ShowBehaviors(Dictionary<string, bool> on)
        {
            if (_view?.Dna == null) return;
            foreach (var b in _view.Dna.Behaviors)
            {
                if (string.IsNullOrEmpty(b.TargetPart) || !_view.Parts.TryGetValue(b.TargetPart, out var part)) continue;
                bool show = on == null || !on.TryGetValue(b.Type, out var v) || v;
                // 部品の光る飾りは組み立てたあと変わらないので、最初の1回だけ探して覚えておく（毎フレーム探すと割り当てが出る）
                if (!_glows.TryGetValue(b.TargetPart, out var glows))
                {
                    glows = new List<Renderer>();
                    foreach (var r in part.GetComponentsInChildren<Renderer>(true))
                        if (r.gameObject != part.gameObject && (r.name == "ACC" || r.name == "LensGlow")) glows.Add(r);
                    _glows[b.TargetPart] = glows;
                }
                foreach (var r in glows) if (r != null && r.enabled != show) r.enabled = show;
            }
        }

        // ---- S03 の「動かしてみる」：条件に関係なく1つのルールを起動し、終わったら初期値に戻す ----
        MotionInterpreter _preview;
        float _previewHold;
        public bool Previewing => _preview != null;

        public bool Preview(string ruleId)
        {
            if (Running || _view?.Dna?.Program == null) return false;
            _preview = new MotionInterpreter(_view.Dna);
            if (!_preview.ForceStart(ruleId)) { _preview = null; return false; }
            _acc = 0f; _previewHold = 0.6f;
            return true;
        }

        sealed class NoSensors : IProgramSensors { public bool TryGet(string s, out float v) { v = 0f; return false; } }
        static readonly NoSensors None = new NoSensors();

        void UpdatePreview()
        {
            _acc += Mathf.Min(Time.deltaTime, 0.1f);
            while (_acc >= MotionInterpreter.Step) { _acc -= MotionInterpreter.Step; _preview.Tick(None); }
            foreach (var kv in _preview.JointValues) _view.SetJoint(kv.Key, kv.Value);
            bool done = !_preview.Program_AnyRunning() && _preview.JointValues.Keys.All(k => _preview.JointAtTarget(k));
            if (done && (_previewHold -= Time.deltaTime) <= 0f) { _preview = null; _view.ResetJoints(); }
        }

        void Update()
        {
            if (_preview != null && !Running) { UpdatePreview(); return; }
            if (!Running || _it == null) return;
            _acc += Mathf.Min(Time.deltaTime, 0.1f); // 引っかかったときに一気に進めない
            while (_acc >= MotionInterpreter.Step && !_it.Stopped)
            {
                _acc -= MotionInterpreter.Step;
                _it.Tick(_sensors);
            }
            foreach (var kv in _it.JointValues) _view.SetJoint(kv.Key, kv.Value);
            ShowBehaviors(_it.BehaviorOn);
            for (; _shownEvents < _it.Events.Count; _shownEvents++)
            {
                var e = _it.Events[_shownEvents];
                if (e.Kind == "start" || e.Kind == "stopped") Fired?.Invoke(e);
            }
            // 試用は止めるまで続くので、知らせ終わった古い記録は捨てる（長く試用してもメモリが増え続けないように）
            if (_shownEvents > MaxKeptEvents)
            {
                _it.Events.RemoveRange(0, _shownEvents);
                _shownEvents = 0;
            }
            if (_it.Stopped) Running = false;
        }

        const int MaxKeptEvents = 400;

        /// <summary>研究室内の簡易なセンサー。</summary>
        sealed class LabSensors : IProgramSensors
        {
            public ProgramRunner Runner;

            public bool TryGet(string sensor, out float value)
            {
                var dna = Runner._view.Dna;
                switch (sensor)
                {
                    case "target_distance":
                    case "target_detected":
                    {
                        var dist = Runner.TargetDistance();
                        if (dist == null) { value = 0; return false; }
                        float d = dist.Value;
                        if (sensor == "target_distance") { value = d; return true; }
                        value = d <= dna.GetParameter("detect", "rangeM", 0f) ? 1f : 0f; return true;
                    }
                    case "ambient_light": value = 500f; return true;   // 研究室の照明（屋内のおよその明るさ）
                    case "temperature": value = 22f; return true;
                    case "rain": value = 0f; return true;
                    case "user_moving": value = 0f; return true;
                    case "holding": value = 0f; return true;
                    case "battery_percent": value = 100f; return true;
                    default: value = 0f; return false;
                }
            }
        }
    }
}
