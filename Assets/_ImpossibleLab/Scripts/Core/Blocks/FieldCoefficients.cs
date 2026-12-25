namespace ImpossibleLab.Core
{
    /// <summary>分野の実験 15 種類の係数（2026-12-25。BlockCoefficients.All に足す。説明は docs/blocks.md 18章）。</summary>
    public static class FieldCoefficients
    {
        static RealityCoefficient C(string id, string label, string unit, float value, float min, float max, string status, string source) =>
            new RealityCoefficient { Id = id, LabelJa = label, Unit = unit, Value = value, Min = min, Max = max, Status = status, Source = source };

        public static readonly RealityCoefficient[] All =
        {
            // くり返し動かす
            C("springEfficiency", "ぜんまいの効率", "", 0.6f, 0.4f, 0.8f, "estimate", "歯車とまさつで減る分の目安（要調査）"),
            C("slamLimitMps", "手に当たっても痛くない閉まる速さの目安", "m/s", 0.3f, 0.2f, 0.5f, "tuning", "引き出しやふたのソフトクローズの速さの目安（調整用の仮定）"),
            // 体を動かす
            C("upperBodyShare", "上半身の重さの割合", "", 0.5f, 0.45f, 0.65f, "literature", "頭・腕・胴の重さは体重の約 5〜6 割（人体の部分の重さの表）。腰より上として 0.5"),
            C("upperBodyArmM", "前かがみのときの、腰から上半身の重心までの横の距離", "m", 0.2f, 0.1f, 0.28f, "estimate", "約 45° 前に曲げたとき（要調査）"),
            C("liftArmM", "腰から持つ物までの横の距離", "m", 0.4f, 0.25f, 0.6f, "literature", "NIOSH の持ち上げの式で扱う横の距離 25〜63 cm の中ほど"),
            C("backMuscleArmM", "背骨から背中の筋肉までの距離", "m", 0.055f, 0.05f, 0.07f, "literature", "腰の力学の本で 5〜6 cm"),
            C("backLimitN", "腰を押しつぶす力の目安", "N", 3400f, 3400f, 6400f, "standard", "NIOSH（1981）の活動限界 3400 N"),
            C("assistArmM", "助ける力の、背骨からの距離", "m", 0.12f, 0.08f, 0.2f, "estimate", "背中に沿うゴムや骨組みの位置の目安（要調査）"),
            C("backStrokeM", "かがむときに背中が伸びる長さ", "m", 0.2f, 0.1f, 0.3f, "estimate", "この長さより短い動きでは、かがみ始めだけ助ける（要調査）"),
            C("skinPressureKPa", "長く当てても痛くない圧力の目安", "kPa", 14f, 4f, 20f, "literature", "リュックの肩ひもの研究で、肌の血の流れが悪くなる目安として約 14 kPa"),
            // 水
            C("pondWaveLengthM", "池の波の長さ", "m", 2f, 1f, 5f, "tuning", "小さな池の波（調整用の仮定）"),
            C("hullDrag", "水の抵抗係数（箱に近い船の形）", "", 0.5f, 0.2f, 1f, "estimate", "丸い前の形 0.2〜箱 1.0 の間（要調査）"),
            C("screwEfficiency", "水中スクリューの効率", "", 0.4f, 0.2f, 0.6f, "estimate", "小さなスクリューの目安（要調査）"),
            C("rudderLift", "かじの力の係数", "", 1f, 0.6f, 1.2f, "estimate", "大きく切ったときの平たい板の目安（要調査）"),
            C("filterRatedTurbidity", "ろ過の寿命を決めたにごり", "度", 20f, 2f, 40f, "tuning", "品番の寿命は、にごり 20 度の水での量とみなす（調整用の仮定）"),
            C("clearTargetNtu", "水道水のにごりの基準", "度", 2f, 1f, 2f, "standard", "水道法の水質基準：濁度 2 度以下（目安の値）"),
            // 空
            C("chuteDrag", "パラシュートの抵抗係数", "", 1.3f, 0.75f, 1.5f, "literature", "丸いパラシュート 0.75〜1.5（NASA の模型ロケットの資料は 1.75 まで）"),
            C("wingLift", "翼の揚力係数", "", 0.8f, 0.5f, 1.2f, "estimate", "ゆっくり飛ぶ小さな翼の目安（要調査）"),
            C("glideRatio", "滑空比（前へ進む長さ ÷ 沈む高さ）", "", 6f, 3f, 12f, "estimate", "小さな模型の翼の目安（要調査）"),
            C("landingLimitMps", "荷物を降ろす速さの目安", "m/s", 5f, 3f, 7f, "estimate", "人の丸いパラシュートの着地が約 5〜6 m/s（要調査）"),
            C("tailVolumeMin", "尾翼の効きの目安", "", 0.03f, 0.02f, 0.05f, "literature", "垂直尾翼の容積比の目安 0.02〜0.05（模型飛行機の設計の本）"),
            // 風や流れ
            C("noVaneShare", "風向き板が無いとき、風を向いている割合", "", 0.5f, 0.3f, 0.8f, "tuning", "風の向きが変わる場所での仮定（調整用の仮定）"),
            C("waterWheelEfficiency", "水車の効率", "", 0.3f, 0.2f, 0.5f, "estimate", "流れに置く小さな水車の目安（要調査）"),
            C("shieldLeak", "風よけの後ろに残る風の割合", "", 0.35f, 0.2f, 0.6f, "estimate", "すき間のない板のすぐ後ろの目安（要調査）"),
            // 料理
            C("cookEfficiency", "熱が中身に届く割合", "", 0.75f, 0.6f, 0.9f, "literature", "電熱 70〜75%、IH 85% 前後（米国エネルギー省の調査の範囲）"),
            C("foodHeatJkgK", "食べ物を 1 kg・1 ℃ 温める熱", "J/kgK", 3700f, 2500f, 4186f, "literature", "水分の多い食べ物 3500〜4000、水 4186"),
            C("potLossWK", "鍋から逃げる熱", "W/K", 1.5f, 0.8f, 3f, "estimate", "ふたの無い直径 18 cm の鍋の目安（要調査）"),
            C("lidLossShare", "ふたをしたときに逃げる熱の割合", "", 0.5f, 0.3f, 0.7f, "estimate", "蒸気が逃げない分（要調査）"),
            C("unevenCPerWcm2", "底の 1 cm² あたり 1 W のときの、上と下の温度差", "℃", 12f, 5f, 25f, "tuning", "混ぜないとろみのある物の目安（調整用の仮定）"),
            C("scorchC", "焦げ始める温度", "℃", 160f, 140f, 180f, "literature", "食べ物が茶色くなる反応が進む温度 140〜165 ℃"),
            C("hoodCaptureMs", "湯気をつかまえる風速", "m/s", 0.3f, 0.25f, 0.5f, "literature", "換気フードの面の風速の目安 0.25〜0.5 m/s"),
            C("boxLossBare", "断熱の無い箱の熱の通りやすさ", "W/m²K", 5f, 3f, 8f, "estimate", "薄い樹脂の箱の目安（要調査）"),
            C("boxLossInsulated", "断熱した箱の熱の通りやすさ", "W/m²K", 1f, 0.5f, 2f, "estimate", "厚み 3 cm の発泡材の目安（要調査）"),
            // 読む
            C("readComfort", "らくに読める大きさの、見分けられる大きさに対する倍率", "", 2.5f, 2f, 3f, "literature", "読書の研究で、見分けられる大きさの 2〜3 倍がらくに読める"),
            C("glareLimitNits", "まぶしく感じにくい、光る面の明るさの目安", "cd/m²", 3000f, 1500f, 10000f, "standard", "EN 12464-1：画面を使う場所の照明器具の 65° 以上の輝度 3000 cd/m² 以下"),
            C("readLuxTarget", "読むのに要る明るさの目安", "lx", 500f, 300f, 750f, "standard", "JIS Z 9110：読書 500 lx"),
            C("brailleCellMm", "点字 1 マスの幅", "mm", 6.4f, 6f, 6.6f, "literature", "市販の点字表示のマスの間隔は約 6〜6.5 mm"),
            // 電気
            C("cableAPerMm2", "電線 1 mm² に流す電流", "A", 6f, 4f, 10f, "estimate", "短い配線の目安（要調査）"),
            C("copperOhmMm2M", "銅の抵抗", "Ω·mm²/m", 0.0175f, 0.0168f, 0.0185f, "standard", "20 ℃ の銅"),
            C("batteryOhm", "電池と端子の抵抗", "Ω", 0.05f, 0.02f, 0.2f, "estimate", "小さなリチウムイオン電池の目安（要調査）"),
            // 1日使う：風車・水車（置く場所の条件が無いときの、ふだんの風と流れ）
            C("dailyWindMps", "地上のふだんの風速", "m/s", 3f, 1.5f, 5f, "estimate", "日本の平地の年の平均は 2〜4 m/s ほど（要調査）"),
            C("dailyStreamMps", "小さな川のふだんの流れ", "m/s", 0.5f, 0.2f, 1f, "estimate", "要調査"),
            C("dailyFlowHours", "1日に風や流れがある時間", "時間", 8f, 4f, 24f, "tuning", "調整用の仮定"),
            // しまう
            C("reachRatio", "身長に対する、らくに手が届く高さの割合", "", 1.2f, 1.15f, 1.25f, "literature", "上に伸ばした手先の高さは身長の約 1.25 倍"),
            C("packRatio", "箱に物を詰められる割合", "", 0.6f, 0.5f, 0.74f, "estimate", "そろえずに入れたときの目安（要調査）"),
            C("reachSec", "手を伸ばして取る時間", "秒", 1.5f, 1f, 2.5f, "estimate", "要調査"),
            C("searchSecPerItem", "物を 1 個見分ける時間", "秒", 0.4f, 0.2f, 0.8f, "literature", "目で探す研究で 1 個あたり 0.2〜0.5 秒ほど"),
            // すべる
            C("walkFrictionNeed", "歩くのに要るまさつの目安", "", 0.4f, 0.3f, 0.5f, "standard", "床のすべり抵抗係数 C.S.R 0.4 以上（国や自治体の福祉のまちづくりの指針）"),
            C("dryFrictionGain", "乾いた床でのまさつの倍率", "", 1.2f, 1.1f, 1.6f, "estimate", "ぬれた床の値からの目安（要調査）"),
            C("hipStiffnessKNm", "腰の横の、体のやわらかさ", "kN/m", 71f, 50f, 90f, "literature", "転倒の研究で約 71 kN/m"),
            C("hipFallMs", "立った高さから転んで、腰が床に当たる速さ", "m/s", 2.6f, 2f, 3.2f, "literature", "転倒の研究で 2〜3 m/s"),
            C("hipLimitKN", "お年寄りの腰の骨が折れ始める力の目安", "kN", 3.5f, 2f, 4.2f, "literature", "高齢者の大腿骨の研究で平均 3〜4 kN。人による差が大きい"),
            C("beltG", "安全ベルトが耐える加速度", "g", 5f, 3f, 20f, "tuning", "急に止まったときの仮定（調整用の仮定）"),
            // 音
            C("quietTargetDb", "一日聞いても耳に負担の少ない大きさの目安", "dB", 70f, 60f, 75f, "standard", "WHO・米国環境保護庁：24 時間の平均 70 dB 以下"),
            // 洗う
            C("washRate", "1 分で汚れが落ちる速さ", "/分", 0.12f, 0.05f, 0.2f, "tuning", "ドラムで 20 分洗って約 9 割落ちるように決めた（調整用の仮定）"),
            C("washWaterPerKg", "布 1 kg を洗うのに要る水", "L/kg", 8f, 5f, 15f, "estimate", "ドラム式の洗濯機の目安（要調査）"),
            C("clothAreaPerKg", "干した布 1 kg の、乾く面の広さ", "m²/kg", 5f, 2.5f, 10f, "estimate", "200 g/m² の布の両面の半分が空気に触れるとした（要調査）"),
            C("wetCoolingShare", "布が蒸発で冷える分の割合", "", 0.4f, 0.3f, 0.6f, "estimate", "ぬれた布は気温より低くなる（要調査）"),
            C("dryLimitHours", "におわないうちに乾く時間の目安", "時間", 5f, 4f, 6f, "literature", "生乾きのにおいの菌が増える前の目安として 5 時間"),
            // 世話
            C("petWaterMlKg", "犬・猫が 1 日に飲む水（体重 1 kg あたり）", "mL", 50f, 40f, 70f, "literature", "犬・猫の飼い方の資料で 1 kg あたり 40〜70 mL"),
            C("petFeedGKg", "犬・猫が 1 日に食べるえさ（体重 1 kg あたり）", "g", 15f, 10f, 25f, "estimate", "乾いたえさの袋の表の目安（要調査）"),
            C("feedKgPerL", "乾いたえさ 1 L の重さ", "kg", 0.4f, 0.35f, 0.5f, "estimate", "要調査"),
            C("winterSunWm2", "冬の昼の日ざし", "W/m²", 300f, 100f, 500f, "estimate", "晴れた冬の昼の平均の目安（要調査）"),
            C("greenhouseLoss", "温室のカバーの熱の通りやすさ", "W/m²K", 6f, 4f, 8f, "literature", "1 枚のビニールの温室で 6 W/m²K 前後"),
            C("leashPullG", "ペットが引く力（体重の何倍か）", "", 2f, 1f, 3f, "estimate", "急に走り出したときの目安（要調査）"),
            // 遊ぶ
            C("toneBaseDb", "1 N で鳴らしたときの 1 m での音", "dB", 60f, 50f, 70f, "tuning", "小さな楽器の仮定（調整用の仮定）"),
            C("swingLoadFactor", "ブランコがゆれるときに増える重さの倍率", "", 2f, 1.5f, 3f, "literature", "いちばん下で約 2 倍になる（45° まで振ったとき 1.6 倍、余裕を見て 2）"),
        };
    }
}
