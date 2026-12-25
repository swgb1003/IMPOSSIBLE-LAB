using System.Collections.Generic;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>確かめるべき法律の 1 行。合否は出さない（アプリは法律に合うかを判断しない）。</summary>
    public sealed class LegalItem
    {
        /// <summary>radio / pse_plug / pse_battery / drone / drone_light / worn_flight / road_robot / road_ride / bicycle / helmet</summary>
        public string Id = "";
        /// <summary>法律の名前（例：電波法）。</summary>
        public string Law = "";
        /// <summary>この発明で当てはまる理由（部品や取り付け位置）。</summary>
        public string Why = "";
        /// <summary>確かめること。</summary>
        public string Check = "";
        /// <summary>確かめた資料（役所の資料など）。</summary>
        public string Source = "";
    }

    /// <summary>
    /// 部品・機能・取り付け位置から、確かめるべき法律を並べる（2026-12-07。SERVICE_READINESS 114）。
    /// 合否は出さず、「当たるかを確かめる」ことだけを示す。書いてある決まりは、出典の役所の資料で 2026-12-07 に確かめたものだけ。
    /// 法律の名前は日本のもの。ゲーム・教育向けの目安で、法律の相談の代わりにはならない。
    /// </summary>
    public static class LegalChecklist
    {
        /// <summary>無人航空機の登録が要る重さ（機体とバッテリーの合計。国土交通省、2022-06-20 から）。</summary>
        public const float DroneRegisterKg = 0.1f;

        public static List<LegalItem> For(InventionDna dna)
        {
            var list = new List<LegalItem>();
            if (dna == null) return list;
            string Names(System.Func<PartSpec, bool> f, int max = 2)
            {
                var names = dna.Parts.Where(f).Select(p => PartNames.Label(dna, p)).Distinct().ToList();
                return names.Count <= max ? string.Join("・", names) : string.Join("・", names.Take(max)) + $" ほか {names.Count - max} 点";
            }
            bool HasPart(string type) => dna.Parts.Any(p => p.Type == type);
            bool HasBehavior(string type) => dna.FindBehavior(type) != null;

            // 電波法：電波を出す無線の部品
            if (HasPart("radio") || HasBehavior("notify_phone"))
                list.Add(new LegalItem
                {
                    Id = "radio", Law = "電波法",
                    Why = HasPart("radio") ? $"{Names(p => p.Type == "radio")}が電波を出す" : "スマホに無線で知らせる",
                    Check = "技適マークの付いた無線モジュールを使う。改造すると証明は無効になる",
                    Source = "電波法 第38条の6・第38条の24・第38条の33（総務省）",
                });

            // 電気用品安全法：コンセントにつなぐ・リチウムイオン電池
            if (HasPart("power_plug"))
                list.Add(new LegalItem
                {
                    Id = "pse_plug", Law = "電気用品安全法",
                    Why = "コンセントにつなぐ",
                    Check = "電気用品の品目に当たる物は、PSE マークを付けないと売れない",
                    Source = "電気用品安全法（経済産業省）",
                });
            if (HasPart("battery"))
                list.Add(new LegalItem
                {
                    Id = "pse_battery", Law = "電気用品安全法・電池",
                    Why = "電池を使う",
                    Check = "400 Wh/L 以上のリチウムイオン電池は、電気用品に当たる",
                    Source = "電気用品安全法 リチウムイオン蓄電池の FAQ（経済産業省）",
                });

            // 航空法：空中に浮かぶ物（体に付けて人が飛ぶ物は別に扱う）
            bool flying = CheckModels.WhyNot("flying", dna) == null;
            bool worn = CheckModels.WornOnBody(dna);
            if (flying && worn)
                list.Add(new LegalItem
                {
                    Id = "worn_flight", Law = "航空法",
                    Why = $"{LabCatalog.Mount(dna.Mount)?.LabelJa ?? dna.Mount}に付けて浮かぶ",
                    Check = "人が身に付けて飛ぶ物の扱いを、国土交通省に確かめる",
                    Source = "航空法（国土交通省）",
                });
            else if (flying)
            {
                float kg = MassModel.TotalKg(dna);
                if (kg >= DroneRegisterKg)
                    list.Add(new LegalItem
                    {
                        Id = "drone", Law = "航空法・無人航空機",
                        Why = $"人が乗らずに浮かぶ・約 {kg:0.00} kg",
                        Check = "100 g 以上は、登録・登録記号の表示・リモート ID が要る。人口集中地区の上空・地上 150 m 以上・空港の周りは許可が要り、人や物から 30 m 離す",
                        Source = "航空法、無人航空機の登録制度・飛行ルール（国土交通省）",
                    });
                else
                    list.Add(new LegalItem
                    {
                        Id = "drone_light", Law = "航空法・100 g 未満の機体",
                        Why = $"人が乗らずに浮かぶ・約 {kg * 1000f:0} g",
                        Check = "登録は要らない。電池を入れた実物の重さと、飛ばす場所の決まりを確かめる",
                        Source = "無人航空機の登録制度（国土交通省）",
                    });
            }

            // 道路交通法：床を走る物（人が乗る・自分で走る）
            bool drives = dna.Mount == "ground" && (HasBehavior("drive") || HasBehavior("follow_user") || HasBehavior("move_forward"));
            bool ridden = HasPart("seat") || HasBehavior("support_body");
            if (drives && ridden)
                list.Add(new LegalItem
                {
                    Id = "road_ride", Law = "道路交通法",
                    Why = "人が乗って走る",
                    Check = "公道を走るなら、原動機付自転車などの区分と決まりを確かめる",
                    Source = "道路交通法（警察庁）",
                });
            else if (drives)
                list.Add(new LegalItem
                {
                    Id = "road_robot", Law = "道路交通法・遠隔操作型小型車",
                    Why = "人が乗らずに走る",
                    Check = "歩道を走らせるなら、長さ 120 cm・幅 70 cm・高さ 120 cm 以下と、公安委員会への届出が要る",
                    Source = "改正道路交通法（警察庁）、自動配送ロボットの資料（経済産業省）",
                });

            // 自転車に付ける物（要望や説明の文に自転車とある）。自転車を吊る・持ち上げてしまう道具（走るときには使わない）は除く（12/07 の評価の h01 で分かった）
            if (Mentions(dna, "自転車") && dna.FindBehavior("hoist") == null && dna.FindBehavior("lift_load") == null)
                list.Add(new LegalItem
                {
                    Id = "bicycle", Law = "都道府県の道路交通規則",
                    Why = "自転車で使う",
                    Check = "積み荷の大きさと運転のしかたの決まりを確かめる",
                    Source = "道路交通法と、各都道府県の公安委員会規則",
                });

            // 消費生活用製品安全法：乗車用ヘルメット
            if (HasPart("helmet_shell"))
                list.Add(new LegalItem
                {
                    Id = "helmet", Law = "消費生活用製品安全法",
                    Why = "ヘルメットの殻を使う",
                    Check = "バイク・原付用に売るなら、PSC マークが要る",
                    Source = "消費生活用製品安全法（経済産業省）",
                });
            return list;
        }

        /// <summary>名前・目的・概要・使う人・要望の文のどれかに、その言葉があるか。</summary>
        static bool Mentions(InventionDna dna, string word) =>
            new[] { dna.Name, dna.Purpose, dna.Overview, dna.Users }.Any(s => !string.IsNullOrEmpty(s) && s.Contains(word))
            || dna.FunctionMap.Any(n => (n.Need ?? "").Contains(word) || (n.Note ?? "").Contains(word));

        static readonly string[] LegalWords = { "法律", "法令", "許可", "免許", "規則", "航空法", "電波法", "道路交通法", "道交法", "安全法", "技適", "PSE", "PSC" };

        /// <summary>法律に関わる要望か（要望の文か、確かめられない理由に、法律・許可・免許などの言葉がある。「方法」は含めない）。</summary>
        public static bool IsLegalNeed(FunctionNeed n) =>
            n != null && new[] { n.Need, n.Note }.Any(s => !string.IsNullOrEmpty(s) && LegalWords.Any(s.Contains));
    }
}
