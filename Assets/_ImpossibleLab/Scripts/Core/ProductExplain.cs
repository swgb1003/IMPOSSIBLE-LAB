using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 製品の説明（概要・部品の役割・しくみ）を返す。設計に書かれた文（AI・見本）を優先し、無いときは部品と機能の対応から定型文を作る。
    /// 定型文かどうかを返すので、画面ではそれを示す（AI が書いたように見せない）。
    /// </summary>
    public static class ProductExplain
    {
        public readonly struct Text
        {
            public readonly string Value;
            /// <summary>設計に書かれていない（部品の種類・機能から作った）文。</summary>
            public readonly bool Derived;
            public Text(string value, bool derived) { Value = value ?? ""; Derived = derived; }
        }

        /// <summary>部品の種類ごとの一般的な役割。</summary>
        static readonly Dictionary<string, string> TypeRole = new Dictionary<string, string>
        {
            ["body"] = "部品をまとめて支える本体",
            ["wheel"] = "床の上を走って移動するための車輪",
            ["container"] = "荷物を入れて運ぶ格納部",
            ["sensor"] = "まわりの様子や人の位置を感じ取る",
            ["arm"] = "物に手を伸ばして動かすアーム",
            ["canopy"] = "雨や日差しをさえぎる覆い",
            ["thruster"] = "空気を押し出して浮く力・進む力を出す",
            ["stabilizer"] = "傾きや揺れを抑えて姿勢を保つ",
            ["connector"] = "部品どうしをつなぐ",
            ["frame"] = "形を支える骨組み",
            ["panel"] = "面をふさいだり、物を載せたりする板",
            ["light"] = "光を出して照らす・知らせる",
            ["heater"] = "熱を出して温める",
            ["cooler"] = "熱を逃がして冷やす",
            ["motor"] = "関節や部品を動かすモーター",
            ["gripper"] = "物をつかんで持つ",
            ["cushion"] = "ぶつかったときの衝撃をやわらげる",
            ["battery"] = "電気をためて各部に送る",
            ["solar"] = "光から電気をつくる",
            ["speaker"] = "音を出して知らせる",
            ["strap"] = "体や物に取り付ける",
            ["shoe"] = "足にはいて歩く靴",
            // ↓ 部品 110 種類（2026-12-25、ArtSource/data/parts_200*.py から書き出し。手で直さない）
            ["cam"] = "回る動きを、押して戻す動きに変える",
            ["crank"] = "回す動きと、行ったり来たりの動きを入れ替える",
            ["lead_screw"] = "回す動きを、まっすぐ押す力に変える",
            ["ratchet"] = "片方向にだけ回り、逆戻りを止める",
            ["clutch"] = "回る力をつないだり、切ったりする",
            ["damper"] = "動きにブレーキをかけて、ゆっくりにする",
            ["flywheel"] = "回る勢いをためて、動きのむらをならす",
            ["universal_joint"] = "角度のついた 2 本の軸をつないで回す",
            ["bearing"] = "回る軸を支えて、まさつを減らす",
            ["mainspring"] = "巻いた力をためて、電気なしで動かす",
            ["air_muscle"] = "空気を入れると縮んで、体の動きを引っぱって助ける",
            ["sma_wire"] = "電気で温めると縮む細い線",
            ["air_cylinder"] = "空気の力で、まっすぐ強く押す",
            ["power_band"] = "伸ばすと力がたまり、立つ・持ち上げる動きを助ける",
            ["joint_brace"] = "ひざやひじを包んで支える",
            ["exo_frame"] = "体に沿って荷重を床や腰に逃がす骨組み",
            ["lumbar_belt"] = "腰をしめて支え、腰の負担を減らす",
            ["cane_tip"] = "つえや脚の先に付けて、すべりとがたつきを止める",
            ["shoulder_pad"] = "肩にかかる重さを広く分ける",
            ["float"] = "水に浮いて、上の物を支える",
            ["screw_prop"] = "水を後ろへ押して進む",
            ["rudder_fin"] = "水の中で向きを変える・まっすぐ進む",
            ["anchor"] = "水の底に引っかけて、流されないように止める",
            ["water_wheel"] = "水の流れで回って、力や電気を作る",
            ["rain_gutter"] = "雨水を集めて、流す所を決める",
            ["water_filter"] = "水のにごりやにおいを取る",
            ["faucet_adapter"] = "蛇口とホースや部品をつなぐ",
            ["shower_head"] = "水を細かく分けて、広くやさしく出す",
            ["absorb_mat"] = "水を吸い取って、ぬれを広げない",
            ["wing"] = "風を受けて、上向きの力を作る",
            ["tail_fin"] = "飛ぶ向きをまっすぐに保つ",
            ["parachute"] = "空気をためて、ゆっくり降ろす",
            ["sail"] = "風を受けて、進む力にする",
            ["wind_turbine"] = "風で回って、電気を作る",
            ["prop_guard"] = "回る羽根に、指や物が当たらないように囲む",
            ["landing_leg"] = "降りたときの衝撃を受けて、倒れずに立つ",
            ["wind_vane"] = "風の来る方へ向きを変える",
            ["windshield"] = "風をさえぎって、体や火や音を守る",
            ["hot_plate"] = "上に置いた物を温めて焼く",
            ["induction_coil"] = "鉄の鍋だけを、火を使わずに速く温める",
            ["steam_maker"] = "水を蒸気にして、蒸す・しわを取る",
            ["stirrer"] = "液体や具を、焦げないように混ぜ続ける",
            ["pot"] = "食べ物や水を入れて温める",
            ["thermostat"] = "決めた温度で、熱を入れたり切ったりする",
            ["heat_store"] = "熱をためて、電気が無くてもゆっくり温める",
            ["ice_pack"] = "凍らせて、まわりを冷やす",
            ["range_hood"] = "煙や湯気を吸い込んで、外へ出す",
            ["lens"] = "光を集めて、物を大きく見せる",
            ["mirror"] = "見えない所を映す・光の向きを変える",
            ["diffuser"] = "光を広げて、まぶしさをやわらげる",
            ["color_filter"] = "決めた色の光だけを通す",
            ["optical_fiber"] = "光を細い線で、曲がった先まで運ぶ",
            ["braille_display"] = "小さなピンを上げ下げして、文字を指で読ませる",
            ["dimming_film"] = "電気で、透明とくもりを切り替える",
            ["lampshade"] = "光の広がる向きを決めて、まぶしさを隠す",
            ["sign_plate"] = "文字や印で、使い方や場所を伝える",
            ["control_board"] = "センサーを読んで、モーターや光を順番に動かす",
            ["motor_driver"] = "モーターへ流す電気を調整して、速さと向きを変える",
            ["relay"] = "小さな電気で、大きな電気を入れ切りする",
            ["fuse"] = "電気が流れすぎたら切れて、火事を防ぐ",
            ["voltage_converter"] = "電池の電圧を、部品に合う電圧へ変える",
            ["charge_controller"] = "電池を安全な速さで充電し、満タンで止める",
            ["cable"] = "部品どうしへ電気や信号を送る線",
            ["antenna"] = "電波を遠くまで飛ばす・受け取る",
            ["emergency_stop"] = "危ないときに押すと、すぐに電気を切る",
            ["memory_card"] = "測った値や音を保存する",
            ["lid"] = "開け閉めして、中身を守る",
            ["sliding_door"] = "横にすべらせて開け閉めする",
            ["shutter"] = "巻き上げて開ける板",
            ["zipper"] = "布の口を閉じたり開いたりする",
            ["divider"] = "箱の中を区切って、物を分ける",
            ["pill_case"] = "飲む薬を、曜日や時間で分けておく",
            ["code_lock"] = "番号が合ったときだけ開く",
            ["basket"] = "物を入れて、持ち運ぶ・しまう",
            ["ic_tag"] = "近づけると、だれの・何の物かが分かる",
            ["anti_slip_sheet"] = "足元や物が、すべらないようにする",
            ["handrail"] = "つかまって、立つ・歩くのを助ける",
            ["fence"] = "入ってはいけない所を囲む",
            ["safety_belt"] = "体を留めて、落ちたり投げ出されたりするのを防ぐ",
            ["joint_pad"] = "転んだときに、ひざやひじを守る",
            ["goggles"] = "ほこりや水、飛んでくる物から目を守る",
            ["earmuff"] = "大きな音から耳を守る",
            ["sound_panel"] = "音を吸って、外へもれにくくする",
            ["face_mask"] = "細かいほこりを、吸い込まないようにする",
            ["emergency_bell"] = "大きな音で、危険を知らせる",
            ["sponge"] = "こすって汚れを落とす",
            ["sticky_roller"] = "転がして、ほこりや毛を取る",
            ["hanger"] = "服の形を保って、つるして乾かす",
            ["drying_rod"] = "洗濯物をかけて、風を通す",
            ["rotary_drum"] = "中の物を回して、洗う・乾かす・混ぜる",
            ["wringer"] = "布の水をしぼり出す",
            ["desiccant"] = "空気の湿り気を吸い取る",
            ["trash_bin"] = "ごみをためて、においを閉じこめる",
            ["plant_stake"] = "植物の茎を支えて、倒れないようにする",
            ["greenhouse_cover"] = "中を暖かく保って、寒さから植物を守る",
            ["potting_soil"] = "植物の根を張らせて、水と養分をためる",
            ["seeder"] = "種を同じ間隔で落とす",
            ["hydro_tray"] = "土を使わず、水と肥料で野菜を育てる",
            ["pet_bowl"] = "ペットのえさや水を入れる",
            ["pet_collar"] = "ペットに名札やセンサーを付ける",
            ["pet_leash"] = "散歩のとき、ペットと手をつなぐひも",
            ["perch"] = "鳥や小さな動物が、つかまって休む",
            ["music_string"] = "はじくと震えて、音が鳴る",
            ["keyboard_keys"] = "押した場所で、音の高さを変える",
            ["drum_skin"] = "たたくと響く、張った皮",
            ["bell"] = "ゆれると鳴って、場所や動きを知らせる",
            ["toy_block"] = "組み合わせて形を作って遊ぶ",
            ["ball"] = "転がす・投げる・弾ませる",
            ["swing_seat"] = "つるして、ゆれて遊ぶ",
            ["joystick"] = "倒した向きと強さで、機械を動かす",
            // ↑ 部品 110 種類
        };

        public static Text Overview(InventionDna dna)
        {
            if (!string.IsNullOrEmpty(dna.Overview)) return new Text(Plain(dna.Overview), false);
            return new Text(Plain(dna.Purpose), string.IsNullOrEmpty(dna.Purpose));
        }

        static readonly Regex Notes = new Regex("（[^（）]*）");
        static readonly Regex AimQuestion = new Regex("か(?:どうか)?を?(?:確かめる|確認する|調べる|テストする|見る|測る)$");
        static readonly Regex AimNoun = new Regex("を(?:確かめる|確認する|調べる)$");

        /// <summary>画面に出す文から、（…）の補足を外す（AI の文にも付くため。2026-12-25）。</summary>
        public static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('（') < 0) return s;
            string t = s, was;
            do { was = t; t = Notes.Replace(t, ""); } while (t != was);
            t = t.Trim();
            return t.Length > 0 ? t : s;
        }

        /// <summary>「確かめる」の欄の文：補足と、欄の名前のくり返しの「〜を確かめる。」を外す（日陰ができるかを確かめる。→ 日陰ができるか）。</summary>
        public static string Aim(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string t = Plain(s).TrimEnd('。', ' ');
            return AimNoun.Replace(AimQuestion.Replace(t, "か"), "");
        }

        /// <summary>この部品を対象にする機能の名前（無ければ空）。</summary>
        public static List<string> BehaviorsOf(InventionDna dna, PartSpec part) =>
            dna.Behaviors.Where(b => b.TargetPart == part.Id).Select(b => LabCatalog.Behavior(b.Type)?.LabelJa ?? b.Type).ToList();

        public static Text Role(InventionDna dna, PartSpec part)
        {
            if (!string.IsNullOrEmpty(part.Role)) return new Text(Plain(part.Role), false);
            string typeRole = TypeRole.TryGetValue(part.Type, out var t) ? t : (LabCatalog.Part(part.Type)?.LabelJa ?? part.Type);
            // 走る機能を受け持つモーターは車輪を回す（関節のモーターと区別する）
            if (part.Type == "motor" && part.Joint == null && dna.Behaviors.Any(b => b.Type == "drive" && b.TargetPart == part.Id))
                typeRole = "車輪を回すモーター";
            return new Text(typeRole, true);
        }

        /// <summary>しくみ：その要望の機能を、どの部品が受け持つか。設計に文が無ければ、部品の名前だけを出す。</summary>
        public static Text How(InventionDna dna, FunctionNeed need)
        {
            if (!string.IsNullOrEmpty(need.How)) return new Text(Plain(need.How), false);
            if (need.Status != "unverifiable" && need.Blocks.Count == 0 && need.Metrics.Count > 0)
                // しくみだけを書く（確かめ方は発明のページの「まだ確かめていないこと」と実験の記録に出す。2026-12-09）
                return new Text("部品の品番で決まる", true);
            if (need.Status == "unverifiable" || need.Blocks.Count == 0)
                return new Text(dna.Program != null && need.Status == "demonstrated" ? "動きの手順で動く" : "対応する機能がない", true);
            var names = new List<string>();
            foreach (var type in need.Blocks)
            {
                var b = dna.FindBehavior(type);
                var part = b != null && !string.IsNullOrEmpty(b.TargetPart) ? dna.FindPart(b.TargetPart) : null;
                if (part != null) names.Add(PartNames.Label(dna, part));
            }
            if (names.Count == 0) names.AddRange(need.Blocks.Select(t => LabCatalog.Behavior(t)?.LabelJa ?? t));
            return new Text(string.Join("・", names.Distinct()), true);
        }

        /// <summary>部品の種類の名前から、補足の（…）を外す（例：キャノピー（覆い） → キャノピー）。</summary>
        static string Short(string label)
        {
            int i = label.IndexOf('（');
            return i > 0 ? label.Substring(0, i) : label;
        }

        /// <summary>要望の確かめ方の短い名前（設計の確認の画面と同じ言い方）。</summary>
        public static string StatusLabel(string status) =>
            status == "simulated" ? "実験で測る" : status == "simplified" ? "単純化して測る" : status == "demonstrated" ? "動きで見せる" : "確かめられない";
    }
}
