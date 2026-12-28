using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 部品の品番（同じ種類の中の仕様違い。docs/DECISIONS.md D-41）。値は市販の汎用部品のよくある値に近い目安で、メーカー名・型番は使わない。
    /// 出典は Data/Catalog/Resources/ImpossibleLabCatalog/part_models.json（ArtSource/data/part_models.py が作る）。
    /// 3D は種類ごとの形を使い回し、variant で見た目を変える（部品キット KIT_&lt;type&gt;_&lt;shape&gt;-&lt;variant&gt;）。
    /// </summary>
    public sealed class PartModelInfo
    {
        public string Id = "", Type = "", LabelJa = "", Shape = "", Variant = "";
        /// <summary>DNA の scale と同じ決まりの大きさ（m）。</summary>
        public Vector3 Size;
        public float MassKg, PriceJpy;
        /// <summary>防水の等級（IPX の数字）。不明は -1。</summary>
        public int Ip = -1;
        public string[] Tags = new string[0];
        /// <summary>品番ごとの出典（確かめた資料がある品番だけ。無ければ空で、値は PartModels.Basis の目安）。</summary>
        public string Source = "";
        public readonly Dictionary<string, float> Specs = new Dictionary<string, float>();

        public float? Spec(string key) => Specs.TryGetValue(key, out var v) ? v : (float?)null;
    }

    public static class PartModels
    {
        public const string ResourcePath = "ImpossibleLabCatalog/part_models";
        public const int MaxIdLength = 40;

        /// <summary>出典の無い品番の値の出し方（part_models.json の basis。読めなければこの文）。</summary>
        public const string DefaultBasis = "品番の大きさ・重さ・仕様・価格は、市販の汎用部品のよくある値に近い目安です。品番ごとの出典はありません。";

        static List<PartModelInfo> _all;
        static Dictionary<string, PartModelInfo> _byId;
        static string _basis;

        /// <summary>出典の無い品番の値の出し方。</summary>
        public static string Basis { get { Load(); return _basis; } }

        /// <summary>品番の値の根拠の 1 文：出典があれば「出典：…」、無ければ Basis。</summary>
        public static string BasisOf(PartModelInfo m) =>
            m == null ? "" : m.Source.Length > 0 ? "出典：" + m.Source : Basis;

        /// <summary>すべての品番（読めなければ空）。</summary>
        public static IReadOnlyList<PartModelInfo> All { get { Load(); return _all; } }

        public static PartModelInfo Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            Load();
            return _byId.TryGetValue(id, out var m) ? m : null;
        }

        public static IEnumerable<PartModelInfo> OfType(string type) => All.Where(m => m.Type == type);

        static void Load()
        {
            if (_all != null) return;
            _all = new List<PartModelInfo>();
            _byId = new Dictionary<string, PartModelInfo>();
            _basis = DefaultBasis;
            var ta = Resources.Load<TextAsset>(ResourcePath);
            if (ta == null) { Debug.LogError("[ImpossibleLab] 品番のデータ（" + ResourcePath + "）が見つかりません"); return; }
            foreach (var m in Parse(ta.text)) { _all.Add(m); _byId[m.Id] = m; }
            _basis = ParseBasis(ta.text);
        }

        /// <summary>ファイルの先頭の basis（無い・空なら DefaultBasis）。</summary>
        public static string ParseBasis(string json)
        {
            var b = (JObject.Parse(json)["basis"] as JValue)?.Value as string;
            return string.IsNullOrWhiteSpace(b) ? DefaultBasis : b.Trim();
        }

        public static List<PartModelInfo> Parse(string json)
        {
            var list = new List<PartModelInfo>();
            var root = JObject.Parse(json);
            foreach (var t in root["models"] as JArray ?? new JArray())
            {
                if (!(t is JObject o)) continue;
                var size = o["size"] as JArray;
                var m = new PartModelInfo
                {
                    Id = (string)o["id"] ?? "", Type = (string)o["type"] ?? "", LabelJa = PlainLabel((string)o["labelJa"] ?? ""),
                    Shape = (string)o["shape"] ?? "", Variant = (string)o["variant"] ?? "",
                    Size = size != null && size.Count == 3 ? new Vector3((float)size[0], (float)size[1], (float)size[2]) : Vector3.one * 0.05f,
                    MassKg = (float?)o["massKg"] ?? 0f, PriceJpy = (float?)o["priceJpy"] ?? 0f, Ip = (int?)o["ip"] ?? -1,
                    Tags = (o["tags"] as JArray)?.Select(x => (string)x).ToArray() ?? new string[0],
                    Source = ((o["source"] as JValue)?.Value as string ?? "").Trim(),
                };
                if (o["specs"] is JObject sp) foreach (var kv in sp) m.Specs[kv.Key] = (float)kv.Value;
                if (m.Id.Length == 0 || LabCatalog.Part(m.Type) == null || LabCatalog.Shape(m.Shape) == null) continue;
                list.Add(m);
            }
            return list;
        }

        /// <summary>品番の名前の（）を外す：最後の（）は空白でつなぎ（スピーカー（直径 28 mm） → スピーカー 直径 28 mm）、途中の（）は消す。</summary>
        public static string PlainLabel(string s)
        {
            int i;
            while ((i = s.IndexOf('（')) >= 0)
            {
                int j = s.IndexOf('）', i);
                if (j < 0) return s;
                s = j == s.Length - 1 ? s.Substring(0, i) + " " + s.Substring(i + 1, j - i - 1) : s.Substring(0, i) + s.Substring(j + 1);
            }
            return s;
        }

        /// <summary>品番の体積（m³）。品番と大きさの違う部品の重さ・仕様を、体積の比で見積もるときに使う。</summary>
        public static float Volume(string shape, Vector3 size)
        {
            float x = Mathf.Abs(size.x), y = Mathf.Abs(size.y), z = Mathf.Abs(size.z);
            switch (shape)
            {
                case "box": return x * y * z;
                case "sphere": return Mathf.PI / 6f * x * y * z;
                case "dome": case "cone": case "ring":
                    FormMesher.Measure(shape, new Vector3(x, y, z), out float solid, out _); return solid;
                default: return Mathf.PI / 4f * x * z * y;
            }
        }

        /// <summary>部品の大きさと品番の大きさの比（体積。0.25〜4 倍に丸める）。</summary>
        public static float SizeRatio(PartSpec p, PartModelInfo m)
        {
            float vm = Volume(m.Shape, m.Size);
            if (vm <= 0f) return 1f;
            return Mathf.Clamp(Volume(p.ShapeOrDefault, p.Scale) / vm, 0.25f, 4f);
        }

        /// <summary>
        /// 品番の仕様で、機能の値の上限を決める（例：光の明るさ ≤ 品番の光束）。対象の部品に品番があるときだけ。
        /// キーは（機能, パラメータ）、値は品番の仕様のキー。取り付けの力・巻き上げる重さなど、品番が無くても上限をかける値は CapacityOf が先に決める。
        /// </summary>
        public static readonly (string behavior, string parameter, string spec)[] SpecLimits =
        {
            ("illuminate", "lumens", "lumens"),
            ("alert", "lightLumens", "lumens"),
            ("alert", "loudnessDb", "db"),
            ("detect", "rangeM", "rangeM"),
            ("detect", "fovDeg", "fovDeg"),
            ("heat", "powerW", "powerW"),
            ("cool", "powerW", "powerW"),
            // 2026-12-01：機能 第1弾の追加
            ("play_audio", "loudnessDb", "db"),
            ("spray_water", "flowLpm", "flowLpm"),
            ("attach", "holdForceN", "forceN"),
            // 2026-12-01：機能 第2弾
            ("humidify", "mistMlH", "mistMlH"),
            // 2026-12-01：機能 第3弾
            ("hoist", "maxLoadKg", "loadKg"),
            ("hoist", "speed", "speedMs"),
            ("convey", "beltSpeed", "speedMs"),
            ("rotate_table", "rpm", "rpm"),
            ("brake_stop", "brakeForceN", "forceN"),
            // 2026-12-25：分野の機能
            ("spring_drive", "turns", "turns"),
            ("assist_motion", "assistForceN", "forceN"), ("assist_motion", "strokeM", "strokeM"),
            ("propel_water", "thrustN", "thrustN"), ("purify_water", "flowLpm", "flowLpm"), ("glide_down", "areaM2", "areaM2"),
            ("heat_cook", "powerW", "powerW"), ("heat_cook", "targetC", "tempC"), ("stir", "rpm", "rpm"),
            ("magnify", "magnify", "magnify"), ("soften_light", "transmission", "transmission"),
            ("protect_circuit", "ratingA", "currentA"), ("store_sort", "slots", "slots"), ("lock_access", "digits", "digits"),
            ("prevent_slip", "friction", "friction"), ("support_lean", "ratedLoadN", "forceN"), ("grow", "waterStoreL", "waterL"),
        };

        /// <summary>部品の能力から出した、機能の値の上限（SERVICE_READINESS 126。D-93）。</summary>
        public struct Capacity
        {
            public float Value;
            /// <summary>上限の出どころ（例：品番「ファン（80 mm）」の最大風量 55 m³/時 ÷ 口の面積）。</summary>
            public string BasisJa;
            /// <summary>上限を決めた部品（ファンを分け合うときは最初の 1 つ）。</summary>
            public PartSpec Part;
            /// <summary>品番の無い部品を、同じ種類の品番の中央値で数えたか。</summary>
            public bool Typical;
        }

        /// <summary>同じ種類の品番の仕様の中央値（上側の値。0 と値の無い品番は除く）。品番の無い部品の能力に使う（CheckModels の取り付けの力・ファンの風量と同じ値）。</summary>
        public static float? TypicalSpec(string type, string spec)
        {
            var v = OfType(type).Select(x => x.Spec(spec) ?? 0f).Where(x => x > 0f).OrderBy(x => x).ToList();
            return v.Count == 0 ? (float?)null : v[v.Count / 2];
        }

        /// <summary>部品の仕様：品番があれば品番の値（その仕様を持たない品番は null）、無ければ同じ種類の品番の中央値。</summary>
        public static float? SpecOrTypical(PartSpec p, string spec, out bool typical)
        {
            typical = p?.ModelInfo == null;
            if (p == null) return null;
            var v = typical ? TypicalSpec(p.Type, spec) : p.ModelInfo.Spec(spec);
            return v.HasValue && v.Value > 0f ? v : null;
        }

        static string Source(PartSpec p, bool typical, string what) =>
            typical ? $"部品「{p.Id}」は品番が無いので、{LabCatalog.Part(p.Type)?.LabelJa ?? p.Type}の品番の中央値の{what}"
                    : $"品番「{p.ModelInfo?.LabelJa}」の{what}";

        static string Num(float v, string f) => v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// 機能の値の、部品の能力からの上限（無ければ null）。風の強さ・風量はファンの最大風量、取り付けの力は取り付け具の力（フックは耐荷重 × 重力）、
        /// 持ち上げる・巻き上げる重さは対象の部品の耐荷重、緩衝材の厚みは部品のいちばん薄い寸法。ここまでは品番が無くても同じ種類の中央値で数える。
        /// ほかの値（光の明るさなど、SpecLimits）は、対象の部品に品番があるときだけ品番の仕様で決める。
        /// </summary>
        public static Capacity? CapacityOf(InventionDna dna, BehaviorSpec b, string parameter)
        {
            if (dna == null || b == null) return null;
            var target = string.IsNullOrEmpty(b.TargetPart) ? null : dna.FindPart(b.TargetPart);
            switch (b.Type + "." + parameter)
            {
                case "blow_air.airSpeed":
                {
                    if (target == null || target.Type != "fan") return null;
                    float q = CheckModels.FanMaxM3h(target), d = BlockParts.FaceDiameter(target);
                    if (q <= 0f) return null;
                    bool typical = target.ModelInfo == null;
                    return new Capacity
                    {
                        Value = q / 3600f / (Mathf.PI * d * d * 0.25f), Part = target, Typical = typical,
                        BasisJa = $"{Source(target, typical, "最大風量")} {Num(q, "0")} m³/時 ÷ 直径 {Num(d * 100f, "0.#")} cm の口の面積",
                    };
                }
                case "vacuum.airflowM3h":
                case "purify_air.airflowM3h":
                {
                    var fans = AirFans(dna, target);
                    if (fans.Count == 0) return null;
                    float q = fans.Sum(CheckModels.FanMaxM3h);
                    if (q <= 0f) return null;
                    bool typical = fans.Any(f => f.ModelInfo == null);
                    string basis = fans.Count == 1 ? $"{Source(fans[0], typical, "最大風量")} {Num(q, "0")} m³/時"
                        : $"ファン {fans.Count} 個の最大風量の合計 {Num(q, "0")} m³/時" + (typical ? "、品番の無いファンは中央値" : "");
                    return new Capacity { Value = q, Part = fans[0], Typical = typical, BasisJa = basis };
                }
                case "attach.holdForceN":
                {
                    if (target == null) return null;
                    if (target.Type == "hook")
                    {
                        var kg = SpecOrTypical(target, "loadKg", out bool th);
                        if (!kg.HasValue) return null;
                        return new Capacity { Value = kg.Value * RealityModel.Gravity, Part = target, Typical = th, BasisJa = $"{Source(target, th, "耐荷重")} {Num(kg.Value, "0.#")} kg × 重力" };
                    }
                    var f = SpecOrTypical(target, "forceN", out bool t);
                    if (!f.HasValue) return null;
                    return new Capacity { Value = f.Value, Part = target, Typical = t, BasisJa = $"{Source(target, t, "力")} {Num(f.Value, "0")} N" };
                }
                case "lift_load.maxLoadKg":
                case "hoist.maxLoadKg":
                {
                    if (target == null) return null;
                    // モーター：直動の品番（押す力のある品番）だけ、押す力 ÷ 重力。回るモーターは、巻く半径が分からないので上限なし
                    if (target.Type == "motor" || target.Type == "air_cylinder" || target.Type == "lead_screw")
                    {
                        if (b.Type == "hoist") return null;
                        var fn = SpecOrTypical(target, "forceN", out bool tm);
                        if (!fn.HasValue) return null;
                        return new Capacity { Value = fn.Value / RealityModel.Gravity, Part = target, Typical = tm, BasisJa = $"{Source(target, tm, "押す力")} {Num(fn.Value, "0")} N ÷ 重力" };
                    }
                    var load = SpecOrTypical(target, "loadKg", out bool tl);
                    if (!load.HasValue) return null;
                    return new Capacity { Value = load.Value, Part = target, Typical = tl, BasisJa = $"{Source(target, tl, "耐荷重")} {Num(load.Value, "0.#")} kg" };
                }
                case "float_on_water.floatVolumeL":
                {
                    // 浮き全部の体積の合計。本体や容器で浮くときは、その外側の体積（2026-12-25）
                    if (target == null) return null;
                    var floats = dna.Parts.Where(p => p.Type == "float" || p.Type == "airbag").ToList();
                    float liters = floats.Sum(p => (SpecOrTypical(p, "volumeL", out _) ?? 0f) * (p.ModelInfo != null ? SizeRatio(p, p.ModelInfo) : 1f));
                    if (floats.Contains(target)) return new Capacity { Value = liters, Part = target, BasisJa = $"浮き {floats.Count} 個の体積の合計 {Num(liters, "0.#")} L" };
                    var s = target.Scale;
                    liters += Mathf.Abs(s.x * s.y * s.z) * 1000f * 0.9f;
                    return new Capacity { Value = liters, Part = target, BasisJa = $"部品「{target.Id}」の外側の体積{(floats.Count > 0 ? "と浮きの合計" : "")} {Num(liters, "0.#")} L" };
                }
                case "impact_cushion.thicknessM":
                {
                    if (target == null) return null;
                    // 着陸脚・ひざ当ては、縮む・つぶれる長さ（2026-12-25）
                    if (target.Type == "landing_leg" || target.Type == "joint_pad")
                    {
                        var st = SpecOrTypical(target, target.Type == "landing_leg" ? "strokeM" : "crushM", out bool ts);
                        if (!st.HasValue) return null;
                        return new Capacity { Value = st.Value, Part = target, Typical = ts, BasisJa = $"{Source(target, ts, target.Type == "landing_leg" ? "縮む長さ" : "つぶれる厚み")} {Num(st.Value * 1000f, "0")} mm" };
                    }
                    var s = target.Scale;
                    float thin = Mathf.Min(Mathf.Abs(s.x), Mathf.Min(Mathf.Abs(s.y), Mathf.Abs(s.z)));
                    if (thin <= 0f) return null;
                    return new Capacity { Value = thin, Part = target, BasisJa = $"部品「{target.Id}」のいちばん薄い寸法 {Num(thin * 1000f, "0")} mm" };
                }
            }
            // 品番の仕様の上限（対象の部品に品番があるときだけ）
            var model = target?.ModelInfo;
            if (model == null) return null;
            foreach (var (behavior, prm, spec) in SpecLimits)
            {
                if (b.Type != behavior || prm != parameter) continue;
                var cap = model.Spec(spec);
                // 仕様が 0（その働きを持たない品番。例：距離を測らない温度センサー）は丸めない
                if (!cap.HasValue || cap.Value <= 0f) return null;
                var pi = LabCatalog.Behavior(b.Type)?.Param(parameter);
                return new Capacity { Value = cap.Value, Part = target, BasisJa = $"品番「{model.LabelJa}」の仕様 {(pi != null ? LabCatalog.FormatValue(pi, cap.Value) : Num(cap.Value, "0.##"))}" };
            }
            return null;
        }

        /// <summary>
        /// 上限を決めている部品を、同じ種類の能力の高い品番に替えたときの上限（低い順。今の上限より 5 % 以上高い品番だけ）。
        /// 値が能力いっぱいのとき、数字だけでなく品番を替える改良案に使う。
        /// </summary>
        public static List<(PartSpec part, PartModelInfo model, float cap)> StrongerModels(InventionDna dna, BehaviorSpec b, string parameter)
        {
            var list = new List<(PartSpec, PartModelInfo, float)>();
            var cap = CapacityOf(dna, b, parameter);
            if (!cap.HasValue || cap.Value.Part == null || parameter == "thicknessM") return list;
            var part = cap.Value.Part;
            foreach (var m in OfType(part.Type))
            {
                if (m.Id == part.Model) continue;
                if (b.Type == "play_audio" && m.Variant == "buzzer") continue; // ブザーとサイレンは声を出せない
                var trial = dna.Clone();
                trial.FindPart(part.Id).Model = m.Id;
                var next = CapacityOf(trial, trial.FindBehavior(b.Type), parameter);
                if (next.HasValue && next.Value.Value > cap.Value.Value * 1.05f) list.Add((part, m, next.Value.Value));
            }
            return list.OrderBy(x => x.Item3).ToList();
        }

        /// <summary>吸い込む・空気をきれいにする機能の風を送るファン：対象がファンならそのファン、ほかの部品なら、風を決めるほかの機能の対象でないファン（CheckModels.FanNeedM3h と同じ分け方）。</summary>
        static List<PartSpec> AirFans(InventionDna dna, PartSpec target)
        {
            if (target != null && target.Type == "fan") return new List<PartSpec> { target };
            var fans = dna.Parts.Where(p => p.Type == "fan").ToList();
            var aimed = new HashSet<string>(dna.Behaviors.Where(x => x.Type == "vacuum" || x.Type == "purify_air" || x.Type == "blow_air")
                .Select(x => x.TargetPart).Where(id => !string.IsNullOrEmpty(id)));
            var free = fans.Where(f => !aimed.Contains(f.Id)).ToList();
            return free.Count > 0 ? free : fans;
        }

        /// <summary>機能の値を、対象の部品の能力までに丸める。丸めたら、どこから出した上限かを警告に残す。</summary>
        public static void ApplySpecLimits(InventionDna dna, ValidationReport report)
        {
            foreach (var b in dna.Behaviors)
            {
                var binfo = LabCatalog.Behavior(b.Type);
                foreach (var parameter in b.Parameters.Keys.ToList())
                {
                    float v = b.Parameters[parameter];
                    var cap = CapacityOf(dna, b, parameter);
                    if (!cap.HasValue || v <= cap.Value.Value * (1f + 1e-4f)) continue;
                    var info = binfo?.Param(parameter);
                    float to = Mathf.Max(info?.Min ?? 0f, cap.Value.Value);
                    b.Parameters[parameter] = to;
                    string shown = info != null ? LabCatalog.FormatValue(info, to) : Num(to, "0.##");
                    string more = cap.Value.Part != null && parameter != "thicknessM" ? "。強くするには、能力の高い品番にする" : "";
                    report?.Warnings.Add($"{info?.LabelJa ?? parameter}を、部品の能力の上限 {shown} までにしました{more}");
                }
            }
        }

        /// <summary>
        /// 部品の能力いっぱいで動かしている値の説明（実験の結果の前提に出す。値が AI や利用者の決めた数でなく、部品の上限で決まったことを示す）。
        /// behaviors を渡したら、その機能だけ。
        /// </summary>
        public static List<string> FullCapacityNotes(InventionDna dna, ICollection<string> behaviors = null)
        {
            var notes = new List<string>();
            if (dna == null) return notes;
            foreach (var b in dna.Behaviors)
            {
                if (behaviors != null && !behaviors.Contains(b.Type)) continue;
                var binfo = LabCatalog.Behavior(b.Type);
                foreach (var kv in b.Parameters)
                {
                    var cap = CapacityOf(dna, b, kv.Key);
                    if (!cap.HasValue || kv.Value < cap.Value.Value * 0.999f) continue;
                    var info = binfo?.Param(kv.Key);
                    string shown = info != null ? LabCatalog.FormatValue(info, kv.Value) : Num(kv.Value, "0.##");
                    bool fan = b.Type == "blow_air" || b.Type == "vacuum" || b.Type == "purify_air";
                    notes.Add($"{info?.LabelJa ?? kv.Key} {shown} は、部品の能力の上限：{cap.Value.BasisJa}" + (fan ? "。ファンは最大の回転で、音と電力もその回転で数えた" : ""));
                }
            }
            return notes;
        }

        /// <summary>プロキシ用の書き出し（AI に渡す候補の選び出しと、品番の確認に使う）。</summary>
        public static JArray ToProxyJson() => new JArray(All.Select(m =>
        {
            var o = new JObject
            {
                ["id"] = m.Id, ["type"] = m.Type, ["labelJa"] = m.LabelJa, ["shape"] = m.Shape,
                ["size"] = new JArray(m.Size.x, m.Size.y, m.Size.z), ["massKg"] = m.MassKg, ["priceJpy"] = m.PriceJpy, ["ip"] = m.Ip,
                ["tags"] = new JArray(m.Tags),
            };
            var sp = new JObject();
            foreach (var kv in m.Specs) sp[kv.Key] = kv.Value;
            o["specs"] = sp;
            return o;
        }));
    }
}
