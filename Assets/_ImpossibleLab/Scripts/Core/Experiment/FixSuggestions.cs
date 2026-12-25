using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>失敗したときの改良の案（1 件）。</summary>
    public sealed class FixSuggestion
    {
        /// <summary>何を変えるか（短く。例：車輪を直径 46 cm にする）。</summary>
        public string Title = "";
        /// <summary>計算し直した結果（例：段差を越えられたか 0 → 1）。</summary>
        public string Detail = "";
        public string Metric;
        public RevisionProposal Proposal;
        /// <summary>案を当てた設計で同じ実験を計算し直した結果、すべての合格条件を満たす。</summary>
        public bool PassesAll;
    }

    /// <summary>
    /// 実験に失敗したときの改良の案（2026-11-27、D-53）。満たさなかった合格条件ごとに、部品の大きさ・位置・素材・品番、機能の値を変える案を作り、
    /// 案を当てた設計で同じ実験計画を計算し直して、その条件を満たすものだけを返す（AI を使わない。PC がなくても使える）。
    /// </summary>
    public static partial class FixSuggestions
    {
        public const int MaxShown = 2;
        static CultureInfo Ci => CultureInfo.InvariantCulture;
        static string Cm(float m) => (m * 100f).ToString(m * 100f < 10f ? "0.#" : "0", Ci);
        static string Name(PartSpec p) => p.ModelInfo?.LabelJa ?? TypeName(p.Type);
        static string TypeName(string type) => LabCatalog.Part(type)?.LabelJa ?? type;

        public static List<FixSuggestion> For(InventionDna dna, RainExperimentResult r, int max = MaxShown)
        {
            var list = new List<FixSuggestion>();
            if (dna == null || r == null || !r.IsScenarioLab || r.Passed != false) return list;
            var plan = ResultCriteria.PlanOf(r);
            if (plan == null) return list;
            var failed = ResultCriteria.Evaluate(r).Where(c => c.Measured && !c.Passed).Select(c => c.Metric).ToList();
            foreach (var metric in failed)
            {
                foreach (var (title, proposal) in Candidates(dna, r, plan, metric))
                {
                    if (list.Count >= max) return list;
                    var s = Check(dna, r, plan, metric, title, proposal);
                    if (s != null && !list.Any(x => x.Title == s.Title)) list.Add(s);
                }
            }
            // すべての条件を満たす案を先に
            return list.OrderByDescending(x => x.PassesAll).ToList();
        }

        /// <summary>案を当てて同じ実験を計算し直し、その条件を満たせば案にする。</summary>
        static FixSuggestion Check(InventionDna dna, RainExperimentResult before, ExperimentPlan plan, string metric, string title, RevisionProposal proposal)
        {
            if (proposal == null || proposal.Operations.Count == 0) return null;
            var applied = RevisionEngine.Apply(dna, proposal);
            if (!applied.Success) return null;
            RainExperimentResult after;
            try { after = ScenarioRunner.RunPlan(applied.NewDna, PlanEditor.Clone(plan)).Result; }
            catch (ArgumentException) { return null; }
            var crit = ResultCriteria.Evaluate(after).FirstOrDefault(c => c.Metric == metric);
            if (crit == null || !crit.Measured || !crit.Passed) return null;
            var info = ExperimentCatalog.Metric(metric);
            string Fmt(RainExperimentResult x) { var m = x.Metric(metric); return m == null ? "—" : m.Value.ToString(info?.Format ?? "0.##", Ci) + (info?.Unit ?? "").TrimEnd(); }
            string label = System.Text.RegularExpressions.Regex.Replace(info?.LabelJa ?? metric, "（[^）]*）", "");
            proposal.Summary = title;
            return new FixSuggestion
            {
                Title = title, Metric = metric, Proposal = proposal, PassesAll = after.Passed == true,
                Detail = $"{label} {Fmt(before)} → {Fmt(after)}、" + (after.Passed == true ? "計算では合格" : "ほかの条件はまだ届かない"),
            };
        }

        static RevisionOperation Update(PartSpec p, Vector3? scale = null, Vector3? pos = null, string material = null, string model = null) =>
            new RevisionOperation { Op = RevisionOps.UpdatePart, PartId = p.Id, Scale = scale, Position = pos, Material = material, Model = model };

        static RevisionOperation Param(string behavior, string key, float v) =>
            new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = behavior, Parameter = key, Value = v };

        static RevisionOperation Add(InventionDna dna, string idBase, string type, Vector3 pos, Vector3 scale, string shape = "box", string material = null)
        {
            string id = idBase; int n = 2;
            while (dna.FindPart(id) != null) id = idBase + "-" + n++;
            return new RevisionOperation { Op = RevisionOps.AddPart, Part = new PartSpec { Id = id, Type = type, Position = pos, Scale = scale, Shape = shape, Material = material ?? "" } };
        }

        static RevisionProposal P(params RevisionOperation[] ops)
        {
            var p = new RevisionProposal { Source = "fix" };
            p.Operations.AddRange(ops.Where(o => o != null).Take(RevisionEngine.MaxOperations));
            return p;
        }

        /// <summary>満たさなかった条件ごとの案の候補（試す順）。</summary>
        static IEnumerable<(string, RevisionProposal)> Candidates(InventionDna dna, RainExperimentResult r, ExperimentPlan plan, string metric)
        {
            switch (metric)
            {
                case "stepCleared": return Step(dna, plan);
                case "walkLoadRatio": return Lighter(dna);
                // 首の負担は、重心を頭の中心へ寄せるか、軽くする（左右前後に対称な形は、寄せても変わらない。2026-12-07）
                case "neckMomentNm": return Center(dna).Concat(Lighter(dna));
                case "viewBlockedRatio": return ClearView(dna);
                case "wetPartCount": return Waterproof(dna, plan);
                case "surfaceTempC": case "burnMarginC": return Cooler(dna);
                case "standTipDeg": return Wider(dna);
                case "keepRatio": return Insulate(dna);
                case "holdRatio": return MoreHold(dna);
                case "windRatio": return MoreHold(dna, wind: true);
                case "squeezeRatio": return Gentler(dna, plan);
                case "visibleMarginM": return Visible(dna);
                case "operatingNoiseDb": return Quieter(dna);
                case "alertHeardM": return Louder(dna, plan);
                case "climbedRatio": return Steeper(dna, plan);
                case "chargeDays": return BiggerBattery(dna, plan);
                case "detectionRate": return Stronger(dna, "detect", ("rangeM", 1.5f), ("fovDeg", 1.5f));
                case "shadeRatio": return Stronger(dna, "sun_shade", ("radius", 1.3f), ("opacity", 1.2f));
                case "peakImpactG": return dna.FindBehavior("inflate") != null
                        ? Toward(dna, "inflate", "pressureKPa", now => new[] { now * 1.5f, now * 2f, now * 3f, now * 0.7f, now * 0.5f }).Concat(Toward(dna, "inflate", "inflateSec", now => new[] { now * 0.5f, 0f }))
                        : Stronger(dna, "impact_cushion", ("thicknessM", 2f));
                // 2026-12-01：機能 第1弾の追加
                // 届かなければ圧力を上げ、飛び越すなら下げる（どちらも計算し直して花壇にかかる値だけが残る）
                case "gardenCoverRatio": return Toward(dna, "spray_water", "pressureKPa", now => new[] { now * 2f, now * 4f, now * 8f, now * 0.5f, now * 0.25f, 150f })
                        .Concat(Stronger(dna, "spray_water", ("sprayDeg", 1.5f)));
                case "breezeAtTargetMs": return Stronger(dna, "blow_air", ("airSpeed", 1.8f)).Concat(StrongerFan(dna, "blow_air", "airSpeed"));
                case "readMarginM": return Stronger(dna, "show_display", ("charHeightMm", 2f), ("brightnessNits", 3f));
                case "openWaitSec": return Stronger(dna, "open_close", ("triggerM", 2f)).Concat(Toward(dna, "open_close", "openSec", now => new[] { now * 0.5f, now * 0.25f, 0f }));
                case "voiceClearM": return Stronger(dna, "play_audio", ("loudnessDb", 1.15f));
                case "phoneMarginDb": return Toward(dna, "notify_phone", "txPowerDbm", now => new[] { now + 6f, now + 12f, 20f });
                case "turnRate": return Stronger(dna, "navigate", ("noticeM", 1.8f), ("vibrationG", 2f));
                // 2026-12-01：機能 第2弾
                case "pickedRatio": return Stronger(dna, "vacuum", ("airflowM3h", 1.6f), ("sweepSpeed", 1.5f)).Concat(StrongerFan(dna, "vacuum", "airflowM3h")).Concat(AddBrush(dna));
                case "stainLeft": return Stronger(dna, "scrub", ("pressN", 2f), ("sweepSpeed", 1.5f));
                case "airChangesH": return Stronger(dna, "purify_air", ("airflowM3h", 1.6f)).Concat(StrongerFan(dna, "purify_air", "airflowM3h"))
                        .Concat(BetterModel(dna, "purify_air", "efficiency", true)).Concat(BetterFilterFullAir(dna));
                case "humidityPct": return Stronger(dna, "humidify", ("mistMlH", 1.6f));
                case "doseCvPct": return BetterModel(dna, "dispense", "cvPct", false)
                        .Concat(Toward(dna, "dispense", "portionG", now => new[] { Mathf.Max(now, BlockCoefficients.V("dispenseGrainG")) }));
                case "massageKPa": return Stronger(dna, "massage", ("pressN", 1.5f)).Concat(BallSize(dna, 0.7f));
                case "painRatio":
                {
                    // 痛みの目安の 9 割になる押す力を先に試す（当たる強さは押す力に比例する）
                    float pr = Mathf.Max(1f, r.Metric("painRatio")?.Value ?? 1f);
                    return Toward(dna, "massage", "pressN", now => new[] { now / pr * 0.9f, now * 0.7f, now * 0.5f }).Concat(BallSize(dna, 1.4f));
                }
                case "massageMin": return Toward(dna, "massage", "minutes", now => new[] { BlockCoefficients.V("massageMaxMin") });
                case "seatLoadRatio": return StrongerSeat(dna);
                case "backTipRatio": return Wider(dna);
                // 2026-12-01：機能 第3弾
                case "ropeSafetyRatio": return StrongerRope(dna);
                case "conveyRatio": return Stronger(dna, "convey", ("beltSpeed", 1.5f)).Concat(Toward(dna, "convey", "inclineDeg", now => new[] { 0f }));
                case "beltLoadRatio": return BetterModel(dna, "convey", "loadKg", true);
                case "spinLoadRatio": return BetterModel(dna, "rotate_table", "loadKg", true);
                case "slideMargin":
                {
                    // 滑らない余裕は回る速さの二乗に比例して下がる：余裕が 1.1 になる速さを先に試す
                    float sm = Mathf.Max(1e-3f, r.Metric("slideMargin")?.Value ?? 1f);
                    return Toward(dna, "rotate_table", "rpm", now => new[] { now * Mathf.Sqrt(sm / 1.1f), now * 0.5f, now * 0.25f });
                }
                case "inflateMarginSec": return Toward(dna, "inflate", "inflateSec", now => new[] { now * 0.5f, now * 0.25f, 0f })
                        .Concat(BetterModel(dna, "inflate", "inflateSec", false));
                case "selfPowerRatio": return Stronger(dna, "generate_power", ("useMinutes", 2f));
                case "bagFitRatio": return FoldSmaller(dna);
                case "deploySec": return Toward(dna, "fold", "openSec", now => new[] { now * 0.5f, 0f }).Concat(BetterModel(dna, "fold", "autoOpen", true));
                case "slopeHoldRatio": return Stronger(dna, "brake_stop", ("brakeForceN", 2f));
                default: return Field(dna, r, plan, metric); // 2026-12-25：分野の実験
            }
        }

        // ---------- 段差：車輪を大きくする・車輪を下げて底を高くする ----------
        static IEnumerable<(string, RevisionProposal)> Step(InventionDna dna, ExperimentPlan plan)
        {
            float h = plan.Get("step", "heightM");
            var wheels = dna.Parts.Where(p => (p.Type == "wheel" || p.Type == "caster") && p.Joint == null).ToList();
            if (wheels.Count == 0 || wheels.Count > RevisionEngine.MaxOperations) yield break;
            float mu = BlockCoefficients.V("wheelStepFriction");
            float k = 1f - 1f / Mathf.Sqrt(1f + mu * mu);
            float needR = h / k * 1.05f;
            var st = CheckModels.Step(dna);
            // 1. 車輪を大きくする（中心はそのまま。床が下がるので底も高くなる）
            float d = Mathf.Ceil(needR * 2f * 100f) / 100f;
            yield return ($"車輪を直径 {Cm(d)} cm にする", P(wheels.Select(w => Update(w, scale: WheelScale(w, d))).ToArray()));
            // 2. 底がつかえるときは、車輪を下げて本体の底を高くする
            if (st.ClearanceM < h)
            {
                float down = h - st.ClearanceM + 0.01f;
                float d2 = Mathf.Max(d, Mathf.Ceil(LayoutFixer.Half(wheels[0]).y * 2f * 100f) / 100f);
                yield return ($"車輪を直径 {Cm(d2)} cm にして {Cm(down)} cm 下げる", P(wheels.Select(w => Update(w, scale: WheelScale(w, d2), pos: w.Position + Vector3.down * down)).ToArray()));
            }
        }

        /// <summary>車輪の直径を d にした大きさ（横倒しの円柱は scale の x・z が直径）。</summary>
        static Vector3 WheelScale(PartSpec w, float d) => w.ShapeOrDefault == "cylinder" ? new Vector3(d, w.Scale.y, d) : new Vector3(d, d, Mathf.Max(w.Scale.z, d));

        // ---------- 重さ：重い部品の素材を軽くする ----------
        static readonly Dictionary<string, string> LighterMaterial = new Dictionary<string, string> { ["steel"] = "aluminum", ["aluminum"] = "plastic", ["glass"] = "plastic", ["rubber"] = "plastic" };

        static IEnumerable<(string, RevisionProposal)> Lighter(InventionDna dna)
        {
            var heavy = dna.Parts.Where(p => LighterMaterial.ContainsKey(p.MaterialOrDefault) && p.ModelInfo == null)
                .OrderByDescending(p => MassModel.Part(p).Kg).Take(3).ToList();
            if (heavy.Count > 0)
            {
                var top = heavy[0];
                yield return ($"{Name(top)}の素材を{LabCatalog.Material(LighterMaterial[top.MaterialOrDefault]).LabelJa}にする", P(Update(top, material: LighterMaterial[top.MaterialOrDefault])));
                if (heavy.Count > 1)
                    yield return ($"重い部品 {heavy.Count} 個の素材を軽くする", P(heavy.Select(p => Update(p, material: LighterMaterial[p.MaterialOrDefault])).ToArray()));
            }
            // 品番の電池が重ければ、同じ種類で軽い品番にする
            var bat = dna.Parts.Where(p => p.ModelInfo != null).OrderByDescending(p => MassModel.Part(p).Kg).FirstOrDefault();
            var light = bat != null ? PartModels.OfType(bat.Type).Where(m => m.MassKg > 0f && m.MassKg < bat.ModelInfo.MassKg * 0.6f).OrderByDescending(m => m.MassKg).FirstOrDefault() : null;
            if (light != null) yield return ($"{TypeName(bat.Type)}を軽い{light.LabelJa}にする", P(Update(bat, model: light.Id)));
        }

        // ---------- 首：重い部品を頭の中心に寄せる ----------
        static IEnumerable<(string, RevisionProposal)> Center(InventionDna dna)
        {
            var heavy = dna.Parts.Where(p => p.Joint == null && new Vector2(p.Position.x, p.Position.z).magnitude > 0.02f)
                .OrderByDescending(p => MassModel.Part(p).Kg * new Vector2(p.Position.x, p.Position.z).magnitude).Take(2).ToList();
            foreach (var p in heavy)
            {
                // 頭の中心（取り付けた点の真上）へ寄せる（半分・全部）
                foreach (float f in new[] { 0.5f, 0f })
                {
                    var to = new Vector3(p.Position.x * f, p.Position.y, p.Position.z * f);
                    yield return ($"{Name(p)}を頭の中心へ {Cm(new Vector2(p.Position.x - to.x, p.Position.z - to.z).magnitude)} cm 寄せる", P(Update(p, pos: to)));
                }
            }
        }

        // ---------- 視界：前の部品を目より上に上げる ----------
        static IEnumerable<(string, RevisionProposal)> ClearView(InventionDna dna)
        {
            var eye = CheckModels.EyeFromHeadTop;
            var front = dna.Parts.Where(p => p.Joint == null && p.Position.z > eye.z && p.Type != "window" && p.MaterialOrDefault != "glass")
                .OrderByDescending(p => LayoutFixer.Half(p).x * LayoutFixer.Half(p).y).Take(3).ToList();
            if (front.Count == 0) yield break;
            foreach (float up in new[] { 0.04f, 0.08f, 0.12f })
                yield return ($"前の{string.Join("・", front.Select(Name).Distinct())}を {Cm(up)} cm 上げる", P(front.Select(p => Update(p, pos: p.Position + Vector3.up * up)).ToArray()));
            yield return ("前の部品をガラスにする", P(front.Select(p => Update(p, material: "glass")).ToArray()));
        }

        // ---------- 雨：パッキン・防水の品番・覆い ----------
        static IEnumerable<(string, RevisionProposal)> Waterproof(InventionDna dna, ExperimentPlan plan)
        {
            var w = CheckModels.Weather(dna, plan.Get("outdoor", "puddleM"), plan.Get("outdoor", "ambientC"), plan.Has("wind") ? plan.Get("wind", "speed") : 0f);
            if (w.Wet.Count == 0) yield break;
            var ops = new List<RevisionOperation>();
            var names = new List<string>();
            // 本体のすき間から入る → 防水パッキンを足す（本体・格納部の上の面に薄く）
            var housing = dna.Parts.Where(p => (p.Type == "body" || p.Type == "container") && p.MaterialOrDefault != "fabric" && p.MaterialOrDefault != "foam")
                .OrderByDescending(p => MassModel.Part(p).SolidM3).FirstOrDefault();
            if (w.Wet.Any(x => x.Why.Contains("すき間")) && housing != null && !w.Sealed)
            {
                var h = LayoutFixer.Half(housing);
                ops.Add(Add(dna, "seal", "gasket", housing.Position + new Vector3(0f, h.y + 0.002f, 0f), new Vector3(h.x * 2f * 0.95f, 0.004f, h.z * 2f * 0.95f), material: "rubber"));
                names.Add("防水パッキンを足す");
            }
            // 雨が当たる・水たまりにつかる → 同じ種類の防水の品番にする（なければ上に覆い）
            foreach (var wp in w.Wet.Where(x => !x.Why.Contains("すき間")))
            {
                var p = dna.FindPart(wp.Id);
                var m = PartModels.OfType(p.Type).Where(x => x.Ip >= wp.Need).OrderBy(x => (x.Size - p.Scale).sqrMagnitude).FirstOrDefault();
                if (m != null) { ops.Add(Update(p, model: m.Id)); names.Add($"{Name(p)}を IPX{m.Ip} の品番にする"); }
                else if (wp.Need == 4)
                {
                    var h = LayoutFixer.Half(p);
                    ops.Add(Add(dna, "cover-" + p.Id, "panel", p.Position + new Vector3(0f, h.y + 0.012f, 0f), new Vector3(h.x * 2f + 0.03f, 0.004f, h.z * 2f + 0.03f), material: "plastic"));
                    names.Add($"{Name(p)}の上に覆いを付ける");
                }
            }
            if (ops.Count == 0) yield break;
            yield return (names.Count == 1 ? names[0] : string.Join("、", names.Take(2)) + (names.Count > 2 ? $" ほか {names.Count - 2} 件" : ""), P(ops.ToArray()));
        }

        // ---------- やけど：加熱の電力を下げる・加熱部を広くする ----------
        static IEnumerable<(string, RevisionProposal)> Cooler(InventionDna dna)
        {
            var s = CheckModels.Safety(dna);
            var heat = dna.Behaviors.FirstOrDefault(b => b.Type == "heat" && b.Parameters.ContainsKey("powerW"));
            var pad = heat != null ? dna.FindPart(heat.TargetPart ?? "") : dna.Parts.FirstOrDefault(p => p.Type == "heater");
            if (pad == null) yield break;
            float area = MassModel.Part(pad).AreaM2;
            float maxW = (CheckModels.BurnLimitC(dna) - CheckModels.RoomC) * BlockCoefficients.V("convectionH") * area / BlockCoefficients.V("heaterEfficiency") * 0.95f;
            if (heat != null) yield return ($"加温の電力を {maxW.ToString("0.#", Ci)} W に下げる", P(Param("heat", "powerW", maxW)));
            if (s.SurfaceC.HasValue)
            {
                float k = Mathf.Sqrt((s.SurfaceC.Value - CheckModels.RoomC) / (CheckModels.BurnLimitC(dna) - CheckModels.RoomC)) * 1.05f;
                yield return ($"加熱部の縦と横を {k.ToString("0.0#", Ci)} 倍にして熱を広げる", P(Update(pad, scale: new Vector3(pad.Scale.x * k, pad.Scale.y, pad.Scale.z * k))));
            }
        }

        // ---------- 倒れる：床に着く部品の幅と奥行きを広げる ----------
        static IEnumerable<(string, RevisionProposal)> Wider(InventionDna dna)
        {
            float floor = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y);
            var bases = dna.Parts.Where(p => p.Joint == null && p.Type != "wheel" && p.Type != "caster" && p.Position.y - LayoutFixer.Half(p).y <= floor + 0.005f).ToList();
            var b = bases.OrderByDescending(p => p.Scale.x * p.Scale.z).FirstOrDefault();
            if (b != null)
                foreach (float k in new[] { 1.3f, 1.6f, 2f })
                    yield return ($"{Name(b)}の幅と奥行きを {k.ToString("0.0", Ci)} 倍にする", P(Update(b, scale: new Vector3(b.Scale.x * k, b.Scale.y, b.Scale.z * k))));
            // 床に着く部品がなければ、台を足す
            var c = CheckModels.Center(dna, out _);
            float w = Mathf.Max(0.2f, dna.Parts.Max(p => Mathf.Abs(p.Position.x) + LayoutFixer.Half(p).x) * 2.4f);
            float dpt = Mathf.Max(0.2f, dna.Parts.Max(p => Mathf.Abs(p.Position.z) + LayoutFixer.Half(p).z) * 2.4f);
            yield return ($"幅 {Cm(w)} cm の重い台を下に足す", P(Add(dna, "base", "panel", new Vector3(c.x, floor - 0.01f, c.z), new Vector3(w, 0.02f, dpt), material: "steel")));
        }

        // ---------- 温度を保つ：パッキン・断熱材 ----------
        static IEnumerable<(string, RevisionProposal)> Insulate(InventionDna dna)
        {
            var box = dna.Parts.Where(p => p.Type == "container").OrderByDescending(p => MassModel.Part(p).SolidM3).FirstOrDefault();
            if (box == null) yield break;
            var k = CheckModels.Keep(dna, 70f, 10f, 55f, 3f);
            var h = LayoutFixer.Half(box);
            RevisionOperation Seal() => k.Sealed ? null : Add(dna, "seal", "gasket", box.Position + new Vector3(0f, h.y + 0.002f, 0f), new Vector3(h.x * 2f * 0.95f, 0.004f, h.z * 2f * 0.95f), material: "rubber");
            var ins = dna.Parts.Where(p => p.Type == "insulation" && LayoutFixer.SurfaceGap(p, box) <= LayoutFixer.Touch).OrderByDescending(p => p.Scale.x * p.Scale.z).FirstOrDefault();
            foreach (float t in new[] { 0.02f, 0.04f, 0.06f })
            {
                if (ins != null)
                {
                    if (t <= k.InsulationM + 1e-4f) continue;
                    var s = ins.Scale; var e = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                    int thin = e.x <= e.y && e.x <= e.z ? 0 : e.y <= e.z ? 1 : 2;
                    var ns = e; ns[thin] = t;
                    var pos = ins.Position; pos[thin] += Mathf.Sign(ins.Position[thin] - box.Position[thin]) * (t - e[thin]) * 0.5f;
                    yield return ($"断熱材の厚みを {Cm(t)} cm にする" + (k.Sealed ? "" : "、防水パッキンを足す"), P(Update(ins, scale: ns, pos: pos), Seal()));
                }
                else
                    yield return ($"厚さ {Cm(t)} cm の断熱材で包む" + (k.Sealed ? "" : "、防水パッキンを足す"),
                        P(Add(dna, "wrap", "insulation", box.Position + new Vector3(0f, -h.y - t * 0.5f, 0f), new Vector3(h.x * 2f, t, h.z * 2f), material: "foam"), Seal()));
            }
        }

        // ---------- 取り付け・風：取り付け具を足す・強い品番 ----------
        static readonly string[] AttachTypes = { "magnet", "suction_cup", "clip", "velcro", "hook", "latch", "holder" };

        static IEnumerable<(string, RevisionProposal)> MoreHold(InventionDna dna, bool wind = false)
        {
            var att = dna.Parts.Where(p => AttachTypes.Contains(p.Type)).ToList();
            // 品番の力（フックは耐荷重 × 重力）
            float Force(PartModelInfo m) => m == null ? 0f : m.Type == "hook" ? (m.Spec("loadKg") ?? 0f) * RealityModel.Gravity : m.Spec("forceN") ?? 0f;
            var strongest = att.OrderByDescending(p => Force(p.ModelInfo)).FirstOrDefault();
            if (strongest != null)
            {
                var best = PartModels.OfType(strongest.Type).Where(m => Force(m) > Force(strongest.ModelInfo)).OrderByDescending(Force).FirstOrDefault();
                if (best != null)
                {
                    // 取り付けの力は部品の能力で切られるので、品番を替えたら、くっつく機能の取り付けの力も新しい品番の力まで上げる（SERVICE_READINESS 126）
                    var ops = att.Where(p => p.Type == strongest.Type).Select(p => Update(p, model: best.Id)).ToList();
                    var at = dna.FindBehavior("attach");
                    var aimed = at != null ? dna.FindPart(at.TargetPart ?? "") : null;
                    if (aimed != null && aimed.Type == strongest.Type && at.Parameters.TryGetValue("holdForceN", out var hold) && Force(best) > hold + 1e-3f)
                        ops.Add(Param("attach", "holdForceN", Mathf.Min(LabCatalog.Behavior("attach")?.Param("holdForceN")?.Max ?? Force(best), Force(best))));
                    yield return ($"{TypeName(strongest.Type)}を強い{best.LabelJa}にする", P(ops.ToArray()));
                }
                foreach (int n in new[] { 1, 2, 4 })
                {
                    var ops = Enumerable.Range(0, n).Select(i => Add(dna, $"{strongest.Id}-plus{i + 1}", strongest.Type,
                        strongest.Position + new Vector3((i % 2 == 0 ? 1f : -1f) * (0.04f + 0.04f * (i / 2)), 0f, 0f), strongest.Scale, strongest.ShapeOrDefault)).ToArray();
                    yield return ($"{LabCatalog.Part(strongest.Type)?.LabelJa}を {n} 個足す", P(ops));
                }
            }
            else if (wind)
            {
                // 床に置く発明：底に吸盤を付ける
                float floor = dna.Parts.Min(p => p.Position.y - LayoutFixer.Half(p).y);
                var c = CheckModels.Center(dna, out _);
                foreach (int n in new[] { 2, 4 })
                    yield return ($"底に吸盤を {n} 個付ける", P(Enumerable.Range(0, n).Select(i => Add(dna, $"cup{i + 1}", "suction_cup",
                        new Vector3(c.x + (i % 2 == 0 ? 0.05f : -0.05f), floor - 0.005f, c.z + (i < 2 ? 0.05f : -0.05f)), new Vector3(0.04f, 0.01f, 0.04f), "cylinder", "rubber")).ToArray()));
            }
        }

        // ---------- つぶす：つかむ力を下げる ----------
        static IEnumerable<(string, RevisionProposal)> Gentler(InventionDna dna, ExperimentPlan plan)
        {
            if (!plan.Has("fragile") || dna.FindBehavior("grip") == null) yield break;
            float f = Mathf.Floor(plan.Get("fragile", "crushN") * 0.8f);
            yield return ($"つかむ力を {f.ToString("0", Ci)} N に下げる", P(Param("grip", "gripForceN", f)));
        }

        // ---------- 夜道：反射材・光る部品 ----------
        static IEnumerable<(string, RevisionProposal)> Visible(InventionDna dna)
        {
            var body = dna.Parts.Where(p => p.Joint == null).OrderByDescending(p => MassModel.Part(p).SolidM3).First();
            var h = LayoutFixer.Half(body);
            // 体に付ける物は背中側（−z）、床を走る物は前（+z）に貼る
            float sz = dna.Mount == "ground" ? 1f : -1f;
            yield return ("反射材を付ける", P(Add(dna, "reflector", "reflector", body.Position + new Vector3(0f, 0f, sz * (h.z + 0.0015f)), new Vector3(Mathf.Min(0.2f, h.x * 1.6f), 0.04f, 0.003f))));
            var al = dna.FindBehavior("alert");
            if (al != null) yield return ("知らせる光を 50 lm にする", P(Param("alert", "lightLumens", 50f)));
        }

        // ---------- 音：静かな品番 ----------
        static IEnumerable<(string, RevisionProposal)> Quieter(InventionDna dna)
        {
            // 風量が決まっているファンは、その風量で回したときにいちばん静かな品番（大きいファンをゆっくり回す。2026-12-07）
            var need = CheckModels.FanNeedM3h(dna);
            var paced = new HashSet<string>();
            foreach (var f in dna.Parts.Where(p => p.Type == "fan" && need.ContainsKey(p.Id)).Take(RevisionEngine.MaxOperations))
            {
                float? now = f.ModelInfo != null ? CheckModels.FanDbAt(f.ModelInfo, need[f.Id]) : null;
                var best = PartModels.OfType("fan").Select(m => (m, db: CheckModels.FanDbAt(m, need[f.Id])))
                    .Where(x => x.db.HasValue).OrderBy(x => x.db.Value).FirstOrDefault();
                paced.Add(f.Id);
                if (best.m == null || best.m.Id == f.Model || (now.HasValue && best.db.Value >= now.Value - 0.5f)) continue;
                yield return ($"ファンを、求める風量でゆっくり回せる{best.m.LabelJa}にする", P(Update(f, model: best.m.Id)));
            }
            var loud = dna.Parts.Where(p => (p.Type == "motor" || p.Type == "fan") && !paced.Contains(p.Id))
                .OrderByDescending(p => p.ModelInfo?.Spec("noiseDb") ?? 0f).ToList();
            foreach (var type in loud.Select(p => p.Type).Distinct())
            {
                var quiet = PartModels.OfType(type).Where(m => (m.Spec("noiseDb") ?? 99f) > 0f).OrderBy(m => m.Spec("noiseDb") ?? 99f).FirstOrDefault();
                if (quiet == null) continue;
                var parts = loud.Where(p => p.Type == type && p.Model != quiet.Id).Take(RevisionEngine.MaxOperations).ToList();
                if (parts.Count > 0) yield return ($"{TypeName(type)}を静かな{quiet.LabelJa}にする", P(parts.Select(p => Update(p, model: quiet.Id)).ToArray()));
            }
        }

        // ---------- 知らせる音：大きくする ----------
        static IEnumerable<(string, RevisionProposal)> Louder(InventionDna dna, ExperimentPlan plan)
        {
            if (dna.FindBehavior("alert") == null) yield break;
            float need = plan.Get("noise", "ambientDb") + BlockCoefficients.V("audibleMarginDb") + 20f * Mathf.Log10(5f) + 1f;
            yield return ($"知らせる音を {Mathf.Ceil(need).ToString("0", Ci)} dB にする", P(Param("alert", "loudnessDb", Mathf.Ceil(need))));
        }

        // ---------- 機能の値を大きくする（検知・日よけ・緩衝材） ----------
        static IEnumerable<(string, RevisionProposal)> Stronger(InventionDna dna, string behavior, params (string key, float factor)[] steps)
        {
            var info = LabCatalog.Behavior(behavior);
            if (info == null || dna.FindBehavior(behavior) == null) yield break;
            foreach (var (key, factor) in steps)
            {
                var pi = info.Param(key);
                if (pi == null) continue;
                float now = dna.GetParameter(behavior, key, pi.Default);
                // 部品の能力を超える値は検証で切られるので、能力の上限までにする（SERVICE_READINESS 126）
                var cap = PartModels.CapacityOf(dna, dna.FindBehavior(behavior), key);
                float top = cap.HasValue ? Mathf.Min(pi.Max, cap.Value.Value) : pi.Max;
                var tried = new HashSet<float>();
                // 1 段・2 段・上限まで（計算し直して届くものだけが残る）
                foreach (float k in new[] { factor, factor * factor, 0f })
                {
                    float v = k == 0f ? top : Mathf.Min(top, now * k);
                    if (v <= now + 1e-6f || !tried.Add(v)) continue;
                    string full = cap.HasValue && v >= cap.Value.Value * 0.999f ? "（部品の能力いっぱい）" : "";
                    yield return ($"{pi.LabelJa}を {LabCatalog.FormatValue(pi, v)}{full} にする", P(Param(behavior, key, v)));
                }
            }
        }

        /// <summary>
        /// 風の値がファンの能力いっぱいなら、最大風量の大きいファンの品番に替えて、値を新しい上限まで上げる
        /// （数字だけ上げても、ファンの能力で切られる。SERVICE_READINESS 126）。
        /// </summary>
        static IEnumerable<(string, RevisionProposal)> StrongerFan(InventionDna dna, string behavior, string key)
        {
            var b = dna.FindBehavior(behavior);
            var info = LabCatalog.Behavior(behavior)?.Param(key);
            var cap = PartModels.CapacityOf(dna, b, key);
            if (info == null || !cap.HasValue) yield break;
            float now = dna.GetParameter(behavior, key, info.Default);
            if (now < cap.Value.Value * 0.999f) yield break; // まだ能力に余裕がある
            foreach (var (part, m, next) in PartModels.StrongerModels(dna, b, key))
            {
                float v = Mathf.Min(info.Max, next);
                if (v <= now + 1e-4f) continue;
                yield return ($"{Name(part)}を{m.LabelJa}にして、{info.LabelJa}を {LabCatalog.FormatValue(info, v)} にする", P(Update(part, model: m.Id), Param(behavior, key, v)));
            }
        }

        /// <summary>フィルターを良い品番にして、風量もファンの能力いっぱいにする（風量の上限があるので、片方だけでは届かないとき）。</summary>
        static IEnumerable<(string, RevisionProposal)> BetterFilterFullAir(InventionDna dna)
        {
            var b = dna.FindBehavior("purify_air");
            var info = LabCatalog.Behavior("purify_air")?.Param("airflowM3h");
            var cap = PartModels.CapacityOf(dna, b, "airflowM3h");
            if (info == null || !cap.HasValue) yield break;
            float now = dna.GetParameter("purify_air", "airflowM3h", info.Default), v = Mathf.Min(info.Max, cap.Value.Value);
            if (v <= now + 1e-3f) yield break;
            foreach (var (title, p) in BetterModel(dna, "purify_air", "efficiency", true))
            {
                p.Operations.Add(Param("purify_air", "airflowM3h", v));
                yield return ($"{title}、風量を {LabCatalog.FormatValue(info, v)}（ファンの能力いっぱい）にする", p);
            }
        }

        // ---------- 機能 第2弾（2026-12-01） ----------
        /// <summary>吸い込み口のそばに回転ブラシを足す（かき出すので弱い風でも吸い上がる）。</summary>
        static IEnumerable<(string, RevisionProposal)> AddBrush(InventionDna dna)
        {
            if (dna.Parts.Any(p => p.Type == "brush")) yield break;
            var inlet = dna.FindPart(dna.FindBehavior("vacuum")?.TargetPart ?? "");
            if (inlet == null) yield break;
            var h = LayoutFixer.Half(inlet);
            yield return ("吸い込み口の前に回転ブラシを足す", P(Add(dna, "brush", "brush", inlet.Position + new Vector3(0f, 0f, h.z + 0.02f),
                new Vector3(Mathf.Abs(inlet.Scale.x) * 0.9f, Mathf.Max(0.02f, Mathf.Abs(inlet.Scale.y)), 0.04f))));
        }

        /// <summary>機能の対象の部品を、仕様のよい品番に替える（higher：値が大きいほどよい）。</summary>
        static IEnumerable<(string, RevisionProposal)> BetterModel(InventionDna dna, string behavior, string spec, bool higher)
        {
            var part = dna.FindPart(dna.FindBehavior(behavior)?.TargetPart ?? "");
            if (part == null) yield break;
            float? now = part.ModelInfo?.Spec(spec);
            var best = PartModels.OfType(part.Type).Where(m => m.Spec(spec).HasValue && m.Id != part.Model)
                .OrderBy(m => higher ? -m.Spec(spec).Value : m.Spec(spec).Value).FirstOrDefault();
            if (best == null) yield break;
            if (now.HasValue && (higher ? best.Spec(spec).Value <= now.Value : best.Spec(spec).Value >= now.Value)) yield break;
            yield return ($"{Name(part)}を {best.LabelJa} にする", P(Update(part, model: best.Id)));
        }

        /// <summary>もみ玉の大きさを変える（小さいと当たる強さが上がり、大きいと下がる）。</summary>
        static IEnumerable<(string, RevisionProposal)> BallSize(InventionDna dna, float k)
        {
            var ball = dna.FindPart(dna.FindBehavior("massage")?.TargetPart ?? "");
            if (ball == null) yield break;
            var s = ball.Scale * k;
            var info = LabCatalog.Part(ball.Type);
            if (info != null && (Mathf.Min(s.x, Mathf.Min(s.y, s.z)) < info.MinScale || Mathf.Max(s.x, Mathf.Max(s.y, s.z)) > info.MaxScale)) yield break;
            yield return ($"{Name(ball)}を直径 {Cm(MassageModel.BallDiameter(ball) * k)} cm にする", P(Update(ball, scale: s)));
        }

        // ---------- 機能 第3弾（2026-12-01） ----------
        /// <summary>たたむ段数を仕組みの上限まで増やす・段数の多い傘の骨の品番にする（品番を替えるときは段数も合わせる）。</summary>
        static IEnumerable<(string, RevisionProposal)> FoldSmaller(InventionDna dna)
        {
            var b = dna.FindBehavior("fold");
            var part = dna.FindPart(b?.TargetPart ?? "");
            if (b == null || part == null) yield break;
            var info = LabCatalog.Behavior("fold").Param("sections");
            float now = dna.GetParameter("fold", "sections", 3f);
            var r = FoldModel.Evaluate(dna, part, now, dna.GetParameter("fold", "openSec", 2f));
            if (r.MaxSections > Mathf.RoundToInt(now))
                yield return ($"{info.LabelJa}を {r.MaxSections} 段にする", P(Param("fold", "sections", r.MaxSections)));
            if (part.Type != "umbrella_frame") yield break;
            foreach (var m in PartModels.OfType(part.Type).Where(m => (m.Spec("sections") ?? 0f) > r.MaxSections).OrderBy(m => m.Spec("sections")))
                yield return ($"{Name(part)}を {m.LabelJa} にする", P(Update(part, model: m.Id), Param("fold", "sections", m.Spec("sections").Value)));
        }

        /// <summary>ロープを太くする・ワイヤーにする・切れる力の大きい品番にする。</summary>
        static IEnumerable<(string, RevisionProposal)> StrongerRope(InventionDna dna)
        {
            var rope = dna.Parts.FirstOrDefault(p => p.Type == "rope");
            if (rope == null) yield break;
            foreach (var m in PartModels.OfType("rope").Where(m => (m.Spec("breakN") ?? 0f) > (rope.ModelInfo?.Spec("breakN") ?? 0f)).OrderBy(m => m.Spec("breakN")))
                yield return ($"{Name(rope)}を {m.LabelJa} にする", P(Update(rope, model: m.Id)));
            if (rope.Model == null || rope.ModelInfo == null)
            {
                if (rope.MaterialOrDefault != "steel") yield return ($"{Name(rope)}をワイヤー（鉄）にする", P(Update(rope, material: "steel")));
                foreach (float k in new[] { 1.5f, 2f })
                    yield return ($"{Name(rope)}を {k.ToString("0.0", Ci)} 倍の太さにする", P(Update(rope, scale: new Vector3(rope.Scale.x * k, rope.Scale.y, rope.Scale.z * k))));
            }
        }

        /// <summary>座面を厚くする・強い素材にする。</summary>
        static IEnumerable<(string, RevisionProposal)> StrongerSeat(InventionDna dna)
        {
            var seat = dna.Parts.FirstOrDefault(p => p.Type == "seat");
            if (seat == null) yield break;
            foreach (float k in new[] { 1.5f, 2f, 3f })
                yield return ($"{Name(seat)}の厚みを {k.ToString("0.0", Ci)} 倍にする", P(Update(seat, scale: new Vector3(seat.Scale.x, seat.Scale.y * k, seat.Scale.z))));
            foreach (var mat in new[] { "aluminum", "steel" })
                if (seat.MaterialOrDefault != mat) yield return ($"{Name(seat)}を{LabCatalog.Material(mat)?.LabelJa ?? mat}にする", P(Update(seat, material: mat)));
        }

        /// <summary>機能の値を決めた値へ変える案（小さくする・足すなど、倍にするのでは届かない値）。0 は範囲の下限。範囲の外は端にそろえる。</summary>
        static IEnumerable<(string, RevisionProposal)> Toward(InventionDna dna, string behavior, string key, Func<float, float[]> values)
        {
            var pi = LabCatalog.Behavior(behavior)?.Param(key);
            if (pi == null || dna.FindBehavior(behavior) == null) yield break;
            float now = dna.GetParameter(behavior, key, pi.Default);
            foreach (float raw in values(now))
            {
                float v = Mathf.Clamp(raw == 0f && pi.Min > 0f ? pi.Min : raw, pi.Min, pi.Max);
                if (Mathf.Abs(v - now) < 1e-6f) continue;
                yield return ($"{pi.LabelJa}を {LabCatalog.FormatValue(pi, v)} にする", P(Param(behavior, key, v)));
            }
        }

        // ---------- 電池：容量の大きい品番・電池を足す ----------
        static IEnumerable<(string, RevisionProposal)> BiggerBattery(InventionDna dna, ExperimentPlan plan)
        {
            var e = EnergyModel.Evaluate(dna, plan.Get("usage", "hoursPerDay"), plan.Get("usage", "activePercent"), plan.Get("usage", "sunHours"));
            var bat = dna.Parts.Where(p => p.Type == "battery").OrderByDescending(p => p.Scale.x * p.Scale.y * p.Scale.z).FirstOrDefault();
            float now = bat?.ModelInfo?.Spec("capacityWh") ?? 0f;
            // 1日の電力量に 2 割の余裕を見て、足りる容量の品番を小さい順に
            float need = (e.DailyWh - e.SolarWh) * 1.2f / Mathf.Max(0.1f, e.UsableWh > 0f && e.NominalWh > 0f ? e.UsableWh / e.NominalWh : 0.8f);
            var models = PartModels.OfType("battery").Where(m => (m.Spec("capacityWh") ?? 0f) > now).OrderBy(m => m.Spec("capacityWh")).ToList();
            var fit = models.FirstOrDefault(m => (m.Spec("capacityWh") ?? 0f) >= need) ?? models.LastOrDefault();
            if (bat != null && fit != null) yield return ($"電池を {fit.LabelJa} にする", P(Update(bat, model: fit.Id)));
            if (bat == null && fit != null)
            {
                // 電池がない：いちばん大きい部品の中に、足りる容量の電池を入れる
                var body = dna.Parts.Where(p => p.Joint == null).OrderByDescending(p => MassModel.Part(p).SolidM3).First();
                var add = Add(dna, "battery", "battery", body.Position, fit.Size, string.IsNullOrEmpty(fit.Shape) ? "box" : fit.Shape);
                add.Part.Model = fit.Id;
                yield return ($"{fit.LabelJa}を入れる", P(add));
            }
            if (bat != null)
            {
                var h = LayoutFixer.Half(bat);
                yield return ("同じ電池をもう 1 つ足す", P(Add(dna, bat.Id + "-2", "battery", bat.Position + new Vector3(h.x * 2f + 0.002f, 0f, 0f), bat.Scale, bat.ShapeOrDefault)));
            }
        }

        // ---------- 坂：上れる角度を上げる ----------
        static IEnumerable<(string, RevisionProposal)> Steeper(InventionDna dna, ExperimentPlan plan)
        {
            if (dna.FindBehavior("drive") == null || !plan.Has("slope")) yield break;
            float a = Mathf.Ceil(plan.Get("slope", "angleDeg") + 1f);
            yield return ($"上れる坂の角度を {a.ToString("0", Ci)}° にする", P(Param("drive", "maxSlopeDeg", a)));
        }
    }
}
