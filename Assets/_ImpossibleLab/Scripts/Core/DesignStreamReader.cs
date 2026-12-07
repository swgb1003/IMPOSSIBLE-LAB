using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 設計を部品ごとに受け取る（POST /v1/design/stream、2026-12-07。SERVICE_READINESS 105）。プロキシは 1 行 1 件の JSON を送る：
    /// head（名前・取り付け位置）→ part（書き終わった部品）を順に → done（/v1/design と同じ答え）か error。
    /// 部品は設計中の画面に形を見せるためだけに使い、設計そのものは done の答えを今までどおり検証して使う。
    /// </summary>
    public sealed class DesignStreamReader
    {
        readonly StringBuilder _pending = new StringBuilder();
        readonly List<PartSpec> _parts = new List<PartSpec>();
        string _name = "", _mount = "fixed";

        /// <summary>届いた部品の数。</summary>
        public int PartCount => _parts.Count;
        /// <summary>最後の答え（/v1/design と同じ形の JSON）。届いていなければ null。</summary>
        public string DoneBody { get; private set; }
        /// <summary>失敗の答え（{"status":"error",...} の JSON）と HTTP の状態。届いていなければ null。</summary>
        public string ErrorBody { get; private set; }
        public long ErrorStatus { get; private set; }
        public bool Finished => DoneBody != null || ErrorBody != null;

        /// <summary>届いた文字を足す。形が増えた（名前か部品が届いた）なら true。</summary>
        public bool Push(string text)
        {
            if (string.IsNullOrEmpty(text) || Finished) return false;
            _pending.Append(text);
            bool changed = false;
            while (true)
            {
                string all = _pending.ToString();
                int nl = all.IndexOf('\n');
                if (nl < 0) break;
                _pending.Remove(0, nl + 1);
                changed |= ReadLine(all.Substring(0, nl));
                if (Finished) break;
            }
            return changed;
        }

        /// <summary>届いた途中で通信が終わったとき、最後の行（改行なし）を読む。</summary>
        public bool Flush()
        {
            if (_pending.Length == 0 || Finished) return false;
            string rest = _pending.ToString();
            _pending.Clear();
            return ReadLine(rest);
        }

        bool ReadLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return false;
            JObject o;
            try { o = JObject.Parse(line); }
            catch (JsonException) { return false; }
            switch (o.Value<string>("event"))
            {
                case "head":
                    _name = Clip(o.Value<string>("name"), 40);
                    string mount = o.Value<string>("mount");
                    if (LabCatalog.Mount(mount) != null) _mount = mount;
                    return true;
                case "part":
                    var p = ReadPart(o["part"] as JObject);
                    if (p == null || _parts.Count >= InventionConstraints.HardMaxParts) return false;
                    _parts.Add(p);
                    return true;
                case "done":
                    o.Remove("event");
                    DoneBody = o.ToString(Formatting.None);
                    return false;
                case "error":
                    ErrorStatus = o.Value<long?>("status") ?? 502;
                    ErrorBody = new JObject { ["status"] = "error", ["code"] = o.Value<string>("code") ?? "", ["message"] = o.Value<string>("message") ?? "" }.ToString(Formatting.None);
                    return false;
                default: return false;
            }
        }

        /// <summary>部品 1 つ（知らない種類・座標の足りない部品は null）。</summary>
        static PartSpec ReadPart(JObject j)
        {
            if (j == null) return null;
            string type = j.Value<string>("type");
            if (LabCatalog.Part(type) == null) return null;
            Vector3? V(string key)
            {
                if (!(j[key] is JArray a) || a.Count < 3) return null;
                var v = new float[3];
                for (int i = 0; i < 3; i++)
                {
                    if (a[i].Type != JTokenType.Float && a[i].Type != JTokenType.Integer) return null;
                    v[i] = a[i].Value<float>();
                    if (float.IsNaN(v[i]) || float.IsInfinity(v[i]) || Mathf.Abs(v[i]) > 100f) return null;
                }
                return new Vector3(v[0], v[1], v[2]);
            }
            var pos = V("position"); var scale = V("scale");
            if (pos == null || scale == null) return null;
            string id = j.Value<string>("id");
            string shape = j.Value<string>("shape"), material = j.Value<string>("material"), model = j.Value<string>("model");
            return new PartSpec
            {
                Id = DnaJson.IsSafeId(id) ? id : "part",
                Type = type,
                Position = pos.Value,
                Scale = new Vector3(Mathf.Max(0.005f, Mathf.Abs(scale.Value.x)), Mathf.Max(0.005f, Mathf.Abs(scale.Value.y)), Mathf.Max(0.005f, Mathf.Abs(scale.Value.z))),
                Shape = LabCatalog.Shape(shape) != null ? shape : "",
                Material = LabCatalog.Material(material) != null ? material : "",
                Model = PartModels.Find(model) != null ? model : "",
            };
        }

        /// <summary>届いた部品で作った形（設計中の画面に見せるだけ。検証はしない）。部品が無ければ null。</summary>
        public InventionDna Preview()
        {
            if (_parts.Count == 0) return null;
            var dna = new InventionDna { Id = "streaming", Name = string.IsNullOrEmpty(_name) ? "設計中" : _name, Mount = _mount };
            foreach (var p in _parts) dna.Parts.Add(p.Clone());
            return dna;
        }

        static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n);
    }
}
