using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    // 分野の実験 15 種類の標準の候補（2026-12-25）。発明にある機能と部品から、確かめたい条件を決める。
    public static partial class PlanCandidates
    {
        static IEnumerable<PlanCandidate> FieldCandidates(InventionDna dna)
        {
            bool Has(string b) => dna.FindBehavior(b) != null;
            bool Part(params string[] t) => FieldParts.Has(dna, t);
            float Par(string b, string k, float d) => dna.GetParameter(b, k, d);

            // 水と空
            if (Has("float_on_water") || Has("propel_water") || Part("float", "anchor", "rudder_fin"))
            {
                float v = Has("float_on_water") ? Par("float_on_water", "floatVolumeL", 4f) : FieldParts.Sum(dna, "volumeL", "float");
                float load = v < 1f ? 0f : v < 3f ? 0.5f : v < 30f ? 1f : 10f;
                yield return C("水に浮かべる", Has("propel_water") ? "沈まず倒れず、20 m を渡れるか" : "沈まないか、波で倒れないか", FieldCatalog.WaterSurface,
                    M("pond", ("distanceM", 20f), ("currentMps", 0.2f), ("waveM", 0.05f), ("loadKg", load)));
            }
            if (Has("purify_water"))
                yield return C("水をきれいにする", "30 分以内に水のにごりを取れるか", FieldCatalog.WaterClean,
                    M("dirty_water", ("liters", 10f), ("turbidity", 10f)));
            if (Has("glide_down") || Part("tail_fin", "prop_guard"))
                yield return C("空から降りる", Has("glide_down") ? "荷物が壊れない速さで着地できるか" : "羽根を囲めているか、まっすぐ飛べるか", FieldCatalog.AirDescent,
                    M("descent", ("heightM", 10f), ("loadKg", Par("glide_down", "areaM2", 0.6f) < 0.15f ? 0f : 0.2f)));
            if (Part("wind_turbine", "water_wheel", "windshield") || Part("sail") && !Has("propel_water"))
                yield return C("風や流れの中に置く", Part("wind_turbine", "water_wheel") ? "使う電気をまかなえるか" : "後ろの風を 3 m/s 以下にできるか", FieldCatalog.WindSite,
                    M("power_site", ("windMps", 5f), ("streamMps", 1f), ("hours", 8f), ("useWh", FieldParts.Sum(dna, "powerW", "wind_turbine", "water_wheel") < 4f ? 1f : 10f)));
            // 暮らし
            if (Has("heat_cook"))
            {
                bool small = Par("heat_cook", "powerW", 500f) < 50f;
                float target = Mathf.Max(30f, Mathf.Floor(Mathf.Min(small ? 40f : 75f, Par("heat_cook", "targetC", 180f) - 5f) / 5f) * 5f);
                yield return C("温めて調理する", $"焦がさず、15 分以内に {target:0} °C にできるか", FieldCatalog.CookFood,
                    M("food", ("massKg", small ? 0.2f : 0.5f), ("startC", 20f), ("targetC", target)));
            }
            else if (Part("range_hood", "heat_store", "ice_pack"))
                yield return C(Part("range_hood") ? "湯気を吸い込む" : "温度がもつ時間", Part("range_hood") ? "調理の湯気を吸い切れる風量か" : "蓄熱材・保冷剤が 2 時間以上もつか", FieldCatalog.CookFood,
                    M("food", ("massKg", 0.5f), ("startC", 20f), ("targetC", 75f)));
            if (Has("magnify") || Has("soften_light") || Part("braille_display", "mirror", "diffuser", "lampshade", "lens"))
                yield return C("読む・見る", Has("magnify") ? "視力 0.4 で 3 mm の文字が読めるか" : "まぶしくなく、本が読める明るさか", FieldCatalog.ReadText,
                    M("reading", ("charMm", 3f), ("distanceM", 0.4f), ("roomLux", 100f), ("eyesight", Has("magnify") ? 0.4f : 0.7f)));
            if (Has("store_sort") || Has("lock_access") || Part("basket", "pill_case", "divider", "code_lock", "ic_tag", "trash_bin"))
            {
                bool pill = Part("pill_case");
                float n = pill ? Mathf.Clamp(Mathf.Round(FieldParts.Sum(dna, "slots", "pill_case")), 1f, 200f) : Has("lock_access") || Part("code_lock") ? 4f : 12f;
                yield return C("しまう・取り出す", $"{n:0} 個が入り、5 秒以内に取り出せるか", FieldCatalog.PutTake,
                    M("shelf_use", ("itemCount", n), ("itemSizeM", pill ? 0.01f : 0.05f), ("shelfM", 1f), ("userCm", 160f)));
            }
            if (Has("wash") || Has("dry"))
            {
                float w = Par("wash", "waterL", 8f);
                float kg = !Has("wash") ? (Part("hanger", "drying_rod") ? 1f : 0.2f) : w >= 8f ? 1f : w >= 4f ? 0.5f : w >= 1.6f ? 0.2f : w >= 0.8f ? 0.1f : 0.05f;
                yield return C("洗って乾かす", (Has("wash") ? "汚れを 8 割以上落とせるか" : "") + (Has("wash") && Has("dry") ? "、" : "") + (Has("dry") ? "5 時間以内に乾くか" : ""), FieldCatalog.WashDry,
                    M("laundry", ("clothKg", kg), ("dirt", 3f), ("airC", 20f), ("humidityPct", 60f)));
            }
            bool green = Has("grow") || Part("potting_soil", "hydro_tray"), animal = Part("pet_bowl", "pet_collar", "pet_leash", "perch");
            if (green || animal)
            {
                float store = Has("grow") ? Par("grow", "waterStoreL", 2f) : FieldParts.Sum(dna, "waterL", "potting_soil", "hydro_tray");
                float strong = FieldParts.Of(dna, "pet_collar", "pet_leash").Select(p => FieldParts.Spec(p, "forceN") ?? 0f).DefaultIfEmpty(0f).Max();
                yield return C("留守のあいだ世話をする", $"3 日間、{(green ? "植物の水" : "")}{(green && animal ? "と" : "")}{(animal ? "ペットの水とえさ" : "")}がもつか", FieldCatalog.AwayCare,
                    M("away", ("days", 3f), ("plants", !green ? 0f : store < 1f ? 1f : store < 3f ? 2f : 4f), ("plantMl", 100f), ("petKg", !animal ? 0f : Part("perch") ? 0.1f : strong >= 800f ? 10f : 4f)));
            }
            // 体と安全
            if (Has("assist_motion") || Part("shoulder_pad"))
                yield return C("荷物を持って腰を曲げる", Has("assist_motion") ? "腰の負担を 1 割以上減らせるか" : "肩が痛くならない圧力か", FieldCatalog.BodyMove,
                    M("posture", ("liftKg", Has("assist_motion") ? 20f : 10f), ("bodyKg", 65f)));
            if (Has("prevent_slip") || Has("support_lean") || Part("joint_pad", "anti_slip_sheet", "cane_tip", "handrail"))
                yield return C("すべる・寄りかかる", Has("support_lean") ? "外れず壊れずに支えられるか" : "ぬれた床ですべらずに歩けるか", FieldCatalog.SlipLean,
                    M("slip_floor", ("wet", 1f), ("slopeDeg", 3f), ("pushN", FieldParts.Target(dna, "support_lean")?.Type == "fence" ? 300f : 500f), ("bodyKg", 65f)));
            if (Has("block_sound"))
                yield return C("音をさえぎる", "85 dB の音を 70 dB 以下にできるか", FieldCatalog.SoundBlock,
                    M("noise_source", ("levelDb", 85f), ("hz", 500f)));
            // 遊ぶ
            if (Has("play_tone") || Has("play_control") || Part("swing_seat"))
                yield return C("鳴らす・遊ぶ", Has("play_tone") ? "音の高さが合い、2 m 先で聞こえるか" : Part("swing_seat") ? "乗る人の重さを支えられるか" : "押してからの遅れを感じないか", FieldCatalog.PlaySound,
                    M("play", ("listenerM", 2f), ("bpm", 120f), ("playerKg", Part("swing_seat") && FieldParts.Of(dna, "swing_seat").Max(p => FieldParts.Spec(p, "loadKg") ?? 50f) <= 25f ? 10f : 25f)));
            // つくり
            if (Has("spring_drive") || Has("soft_stop") || Part(FieldCatalog.LifeTypes))
                yield return C("くり返し動かす", Has("spring_drive") ? "1 回巻いて 30 秒動くか、3 年もつか" : Has("soft_stop") ? "ゆっくり閉まるか、3 年もつか" : "動く部品が 3 年もつか", FieldCatalog.RepeatMotion,
                    M("cycles", ("perDay", 10f), ("years", 3f)));
            if (Has("protect_circuit") || Part(FieldCatalog.CurrentParts) || Part("antenna"))
                yield return C("電気をつないで確かめる", "流せる電流に収まるか、すぐ切れるか", FieldCatalog.ElectricCheck,
                    M("circuit", ("cableM", 1f), ("extraW", 0f)));
        }
    }
}
