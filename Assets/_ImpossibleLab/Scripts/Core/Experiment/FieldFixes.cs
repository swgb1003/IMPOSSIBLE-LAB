using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 分野の実験 15 種類に失敗したときの改良の案（2026-12-25）。ほかの案と同じく、計算し直して届くものだけが残る。
    public static partial class FixSuggestions
    {
        static IEnumerable<(string, RevisionProposal)> Field(InventionDna dna, RainExperimentResult r, ExperimentPlan plan, string metric)
        {
            switch (metric)
            {
                case "cycleLifeRatio": return LongerLife(dna);
                case "springRunSec": return Up(dna, "spring_drive", ("turns", 1.5f)).Concat(BetterModel(dna, "spring_drive", "energyJ", true))
                        .Concat(Toward(dna, "spring_drive", "outputW", now => new[] { now * 0.5f, now * 0.25f }));
                case "slamSpeedMps": return Toward(dna, "soft_stop", "closeSec", now => new[] { now * 1.5f, now * 2f, now * 4f });
                case "damperRatio": return BetterModel(dna, "soft_stop", "forceN", true).Concat(BetterModel(dna, "soft_stop", "torqueNm", true));
                case "lowBackLoadRatio": case "assistShare": return Up(dna, "assist_motion", ("assistForceN", 1.6f), ("strokeM", 1.5f));
                case "shoulderKPa": return PartModel(dna, "areaM2", true, "shoulder_pad");
                case "buoyancyRatio": return Up(dna, "float_on_water", ("floatVolumeL", 1.6f)).Concat(MoreFloats(dna));
                case "tiltMarginDeg": return WiderFloats(dna).Concat(MoreFloats(dna));
                case "waterCourseSec": return Up(dna, "propel_water", ("speedLimit", 1.6f), ("thrustN", 2f)).Concat(FullSpeed(dna));
                case "anchorRatio": return PartModel(dna, "forceN", true, "anchor");
                case "clearTurbidity": return Toward(dna, "purify_water", "flowLpm", now => new[] { now * 0.5f, now * 0.25f }).Concat(BetterModel(dna, "purify_water", "removePct", true));
                case "cleanMinutes": return Up(dna, "purify_water", ("flowLpm", 1.6f));
                case "landingSpeedMps": return Up(dna, "glide_down", ("areaM2", 1.6f));
                case "landingG": return PartModel(dna, "strokeM", true, "landing_leg").Concat(LandingLeg(dna)).Concat(Up(dna, "glide_down", ("areaM2", 1.6f)));
                case "tailVolume": return PartModel(dna, "areaM2", true, "tail_fin");
                case "openBladeCount": return GuardBlades(dna);
                case "siteSupplyRatio": return AddVane(dna).Concat(PartModel(dna, "areaM2", true, "wind_turbine", "water_wheel"));
                case "cookMinutes": return AddLid(dna).Concat(Up(dna, "heat_cook", ("powerW", 1.5f), ("targetC", 1.3f)));
                case "unevenC": return Up(dna, "stir", ("rpm", 2f)).Concat(Toward(dna, "heat_cook", "powerW", now => new[] { now * 0.7f, now * 0.5f, now * 0.35f })).Concat(AddStirrer(dna));
                case "scorchMarginC": return Toward(dna, "heat_cook", "targetC", now => new[] { BlockCoefficients.V("scorchC") - 5f }).Concat(Toward(dna, "heat_cook", "powerW", now => new[] { now * 0.7f, now * 0.5f }));
                case "hoodRatio": return PartModel(dna, "airflowM3h", true, "range_hood");
                case "packHours": return PartModel(dna, "heatWh", true, "heat_store", "ice_pack").Concat(MorePacks(dna));
                case "readRatio": return Up(dna, "magnify", ("magnify", 1.5f)).Concat(Stronger(dna, "illuminate", ("lumens", 1.6f)));
                case "glareRatio": return Toward(dna, "soften_light", "transmission", now => new[] { now * 0.7f, now * 0.5f, now * 0.3f }).Concat(WiderCover(dna)).Concat(Toward(dna, "illuminate", "lumens", now => new[] { now * 0.7f, now * 0.5f }));
                case "pageLux": return Up(dna, "illuminate", ("lumens", 1.6f)).Concat(Up(dna, "soften_light", ("transmission", 1.3f)));
                case "currentMargin": return MoreCurrent(dna);
                case "voltageDropPct": return PartModel(dna, "currentA", true, "cable");
                case "fuseSec": return PartModel(dna, "currentA", false, "fuse");
                case "emergencyStopSec": return Toward(dna, "protect_circuit", "stopSec", now => new[] { now * 0.5f, 0.3f, 0.1f });
                case "fitRatio": return PartModel(dna, "volumeL", true, "basket", "pill_case", "drawer", "trash_bin", "pouch").Concat(BiggerContainer(dna));
                case "takeSec": return Up(dna, "store_sort", ("slots", 2f)).Concat(Toward(dna, "lock_access", "digits", now => new[] { now - 1f, now - 2f }));
                case "guessPct": return Up(dna, "lock_access", ("digits", 1.5f));
                case "slipMargin": return Up(dna, "prevent_slip", ("friction", 1.2f));
                case "leanMargin": return Up(dna, "support_lean", ("ratedLoadN", 1.5f));
                case "insideDb": return Up(dna, "block_sound", ("coverPct", 1.06f)).Concat(BetterModel(dna, "block_sound", "reductionDb", true));
                case "dirtRemovedPct": return Up(dna, "wash", ("washMin", 1.5f), ("waterL", 1.5f));
                case "dryHours": return Up(dna, "dry", ("airSpeed", 2f));
                case "waterDaysRatio": return Up(dna, "grow", ("waterStoreL", 1.6f)).Concat(PartModel(dna, "volumeL", true, "tank", "pet_bowl")).Concat(PartModel(dna, "waterL", true, "potting_soil", "hydro_tray"));
                case "feedDaysRatio": return PartModel(dna, "volumeL", true, "hopper", "pet_bowl");
                case "petHoldRatio": return PartModel(dna, "forceN", true, "pet_leash", "pet_collar").Concat(PartModel(dna, "loadKg", true, "perch"));
                case "pitchErrorCent": return Toward(dna, "play_tone", "pitchHz", now => new[] { 440f * Mathf.Pow(2f, Mathf.Round(12f * Mathf.Log(now / 440f, 2f)) / 12f) });
                case "toneDb": return Up(dna, "play_tone", ("strikeN", 2f)).Concat(BetterModel(dna, "play_tone", "db", true));
                case "responseMs": return Toward(dna, "play_control", "delayMs", now => new[] { now * 0.5f, 20f, 0f }).Concat(BetterModel(dna, "play_control", "delayMs", false));
                case "swingLoadRatio": return PartModel(dna, "loadKg", true, "swing_seat");
                default: return Enumerable.Empty<(string, RevisionProposal)>();
            }
        }

        /// <summary>機能の値を上げる。品番の能力いっぱいなら、能力の高い品番に替えて上げる。</summary>
        static IEnumerable<(string, RevisionProposal)> Up(InventionDna dna, string behavior, params (string key, float factor)[] steps) =>
            Stronger(dna, behavior, steps).Concat(steps.SelectMany(s => StrongerModelFull(dna, behavior, s.key)));

        /// <summary>能力の高い品番に替えて、値を新しい上限まで上げる（今の値が能力いっぱいでなくても試す）。</summary>
        static IEnumerable<(string, RevisionProposal)> StrongerModelFull(InventionDna dna, string behavior, string key)
        {
            var b = dna.FindBehavior(behavior);
            var info = LabCatalog.Behavior(behavior)?.Param(key);
            if (b == null || info == null || !PartModels.CapacityOf(dna, b, key).HasValue) yield break;
            float now = dna.GetParameter(behavior, key, info.Default);
            foreach (var (part, m, next) in PartModels.StrongerModels(dna, b, key))
            {
                float v = Mathf.Min(info.Max, next);
                if (v <= now + 1e-4f) continue;
                yield return ($"{Name(part)}を{m.LabelJa}にして、{info.LabelJa}を {LabCatalog.FormatValue(info, v)} にする", P(Update(part, scale: m.Size, model: m.Id), Param(behavior, key, v)));
            }
        }

        /// <summary>種類の合う部品のうち、仕様のいちばん弱いものを、仕様のよい品番に替える（近い値から順に）。</summary>
        static IEnumerable<(string, RevisionProposal)> PartModel(InventionDna dna, string spec, bool higher, params string[] types)
        {
            var part = FieldParts.Of(dna, types).OrderBy(p => (FieldParts.Spec(p, spec) ?? 0f) * (higher ? 1f : -1f)).FirstOrDefault();
            if (part == null) yield break;
            float now = FieldParts.Spec(part, spec) ?? 0f;
            foreach (var m in PartModels.OfType(part.Type).Where(m => m.Spec(spec).HasValue && m.Id != part.Model && (higher ? m.Spec(spec).Value > now * 1.02f : m.Spec(spec).Value < now * 0.98f))
                .OrderBy(m => Mathf.Abs(m.Spec(spec).Value - now)))
                yield return ($"{Name(part)}を {m.LabelJa} にする", P(Update(part, scale: m.Size, model: m.Id)));
        }

        static IEnumerable<(string, RevisionProposal)> LongerLife(InventionDna dna)
        {
            var weak = FieldParts.Of(dna, FieldCatalog.LifeTypes).OrderBy(p => FieldParts.Spec(p, "lifeCycles") ?? float.MaxValue).FirstOrDefault();
            return weak == null ? Enumerable.Empty<(string, RevisionProposal)>() : PartModel(dna, "lifeCycles", true, weak.Type);
        }

        static IEnumerable<(string, RevisionProposal)> MoreCurrent(InventionDna dna)
        {
            var weak = FieldParts.Of(dna, FieldCatalog.CurrentParts).OrderBy(p => FieldParts.Spec(p, "currentA") ?? float.MaxValue).FirstOrDefault();
            return weak == null ? Enumerable.Empty<(string, RevisionProposal)>() : PartModel(dna, "currentA", true, weak.Type);
        }

        /// <summary>同じ浮きを横に足して、浮きの体積の値も足す。</summary>
        static IEnumerable<(string, RevisionProposal)> MoreFloats(InventionDna dna)
        {
            var f = FieldParts.Of(dna, "float").FirstOrDefault();
            if (f == null || dna.FindBehavior("float_on_water") == null) yield break;
            var info = LabCatalog.Behavior("float_on_water").Param("floatVolumeL");
            float each = (FieldParts.Spec(f, "volumeL") ?? 0f) * (f.ModelInfo != null ? PartModels.SizeRatio(f, f.ModelInfo) : 1f), now = dna.GetParameter("float_on_water", "floatVolumeL", info.Default);
            var box = FieldParts.Box(FieldParts.Of(dna, "float"));
            var h = LayoutFixer.Half(f);
            for (int n = 1; n <= 2; n++)
            {
                var ops = new List<RevisionOperation>();
                for (int i = 0; i < n; i++)
                {
                    float side = i == 0 ? box.max.x + h.x + 0.02f : box.min.x - h.x - 0.02f;
                    var op = Add(dna, f.Id + (i == 0 ? "-r" : "-l"), "float", new Vector3(side, f.Position.y, f.Position.z), f.Scale, f.ShapeOrDefault, f.Material);
                    op.Part.Model = f.Model;
                    ops.Add(op);
                }
                float v = Mathf.Min(info.Max, now + each * n);
                ops.Add(Param("float_on_water", "floatVolumeL", v));
                yield return ($"{Name(f)}を {n} つ足して、浮きの体積を {LabCatalog.FormatValue(info, v)} にする", P(ops.ToArray()));
            }
        }

        /// <summary>浮きどうしの間を広げて、倒れにくくする。</summary>
        static IEnumerable<(string, RevisionProposal)> WiderFloats(InventionDna dna)
        {
            var floats = FieldParts.Of(dna, "float").ToList();
            if (floats.Count < 2) yield break;
            var c = FieldParts.Box(floats).center;
            foreach (float k in new[] { 1.4f, 1.8f, 2.5f })
                yield return ($"浮きの間を {k.ToString("0.0", Ci)} 倍に広げる", P(floats.Select(f => Update(f, pos: new Vector3(c.x + (f.Position.x - c.x) * k, f.Position.y, f.Position.z))).ToArray()));
        }

        /// <summary>光を広げる板を広げて、同じ光を広い面で光らせる（手元の明るさは変えない）。</summary>
        static IEnumerable<(string, RevisionProposal)> WiderCover(InventionDna dna)
        {
            var cover = FieldParts.Of(dna, "diffuser", "lampshade").FirstOrDefault();
            var type = cover == null ? null : LabCatalog.Part(cover.Type);
            if (type == null) yield break;
            int thin = cover.Scale.x <= cover.Scale.y && cover.Scale.x <= cover.Scale.z ? 0 : cover.Scale.y <= cover.Scale.z ? 1 : 2;
            foreach (float k in new[] { 1.3f, 1.6f, 2f })
            {
                var s = cover.Scale;
                for (int i = 0; i < 3; i++) if (i != thin) s[i] *= k;
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) > type.MaxScale) yield break;
                yield return ($"{Name(cover)}を {k.ToString("0.0", Ci)} 倍の大きさにする", P(Update(cover, scale: s)));
            }
        }

        static IEnumerable<(string, RevisionProposal)> FullSpeed(InventionDna dna)
        {
            var b = dna.FindBehavior("propel_water");
            if (b == null) yield break;
            var t = LabCatalog.Behavior("propel_water").Param("thrustN"); var s = LabCatalog.Behavior("propel_water").Param("speedLimit");
            float thrust = Mathf.Min(t.Max, PartModels.CapacityOf(dna, b, "thrustN")?.Value ?? t.Max), speed = Mathf.Min(s.Max, dna.GetParameter("propel_water", "speedLimit", 1f) * 2f);
            yield return ($"押す力を {LabCatalog.FormatValue(t, thrust)}、速さの上限を {LabCatalog.FormatValue(s, speed)} にする", P(Param("propel_water", "thrustN", thrust), Param("propel_water", "speedLimit", speed)));
        }

        /// <summary>いちばん下に着陸脚を足す。</summary>
        static IEnumerable<(string, RevisionProposal)> LandingLeg(InventionDna dna)
        {
            if (FieldParts.Has(dna, "landing_leg")) yield break;
            var low = dna.Parts.Where(p => p.Type != "parachute" && p.Type != "wing").OrderBy(p => p.Position.y - LayoutFixer.Half(p).y).FirstOrDefault();
            if (low == null) yield break;
            float bottom = low.Position.y - LayoutFixer.Half(low).y;
            foreach (var m in PartModels.OfType("landing_leg").OrderBy(m => m.Spec("strokeM") ?? 0f))
            {
                var op = Add(dna, "leg", "landing_leg", new Vector3(low.Position.x, bottom - m.Size.y * 0.5f, low.Position.z), m.Size, string.IsNullOrEmpty(m.Shape) ? "box" : m.Shape);
                op.Part.Model = m.Id;
                yield return ($"{m.LabelJa}を足す", P(op));
            }
        }

        /// <summary>むき出しの羽根のまわりに、直径の合うガードを足す（4 つまで）。</summary>
        static IEnumerable<(string, RevisionProposal)> GuardBlades(InventionDna dna)
        {
            var guards = FieldParts.Of(dna, "prop_guard").ToList();
            var open = FieldParts.Of(dna, "thruster", "fan", "screw_prop").Where(b => !guards.Any(g => (g.Position - b.Position).magnitude < Mathf.Max(0.05f, BlockParts.FaceDiameter(b) * 0.6f)
                && Mathf.Max(Mathf.Abs(g.Scale.x), Mathf.Abs(g.Scale.z)) >= BlockParts.FaceDiameter(b) * 0.95f)).Take(4).ToList();
            if (open.Count == 0) yield break;
            var ops = new List<RevisionOperation>();
            foreach (var b in open)
            {
                float d = BlockParts.FaceDiameter(b) * 1.1f;
                var m = PartModels.OfType("prop_guard").Where(x => x.Size.x >= d).OrderBy(x => x.Size.x).FirstOrDefault();
                var op = Add(dna, "guard-" + b.Id, "prop_guard", b.Position, m?.Size ?? new Vector3(d, 0.03f, d), "ring");
                op.Part.Model = m?.Id;
                ops.Add(op);
            }
            yield return ($"回る羽根 {open.Count} 個をガードで囲む", P(ops.ToArray()));
        }

        static IEnumerable<(string, RevisionProposal)> AddVane(InventionDna dna)
        {
            var t = FieldParts.Of(dna, "wind_turbine").FirstOrDefault();
            var m = PartModels.Find("wvn-big");
            if (t == null || m == null || FieldParts.Has(dna, "wind_vane")) yield break;
            var op = Add(dna, "vane", "wind_vane", t.Position + new Vector3(0f, 0f, -LayoutFixer.Half(t).z - m.Size.z * 0.5f), m.Size);
            op.Part.Model = m.Id;
            yield return ($"{m.LabelJa}を足して、いつも風を向くようにする", P(op));
        }

        static IEnumerable<(string, RevisionProposal)> AddLid(InventionDna dna)
        {
            var pot = FieldParts.Of(dna, "pot").FirstOrDefault();
            if (pot == null || FieldParts.Has(dna, "lid")) yield break;
            var h = LayoutFixer.Half(pot);
            yield return ("鍋にふたを足して、逃げる熱を減らす", P(Add(dna, "lid", "lid", pot.Position + new Vector3(0f, h.y + 0.01f, 0f), new Vector3(Mathf.Abs(pot.Scale.x), 0.02f, Mathf.Abs(pot.Scale.z)), "cylinder")));
        }

        static IEnumerable<(string, RevisionProposal)> AddStirrer(InventionDna dna)
        {
            var pot = FieldParts.Of(dna, "pot").FirstOrDefault();
            var m = PartModels.Find("stq-arm");
            if (pot == null || m == null || dna.FindBehavior("stir") != null) yield break;
            float k = Mathf.Min(1f, Mathf.Abs(pot.Scale.x) * 0.9f / m.Size.x);
            var op = Add(dna, "stirrer", "stirrer", pot.Position + new Vector3(0f, m.Size.y * k * 0.35f, 0f), m.Size * k, "cylinder");
            op.Part.Model = m.Id;
            yield return ($"{m.LabelJa}を足して、混ぜながら温める", P(op, new RevisionOperation { Op = RevisionOps.AddBehavior, BehaviorType = "stir", TargetPart = op.Part.Id, Parameters = new Dictionary<string, float> { ["rpm"] = 20f } }));
        }

        static IEnumerable<(string, RevisionProposal)> MorePacks(InventionDna dna)
        {
            var pack = FieldParts.Of(dna, "heat_store", "ice_pack").FirstOrDefault();
            if (pack == null) yield break;
            var h = LayoutFixer.Half(pack);
            var op = Add(dna, pack.Id + "-2", pack.Type, pack.Position + new Vector3(0f, h.y * 2f + 0.002f, 0f), pack.Scale, pack.ShapeOrDefault, pack.Material);
            op.Part.Model = pack.Model;
            yield return ($"{Name(pack)}をもう 1 つ足す", P(op));
        }

        static IEnumerable<(string, RevisionProposal)> BiggerContainer(InventionDna dna)
        {
            var c = FieldParts.Of(dna, "container").FirstOrDefault();
            if (c == null) yield break;
            foreach (float k in new[] { 1.2f, 1.4f, 1.7f })
                yield return ($"{Name(c)}を {k.ToString("0.0", Ci)} 倍の大きさにする", P(Update(c, scale: c.Scale * k)));
        }
    }
}
