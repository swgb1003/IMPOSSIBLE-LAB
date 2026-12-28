using System.Collections.Generic;
using System.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 機能ブロック（3週目の第1弾）の係数。雨具の係数（reality_model.json）と同じく、値・幅・確度・出典を持つ。
    /// 確度：standard（標準値）/ literature（文献値・要確認）/ estimate（推定・要調査）/ tuning（調整用の仮定）。
    /// 出典の調査は6週目（docs/GENERAL_INVENTION_DESIGN.md 10章）。それまでは estimate / tuning が多い。
    /// 計算式は docs/blocks.md。
    /// </summary>
    public static class BlockCoefficients
    {
        public static readonly RealityCoefficient[] All =
        new RealityCoefficient[] {
            // 6週目（2026-11-11）に出典を調査して更新。詳細は docs/blocks.md 6章
            C("ledEfficacy", "LEDの発光効率", "lm/W", 100f, 60f, 150f, "literature", "米国エネルギー省の調査で市販LED製品の多くが 40〜80 lm/W（2013）、ヘッドランプの製品仕様に 100 lm/W の例。器具の効率は製品差が大きい"),
            C("heaterEfficiency", "加熱部の効率（熱として届く割合）", "", 0.9f, 0.7f, 1.0f, "estimate", "電熱の大半は熱になるが、装着部の外へ逃げる分を見込む（要調査）"),
            C("peltierCop", "冷却部（ペルチェ素子）の成績係数", "", 0.5f, 0.3f, 0.7f, "literature", "熱電冷蔵庫の総説で温度差 20〜25 °C のとき 0.5 未満、素子の選定例で 0.6。温度差が小さいほど高い"),
            C("thermalCapacity", "加温・冷却する範囲の熱容量", "J/K", 600f, 300f, 1200f, "tuning", "衣服の内側の空気と布・皮膚表面の一部をまとめた値（調整用の仮定）"),
            C("thermalLoss", "加温・冷却する範囲の熱損失係数", "W/K", 1.5f, 0.8f, 3f, "tuning", "外気との温度差 1 °C あたりに逃げる熱（調整用の仮定）"),
            C("cushionDamping", "緩衝材の減衰比", "", 0.3f, 0.1f, 0.5f, "tuning", "発泡材の衝撃吸収の目安（調整用の仮定）"),
            C("bottomOutFactor", "緩衝材がつぶれ切ったときの硬さの倍率", "", 50f, 20f, 200f, "tuning", "厚みを使い切ると硬い床に近づく（調整用の仮定）"),
            C("hardSurfaceStiffness", "緩衝材なしで床に当たるときの硬さ", "N/m", 2000000f, 500000f, 5000000f, "tuning", "樹脂の外殻が硬い床に当たる場合の目安（調整用の仮定）"),
            C("gripFriction", "つかみ具の摩擦係数", "", 0.5f, 0.3f, 0.8f, "literature", "ゴムと段ボール（乾燥）0.5〜0.8（Engineering ToolBox の表）。相手の面で大きくばらつくため下限寄りを使う"),
            C("liftEfficiency", "持ち上げ機構の効率", "", 0.6f, 0.4f, 0.8f, "estimate", "モーター＋減速機の効率の代表値（要調査）"),
            C("detectPowerW", "検知センサーの消費電力", "W", 0.5f, 0.1f, 2f, "estimate", "小型の距離センサー・カメラの代表値（要調査）"),
            C("speakerEfficiency", "スピーカーの変換効率（電気→音）", "", 0.003f, 0.001f, 0.01f, "literature", "効率 = 10^((感度 dB − 112) ÷ 10)。感度 82〜92 dB/1W/1m の小型スピーカーで 0.1〜1%（例：87 dB で約 0.3%）"),
            C("backgroundNoiseDb", "周りの騒音", "dB", 55f, 45f, 65f, "literature", "WHO の屋外の生活空間の指針値 55 dB（昼間 16 時間の LAeq、1999）。実際の騒音の測定値ではなく目安"),
            C("audibleMarginDb", "気づくのに必要な騒音との差", "dB", 10f, 5f, 15f, "tuning", "騒音より大きく聞こえれば気づくと仮定（調整用の仮定）"),
            C("lightNoticeNightLx", "夜に光に気づく照度", "lx", 0.00001f, 0.000001f, 0.0001f, "estimate", "暗い所で点の光に気づく照度の目安（要調査）"),
            C("lightNoticeDayLx", "昼に光に気づく照度", "lx", 0.001f, 0.0001f, 0.01f, "estimate", "明るい所で点の光に気づく照度の目安（要調査）"),

            // 6週目：REALITY の共通層（総質量・装着部位の重さの目安）と走行（坂）
            C("shellThicknessM", "部品の外殻の厚み（樹脂・金属・ゴム・ガラス）", "m", 0.002f, 0.001f, 0.004f, "tuning", "部品は中空の殻と仮定し、表面積×厚み×密度で重さを出す（調整用の仮定）"),
            C("fabricArealDensity", "布の面密度", "kg/m²", 0.15f, 0.08f, 0.3f, "estimate", "傘・日よけ用の布の目安（要調査）"),
            C("batteryDensity", "電池の密度", "kg/m³", 2000f, 1500f, 2500f, "estimate", "リチウムイオン電池パックの体積あたりの重さの目安（要調査）"),
            // 8週目：動作プログラムの関節（REALITY の関節の消費電力量）
            C("jointMotorPowerW", "関節を動かす駆動部の電力（動いている間）", "W", 5f, 2f, 15f, "estimate", "小型のギヤードモーター・サーボが動いている間の消費電力の目安（要調査）"),
            C("mountLimitHead", "頭に付ける重さの目安", "kg", 0.5f, 0.3f, 0.6f, "literature", "VRヘッドセット Meta Quest 3 が 515 g、ロード用自転車ヘルメットが 250〜300 g（製品仕様）。長時間の快適さの基準ではない"),
            C("mountLimitBack", "背負う重さの目安", "kg", 6f, 3f, 9f, "literature", "子どものかばんは体重の 10〜15% が目安としてよく引用される（米国小児科学会の名で 5〜20% と幅があり、根拠は限られる）。体重 60 kg の 10%"),
            C("mountLimitWaist", "腰に付ける重さの目安", "kg", 3f, 1.5f, 5f, "estimate", "工具ベルト・ウエストバッグの目安（要調査）"),
            C("mountLimitWrist", "手首に付ける重さの目安", "kg", 0.2f, 0.1f, 0.4f, "estimate", "腕時計・スマートウォッチ（数十 g）より重い装置の目安（要調査）"),
            C("mountLimitHand", "手に持つ重さの目安", "kg", 1f, 0.5f, 2f, "estimate", "片手で持ち続ける道具の目安（要調査）"),
            C("mountLimitFoot", "足（片足）に付ける重さの目安", "kg", 0.5f, 0.3f, 1f, "estimate", "靴（片足 0.3〜0.5 kg 程度）の目安（要調査）"),
            C("rollingResistance", "車輪の転がり抵抗係数", "", 0.02f, 0.01f, 0.08f, "literature", "空気入りタイヤ（舗装路）0.01〜0.015、軟らかいゴムのキャスター 0.06〜0.08（Engineering ToolBox・キャスターの仕様表）"),
            C("driveEfficiency", "走行の駆動効率（モーター＋減速機）", "", 0.6f, 0.4f, 0.8f, "estimate", "持ち上げ機構と同じ代表値（要調査）"),
            C("rampMaxSlopeDeg", "車いす用スロープの最大勾配", "°", 4.76f, 4.76f, 4.76f, "standard", "米国 ADA 基準：1:12（8.33%、約 4.76°）。坂の実験の標準の角度に使う"),
            // 2026-11-27：1日使う（電池の持ち）
            C("solarDerate", "太陽電池の発電の割合（定格に対して）", "", 0.5f, 0.3f, 0.7f, "estimate", "向き・角度・熱・薄い雲で定格より下がる分の目安。体や道具に付けると真上を向き続けないため低めにする（要調査）"),
            // 2026-11-27：確かめる実験（体への負担・雨と寒さ・安全・温度を保つ・取り付けと風・夜道・音・段差。docs/blocks.md 14章）
            C("walkLoadFactor", "歩くときに重さにかかる倍率", "", 1.3f, 1.2f, 1.5f, "estimate", "歩くときの体の上下の揺れ（加速度 ±0.3 g 程度）を重さに上乗せする目安（要調査）"),
            // 2026-12-07：首の付け根を支点にした計算に直したので出し直した（前は 0.5 N·m。重心の横のずれだけで計算していた）
            C("neckMomentLimitNm", "頭に付けた物で首の付け根にかかる力のモーメントの目安", "N·m", 1.02f, 0.6f, 2.0f, "tuning", "515 g の物の重心が目の高さで頭の前 10 cm にあるときの値（首の付け根を支点に、前に傾けた頭・歩くときの倍率で計算。調整用の仮定）。2026-12-07 に目の高さをモデルの目に直して 1.0 → 1.02"),
            C("neckFlexDeg", "スマホを見ながら歩くときの頭の前への傾き", "°", 33f, 33f, 45f, "literature", "スマホを使うときの頭の傾き（垂直から）の中央値 33〜45°（Head flexion angle while using a smartphone, Ergonomics 2015, PubMed 25323467。抄録で確認）。歩きながらの観察でも 33〜38° 程度"),
            C("coldBattery0C", "0 °C での電池の容量の割合", "", 0.8f, 0.7f, 0.9f, "estimate", "リチウムイオン電池は低温で使える容量が下がる（要調査）"),
            C("coldBatteryMinus20C", "−20 °C での電池の容量の割合", "", 0.5f, 0.3f, 0.7f, "estimate", "リチウムイオン電池は低温で使える容量が下がる（要調査）"),
            C("pinchLimitN", "はさまれても耐えられる力（手・指）", "N", 140f, 140f, 140f, "literature", "ISO/TS 15066（協働ロボット）の手・指の準静的な接触力の上限 140 N（要確認）"),
            C("convectionH", "空気への熱伝達率（自然対流）", "W/(m²·K)", 10f, 5f, 25f, "literature", "静かな空気の自然対流の目安 5〜25 W/(m²·K)（伝熱の教科書の代表値）"),
            // 2026-12-07：出典を NITE の資料に直し、1 分を超えて触れる場合の上限（IEC 62368-1）を足した（SERVICE_READINESS 112）
            C("burnLimitC", "長く触れても低温やけどしにくい表面温度", "°C", 43f, 43f, 43f, "literature", "低温やけどは 44 °C で 3〜4 時間以上触れると起きる（NITE の PS マガジン 441 号。『製品と安全』72 号の引用）。身に付けて何時間も触れるので、それより 1 °C 低くした（ISO 13732-1 の 8 時間の値は、規格が有料で確かめていない）"),
            C("burnLimitMinuteC", "1 分を超えて触れてもやけどしない表面温度", "°C", 48f, 48f, 48f, "literature", "IEC 62368-1 の TS1：1 分を超えて触れる場合、金属も樹脂も 48 °C（ISO 13732-1:2006 に基づく。UL の技術資料（2010）の表の抜粋で確かめた）"),
            // 2026-12-07：雨と寒さの確認で、布の覆いを水を通さないとして計算していることと並べて出す（SERVICE_READINESS 111）
            C("rainwearWaterHeadPa", "雨具の布に求める耐水圧（いちばん下のクラス）", "Pa", 8000f, 8000f, 8000f, "standard", "EN 343:2019 の表 2（水の浸透の抵抗）：クラス 1・2 は 8 000 Pa 以上、クラス 3 は 13 000 Pa、クラス 4 は 20 000 Pa。1 000 Pa は水柱 約 102 mm（規格の注。見本の写しで確かめた）"),
            C("standTipLimitDeg","置いたときに倒れない傾きの目安", "°", 10f, 5f, 15f, "tuning", "少し押されたり傾いた床に置かれても倒れない目安（調整用の仮定）"),
            C("insulationK", "断熱材の熱伝導率", "W/(m·K)", 0.035f, 0.02f, 0.045f, "literature", "発泡ポリスチレン・ウレタンフォームの代表値 0.02〜0.04 W/(m·K)"),
            C("contentFill", "格納部の中身の割合", "", 0.6f, 0.3f, 0.9f, "tuning", "格納部の容積のうち、温度を保ちたい中身（水と同じ熱容量）が占める割合（調整用の仮定）"),
            C("leakFactor", "すき間から出入りする熱の上乗せ", "", 0.3f, 0.1f, 0.6f, "estimate", "防水パッキンがないとき、ふたのすき間の空気の出入りで熱の出入りが増える割合（要調査）"),
            C("shakeFactor", "揺れで取り付けにかかる力の倍率", "", 2f, 1.5f, 3f, "estimate", "歩く・揺れるときに取り付けにかかる力を重さの何倍と見込むか（要調査）"),
            C("dragCd", "角ばった物の抗力係数", "", 1.2f, 1.0f, 1.3f, "literature", "風に正面を向けた板・箱の抗力係数の代表値 1.0〜1.3"),
            C("groundFriction", "床に置いた物の摩擦係数", "", 0.5f, 0.3f, 0.7f, "estimate", "樹脂・ゴムの底と床の摩擦の目安（要調査）"),
            C("reflectorVisibleM", "夜に反射材が見える距離", "m", 57f, 57f, 57f, "literature", "JAF の実験：下向きのライトで、反射材を付けた歩行者は 57 m 以上先から見える（要確認）"),
            C("brightVisibleM", "夜に明るい色が見える距離", "m", 38f, 38f, 38f, "literature", "JAF の実験：下向きのライトで、明るい色の服の歩行者が見える距離 38 m（要確認）"),
            C("darkVisibleM", "夜に暗い色が見える距離", "m", 26f, 26f, 26f, "literature", "JAF の実験：下向きのライトで、黒っぽい服の歩行者が見える距離 26 m（要確認）"),
            C("reactionSec", "運転者が気づいてからブレーキを踏むまでの時間", "秒", 1f, 0.75f, 1.5f, "estimate", "気づいてからブレーキが効き始めるまでの目安（要調査）"),
            C("brakeFriction", "乾いた道路のタイヤの摩擦係数", "", 0.7f, 0.5f, 0.8f, "literature", "乾いた舗装路のタイヤの摩擦係数の代表値 0.7 前後"),
            C("noiseLimitDb", "動く音の目安（1 m）", "dB", 50f, 40f, 60f, "tuning", "静かな事務所くらいの音の大きさ（調整用の仮定）"),
            C("thrusterNoiseDb", "推進ユニットの音（1 m）", "dB", 80f, 70f, 90f, "estimate", "小型の送風機・プロペラの音の目安（要調査）"),
            C("pumpNoiseDb", "ポンプの音（1 m）", "dB", 45f, 35f, 55f, "estimate", "小型の水中ポンプ・エアポンプの音の目安（要調査）"),
            C("wheelStepFriction", "車輪と段の角の摩擦係数", "", 0.8f, 0.6f, 0.9f, "literature", "ゴムとコンクリート（乾燥）0.6〜0.85（摩擦係数の表の代表値）"),
            C("crawlerStepRatio", "クローラーが越えられる段差（高さに対する割合）", "", 0.8f, 0.5f, 1.0f, "tuning", "クローラーの高さまでの段差は乗り上がれると仮定（調整用の仮定）"),
            C("legStepRatio", "脚が越えられる段差（長さに対する割合）", "", 0.4f, 0.3f, 0.6f, "tuning", "脚の長さの 4 割まで足を上げられると仮定（調整用の仮定）"),
            // 2026-12-01：機能 第1弾の追加（水を出す・風を送る・画面に出す・音声を流す・スマホに知らせる・道案内。docs/blocks.md 15章）
            C("nozzleCv", "ノズルの流速係数", "", 0.9f, 0.8f, 0.98f, "literature", "流体力学の教科書でノズルの流速係数は 0.95〜0.99。ホースや弁の損失を見込んで少し下げた"),
            C("sprayReachFactor", "水が届く距離の減り（空気抵抗と水の粒の分かれ）", "", 0.4f, 0.2f, 0.7f, "tuning", "空気抵抗のない放物線の距離に対する割合。園芸用のノズルの届く距離に合うように置いた（調整用の仮定）"),
            C("pumpEfficiency", "ポンプの効率（電気→水の圧力）", "", 0.3f, 0.1f, 0.6f, "estimate", "小型の電動ポンプの総合効率の目安（要調査）"),
            C("tankFill", "タンクに入れる水の割合", "", 0.9f, 0.7f, 1f, "tuning", "タンクの容積のうち水を入れる割合（調整用の仮定）"),
            C("jetDecayK", "噴流の風速が弱まる係数", "", 6f, 5f, 6.5f, "literature", "円形の自由噴流の中心の速さ u/u0 ≈ K·D/x、K は 5〜6.5（乱流の噴流の実験の代表値。要確認）"),
            C("fanEfficiency", "ファンの効率（電気→風）", "", 0.25f, 0.1f, 0.5f, "estimate", "小型の軸流ファンの総合効率の目安（要調査）"),
            // 2026-12-07（SERVICE_READINESS 112）：ファンの音を、求める風量に合わせた回転数で出す
            C("fanNoiseSpeedDb", "ファンの音の回転数による変化（回転数の比の常用対数 1 あたり）", "dB", 50f, 50f, 60f, "literature", "同じファンを同じ通り道で回すと、音は 50 × log10(回転数の比) dB 変わる（ASHRAE Handbook 2023 HVAC Applications 49 章、AMCA「Basics of Fan Noise」2020 の Lw2 = Lw1 + 50 log10(RPM2/RPM1)）。PC 用の小さい羽根では 60（Huang & Wang, J. Acoust. Soc. Am. 2005）。山洋電気 9GA1212 の仕様（6400→2550 min⁻¹ で 57→34 dB(A)）は 50 の式より 3 dB 多く下がる"),
            C("fanMinSpeedRatio", "ファンの回転を下げられる下限（最大の回転に対する割合）", "", 0.4f, 0.23f, 0.4f, "literature", "品番ごとに違う。確かめた例：山洋電気 9GA1212 は PWM 25 % で 2550 ÷ 6400 min⁻¹ ≈ 0.40（技術報告 No.43、2017）、Noctua NF-A12x25 は PWM 20 % で 460 ÷ 2000 rpm ≈ 0.23（メーカーの仕様）"),
            // 2026-12-27（D-120）：コンベア・ウインチの音を、動かす速さに合わせる
            C("driveNoiseSpeedDb", "コンベア・ウインチの音の速さによる変化（速さの比の常用対数 1 あたり）", "dB", 20f, 10f, 33f, "estimate", "鉱山用の長いベルトコンベアの実測で、2〜6 m/s では速さが 2 倍になると約 10 dB 大きくなる（van Zyl「Overland Conveyor Noise」Beltcon 18、2015。log10 あたり約 33 dB）。小さくて遅い機械では確かめた値が無いので、控えめに 20（2 倍で 6 dB）とした"),
            C("driveMinSpeedRatio", "コンベア・ウインチの音を下げられる速さの下限（いちばん速い速さに対する割合）", "", 0.25f, 0.2f, 0.5f, "tuning", "これより遅くしても、モーターの音が残るとみなす（調整用の仮定）"),
            C("breezeFeelMs", "風を感じる風速の目安", "m/s", 1f, 0.5f, 1.5f, "tuning", "体に当たって涼しさを感じる風の目安（調整用の仮定）"),
            C("readArcmin", "文字が読める大きさ（見込む角度）", "分", 20f, 16f, 22f, "literature", "ISO 9241-303 で文字の高さは見込む角度 20〜22 分が推奨、16 分が最小（要確認）"),
            C("screenReflectance", "画面の反射率", "", 0.05f, 0.02f, 0.1f, "estimate", "周りの光が画面に映る割合の目安（光沢のある液晶。要調査）"),
            C("minContrast", "読めるコントラスト比", "", 3f, 3f, 3f, "literature", "ISO 9241-303 の文字と背景の明るさの比の最小 3:1（要確認）"),
            C("displayWPerNitM2", "画面の電力（面積 1 m²・明るさ 1 cd/m² あたり）", "W", 0.5f, 0.2f, 1.5f, "estimate", "15 型の液晶（約 0.1 m²）が 300 cd/m² で 15 W 前後から（要調査）"),
            C("speechSnrDb", "声が聞き取れる騒音との差", "dB", 15f, 10f, 20f, "literature", "騒音の中の声は、騒音より 15 dB ほど大きいと聞き取りやすいとされる（要確認）"),
            C("radioPathLoss1mDb", "1 m で弱まる電波（2.4 GHz）", "dB", 40f, 40f, 40f, "standard", "自由空間の伝搬損失 20 log10(4π d f / c) を d = 1 m・f = 2.4 GHz で計算した値（40.05 dB）"),
            C("radioPathExp", "電波の距離による弱まりの指数", "", 2f, 2f, 3.5f, "literature", "対数距離のモデルの代表値：見通しのよい屋外で 2、屋内で 2.5〜3.5"),
            C("wallLossDb", "壁1枚で弱まる電波", "dB", 6f, 3f, 15f, "literature", "2.4 GHz で石こうボードの壁 3 dB 前後、コンクリートの壁 10〜15 dB（代表値。要確認）"),
            C("radioSensitivityDbm", "スマホの受信感度（Bluetooth）", "dBm", -90f, -97f, -85f, "literature", "Bluetooth Low Energy の受信感度の代表値 −90〜−97 dBm（製品仕様）"),
            C("radioMarginDb", "電波の余裕（揺らぎ・体の陰）", "dB", 10f, 6f, 20f, "estimate", "電波の揺らぎや人の体で遮られる分の余裕（要調査）"),
            C("radioIdleW", "無線の待ち受けの電力", "W", 0.01f, 0.001f, 0.05f, "estimate", "Bluetooth の小型モジュールの待ち受けの目安（要調査）"),
            C("radioTxEfficiency", "送信の効率（電気→電波）", "", 0.2f, 0.1f, 0.4f, "estimate", "小型の無線の送信回路の効率の目安（要調査）"),
            C("radioMsgSec", "1回の知らせを送る時間", "秒", 0.005f, 0.001f, 0.05f, "estimate", "短い知らせを1回送る時間の目安（要調査）"),
            C("vibeFeelG", "振動に気づく強さ（手首・手・頭）", "G", 0.3f, 0.1f, 0.6f, "estimate", "身に付けた振動に気づく強さの目安（要調査）"),
            C("vibeFeelBodyFactor", "腰・背中・足で振動に気づくのに要る強さの倍率", "", 1.5f, 1f, 3f, "tuning", "手首より鈍い場所では強い振動が要ると仮定（調整用の仮定）"),
            C("vibratorWPerG", "振動子の電力（1 G あたり）", "W", 0.2f, 0.1f, 0.5f, "estimate", "小型の振動モーターの消費電力の目安（要調査）"),
            C("navReactionSec", "知らせに気づいて曲がり始めるまでの時間", "秒", 2f, 1f, 3f, "estimate", "歩きながら知らせに気づき、曲がる向きを確かめるまでの目安（要調査）"),
            C("gpsErrorM", "GPS の位置のずれ", "m", 5f, 2f, 15f, "literature", "スマホの GPS は見通しのよい場所で 5 m 前後ずれる（米国政府 GPS.gov の説明。ビルの間ではもっと大きい）"),
            // 2026-12-01：機能 第2弾（吸い込む・こする・空気をきれいにする・加湿・決まった量を出す・もむ・体を支える）と第1弾の★の部品。docs/blocks.md 16章
            C("vacuumGapM", "吸い込み口と床の隙間", "m", 0.01f, 0.005f, 0.02f, "estimate", "床用の吸い込み口は床から 1 cm 前後浮かせる目安（要調査）"),
            C("pickupMs1mm", "粒 1 mm を吸い上げる風速", "m/s", 6f, 4f, 10f, "estimate", "粒が吸い上がる風速は粒の大きさの平方根に比例すると仮定し、1 mm の砂粒で 6 m/s とした（風で砂が動き出す風速の式の形。要調査）"),
            C("vacuumBrushFactor", "回転ブラシがあるときの吸い上げに要る風速の倍率", "", 0.6f, 0.4f, 0.8f, "tuning", "ブラシがゴミをかき出すので、弱い風でも吸い上がると仮定（調整用の仮定）"),
            C("vacuumLossPa", "吸い込みの流れの圧力損失（ごみ袋・フィルター）", "Pa", 500f, 200f, 1500f, "estimate", "家庭用の掃除機の流れの抵抗の目安（要調査）"),
            C("scrubPressPa", "落ちにくさ 1 段階の汚れを、1 回で約 6 割落とす圧力", "Pa", 300f, 150f, 600f, "tuning", "拭き掃除の 1 回で落ちる割合を 1 − e^(−圧力 ÷ (この値 × 落ちにくさ)) とした（調整用の仮定）"),
            C("scrubBrushContact", "ブラシの毛先が床に当たる面積の割合", "", 0.3f, 0.15f, 0.5f, "tuning", "毛先だけが当たるので、ブラシの底の面積の一部に力が集まると仮定（調整用の仮定）"),
            C("scrubRollerContact", "ローラーが床に当たる幅（直径に対する割合）", "", 0.2f, 0.1f, 0.3f, "tuning", "押し付けたローラーがつぶれて当たる幅の目安（調整用の仮定）"),
            C("scrubFriction", "拭くときの摩擦係数", "", 0.5f, 0.3f, 0.8f, "estimate", "濡れた布・ブラシと床の摩擦の目安（要調査）"),
            C("scrubSurfaceMs", "回るブラシ・ローラーの表面の速さ", "m/s", 1f, 0.5f, 2f, "estimate", "電動の回転ブラシの毛先の速さの目安（要調査）"),
            C("filterEfficiency", "品番のないフィルターの捕集率", "", 0.9f, 0.5f, 0.997f, "literature", "HEPA は 0.3 µm の粒子を 99.97% 以上捕らえる（JIS Z 8122）。一般のフィルターは 5〜9 割（要確認）"),
            C("filterPressurePa", "品番のないフィルターの圧力損失", "Pa", 100f, 30f, 250f, "estimate", "空気清浄機のフィルターの抵抗の目安（要調査）"),
            C("airChangeTarget", "空気清浄の入れ替わり回数の目安", "回/時", 4f, 2f, 5f, "literature", "米国の家電工業会 AHAM は部屋の広さに合う清浄能力として、1 時間に約 4.8 回入れ替わる量を勧める（要確認）"),
            C("satVaporGm3", "20 °C の飽和水蒸気量", "g/m³", 17.3f, 17.3f, 17.3f, "standard", "理科年表などの飽和水蒸気量の表（20 °C で 17.3 g/m³）"),
            C("roomVentAch", "部屋の換気回数", "回/時", 0.5f, 0.3f, 1f, "standard", "建築基準法のシックハウス対策で、住宅の居室は 1 時間に 0.5 回以上の換気が要る"),
            C("humidKeepFactor", "霧が空気の湿度になる割合（壁や家具が吸う分を除く）", "", 0.5f, 0.3f, 0.8f, "tuning", "壁紙・家具・床が水分を吸うので、霧の半分が空気に残ると仮定（調整用の仮定）"),
            C("humidityTargetPct", "乾燥を防ぐ湿度の目安", "%", 40f, 40f, 40f, "standard", "建築物衛生法の空気環境の基準で、相対湿度は 40〜70%"),
            C("atomizerWPerMlH", "霧化の電力（1 時間に 1 mL あたり）", "W", 0.08f, 0.05f, 0.15f, "estimate", "超音波式の加湿器は 300 mL/時で 20〜30 W の製品が多い（要調査）"),
            C("bulkKgPerL", "出す物のかさ密度（ペットのドライフード）", "kg/L", 0.45f, 0.3f, 0.6f, "estimate", "粒のえさ 1 L はおよそ 0.4〜0.5 kg（要調査）"),
            C("dispenseCvPct", "品番のないディスペンサーの出す量のばらつき", "%", 8f, 4f, 15f, "estimate", "回転式・スクリュー式の定量の仕組みのばらつきの目安（要調査）"),
            C("dispenseGrainG", "粒の少なさが効き始める 1 回の量", "g", 5f, 2f, 10f, "tuning", "1 回の量が少ないと 1 粒の差が効くので、この量より少ないとばらつきが √(この量 ÷ 1 回の量) 倍になると仮定（調整用の仮定）"),
            C("dispenseSec", "1 回出すのにモーターが動く時間", "秒", 3f, 1f, 10f, "estimate", "定量の仕組みが 1 回分を送り出す時間の目安（要調査）"),
            C("massageContactRatio", "もみ玉が当たる径（玉の直径に対する割合）", "", 0.4f, 0.3f, 0.6f, "tuning", "押し当てた玉が肌に当たる丸の直径の目安（調整用の仮定）"),
            C("painPressureKPa", "押されて痛みを感じ始める圧力", "kPa", 300f, 200f, 500f, "literature", "圧痛計で測った肩・背中の筋肉の痛みの閾値は 250〜500 kPa 前後（Fischer 1987 などの報告。要確認）"),
            C("massageMinKPa", "ほぐれる強さの目安", "kPa", 50f, 30f, 100f, "tuning", "軽すぎて効かない強さとの境の目安（調整用の仮定）"),
            C("massageMaxMin", "続けてもむ時間の目安", "分", 15f, 10f, 20f, "estimate", "家庭用のマッサージ器の取扱説明書では、同じ所は 1 回 15 分までとするものが多い（要確認）"),
            C("kneadSpeedMs", "もみ玉の動く速さ", "m/s", 0.05f, 0.02f, 0.1f, "estimate", "もみ玉が肌の上を動く速さの目安（要調査）"),
            C("seatDynamicFactor", "座るときの勢いで座面にかかる力の倍率", "", 2f, 1.5f, 3f, "estimate", "腰を下ろすときの力は体重の 1.5〜2 倍程度になる（要確認）"),
            C("seatSafetyFactor", "座面の強さの安全率", "", 2f, 1.5f, 3f, "estimate", "家具の強さは使う重さを大きく上回る荷重で確かめる（要調査）"),
            C("leanBackFactor", "もたれる力（体重に対する割合）", "", 0.25f, 0.15f, 0.4f, "tuning", "背もたれに体を預けて押す横向きの力の目安（調整用の仮定）"),
            C("projectorImageWidthM", "プロジェクターで映す幅", "m", 1f, 0.5f, 2.5f, "tuning", "壁に映す絵の幅（横 16：縦 9）の仮定（調整用の仮定）"),
            C("wallReflectance", "白い壁の反射率", "", 0.8f, 0.7f, 0.85f, "literature", "白い壁紙・塗装の反射率は 0.7〜0.85 前後（照明設計の資料の代表値。要確認）"),
            C("projectorLmPerW", "プロジェクターの光の効率", "lm/W", 10f, 5f, 15f, "estimate", "家庭用の小型プロジェクターは 1 W あたり 10 lm 前後（製品仕様の目安。要調査）"),
            C("projectorDefaultLm", "品番のないプロジェクターの明るさ", "lm", 200f, 100f, 500f, "estimate", "小型のプロジェクターの光束の目安（要調査）"),
            C("ductSpeedFactor", "ダクトを通ったあとの吹き出しの風速の割合", "", 0.85f, 0.7f, 0.95f, "tuning", "ダクトの中の摩擦と曲がりで風速が少し下がると仮定（調整用の仮定）"),
            // 2026-12-01：機能 第3弾（巻き上げる・ベルトで運ぶ・台を回す・ふくらませる・発電する・折りたたむ・止める）。docs/blocks.md 17章
            C("ropeSafetyFactor", "吊るすロープの安全率", "", 5f, 5f, 6f, "literature", "クレーン構造規格で巻上げ用ワイヤロープの安全率は 5 以上、玉掛け用は 6 以上（要確認）"),
            C("ropeSteelKNmm2", "ワイヤーロープの切れる力（太さ 1 mm² あたり）", "kN", 0.5f, 0.4f, 0.6f, "estimate", "一般のワイヤーロープの切断荷重は 太さ（mm）の二乗 × 0.5 kN 前後（製品表の目安。要確認）"),
            C("ropeFiberKNmm2", "繊維のロープの切れる力（太さ 1 mm² あたり）", "kN", 0.15f, 0.1f, 0.25f, "estimate", "ナイロン・ポリエステルのロープの切断荷重は 太さ（mm）の二乗 × 0.15 kN 前後（製品表の目安。要確認）"),
            C("winchDefaultRopeMm", "品番のないウインチに付くロープの太さ", "mm", 3f, 2f, 5f, "estimate", "小型の電動ウインチに付くワイヤーの太さの目安（要調査）"),
            C("conveyGapRatio", "コンベアで物と物の間にあける長さ（物の長さに対する割合）", "", 0.5f, 0.2f, 1f, "tuning", "物どうしがぶつからないよう、物の長さの半分あけて載せると仮定（調整用の仮定）"),
            C("beltFriction", "ベルトと運ぶ物の摩擦係数", "", 0.5f, 0.3f, 0.8f, "estimate", "ゴムのベルトと段ボール・樹脂の箱の摩擦の目安（要調査）"),
            C("beltDrag", "ベルトの転がりの抵抗（載った重さに対する割合）", "", 0.03f, 0.02f, 0.06f, "estimate", "ローラーとベルトの抵抗の目安（要調査）"),
            C("conveyorDefaultLoadKg", "品番のないコンベアの耐荷重", "kg", 10f, 5f, 30f, "estimate", "小型のベルトコンベアの耐荷重の目安（要調査）"),
            C("spinRampSec", "回る台が回り始めてから決めた速さになるまで", "秒", 1f, 0.5f, 2f, "tuning", "回り始めの加速で載せた物にかかる力も見る（調整用の仮定）"),
            C("turntableDefaultLoadKg", "品番のないターンテーブルの耐荷重", "kg", 5f, 2f, 20f, "estimate", "小型の電動回転台の耐荷重の目安（要調査）"),
            C("fallDetectSec", "落ち始めに気づいてふくらませ始めるまで", "秒", 0.1f, 0.05f, 0.3f, "estimate", "加速度センサーで落下（無重力の状態）に気づくまでの時間の目安（要調査）"),
            C("airbagStrokeRatio", "エアバッグがつぶれて使える厚みの割合", "", 0.8f, 0.6f, 0.9f, "tuning", "ふくらんだ厚みのうち、底つきの前に使える割合（調整用の仮定）"),
            C("airbagPeakFactor", "つぶれるときの圧力の上がり", "", 1.3f, 1.1f, 1.8f, "tuning", "つぶれると中の空気が押し縮められ、圧力が少し上がる分（調整用の仮定）"),
            C("airbagGasSec", "ガスでふくらむエアバッグのふくらむ時間", "秒", 0.05f, 0.03f, 0.1f, "estimate", "ガスの入った小さなボンベでふくらませる仕組みの時間の目安（要調査）"),
            C("handCrankW", "品番のない手回し発電機の電力", "W", 5f, 2f, 10f, "estimate", "人が続けて回せる手回し発電の電力の目安（要調査）"),
            C("chargeEfficiency", "作った電気を電池にためる効率", "", 0.7f, 0.5f, 0.85f, "estimate", "発電した電気を電池にためるときの損失を除いた割合（要調査）"),
            C("piezoMjPerStep", "品番のない圧電板が 1 歩で作る電気", "mJ", 3f, 0.5f, 10f, "estimate", "靴に入れた圧電素子の発電は歩いて数 mW、1 歩あたり数 mJ の報告が多い（要確認）"),
            C("stepsPerMin", "歩くときの 1 分の歩数", "歩", 100f, 90f, 120f, "literature", "ふつうの速さで歩くときの歩数はおよそ 100〜120 歩/分"),
            C("foldJointM", "折りたたむつなぎ目 1 か所で増える長さ", "m", 0.03f, 0.01f, 0.05f, "tuning", "つなぎ目の金具と、重なった骨の分（調整用の仮定）"),
            C("deployTargetSec", "広げるまでの時間の目安", "秒", 5f, 3f, 10f, "tuning", "急な雨や日差しに、すぐ使える時間の目安（調整用の仮定）"),
            C("openAutoSec", "ワンタッチで開く仕組みの時間", "秒", 1f, 0.5f, 1.5f, "estimate", "ボタンで開く折りたたみ傘が開き切るまでの目安（要調査）"),
            C("openManualSec", "手で広げるときの 1 段目の時間", "秒", 2f, 1f, 3f, "estimate", "手で骨を伸ばして広げる時間の目安。段が増えるごとに 1 秒足す（要調査）"),
            C("pushSpeedMs", "押して歩く速さ", "m/s", 1f, 0.8f, 1.4f, "literature", "人が歩く速さは 1.0〜1.4 m/s。坂を下りながら押すので遅い方"),
            C("umbrellaFrameKgM2", "品番のない傘の骨の重さ（広げた面積 1 m² あたり）", "kg/m²", 0.4f, 0.3f, 0.6f, "estimate", "傘の骨の品番（直径 95 cm で 0.28〜0.33 kg、長傘 1 m で 0.35 kg）から求めた目安"),
            C("brakeEngageSec", "ブレーキが効き始めるまでの時間", "秒", 0.3f, 0.1f, 0.6f, "estimate", "レバー・ペダルを操作してブレーキが効くまでの目安（要調査）"),
        }.Concat(FieldCoefficients.All).ToArray(); // 2026-12-25：分野の実験 15 種類

        static readonly Dictionary<string, RealityCoefficient> _byId = All.ToDictionary(c => c.Id);

        public static RealityCoefficient Get(string id)
        {
            if (!_byId.TryGetValue(id, out var c)) return null;
            _used?.Add(id);
            if (_override != null && _override.TryGetValue(id, out var v))
                return new RealityCoefficient { Id = c.Id, LabelJa = c.LabelJa, Unit = c.Unit, Value = v, Min = c.Min, Max = c.Max, Status = c.Status, Source = c.Source, Better = c.Better };
            return c;
        }

        public static float V(string id)
        {
            var c = _byId[id];
            _used?.Add(id);
            return _override != null && _override.TryGetValue(id, out var v) ? v : c.Value;
        }

        // ---- 係数の幅で計算し直す（2026-12-07。SERVICE_READINESS 47。CoefficientRange） ----
        [System.ThreadStatic] static Dictionary<string, float> _override;
        [System.ThreadStatic] static HashSet<string> _used;

        /// <summary>
        /// 合格条件の目安そのもの（名前に「目安」がある係数。体に付ける重さ・首のモーメント・音・倒れない傾きなど）。
        /// 係数の幅で計算し直すときは動かさない（計算の不確かさではなく、合否の線のため）。
        /// </summary>
        public static bool IsTarget(RealityCoefficient c) => c.LabelJa.Contains("目安");

        /// <summary>この間に読んだ係数の ID を used に足す（同じスレッドだけ。終わったら Dispose）。</summary>
        public static System.IDisposable Track(HashSet<string> used) { var prev = _used; _used = used; return new Restore(() => _used = prev); }

        /// <summary>この間だけ、係数の値を values に置き換える（同じスレッドだけ。終わったら Dispose）。</summary>
        public static System.IDisposable With(Dictionary<string, float> values) { var prev = _override; _override = values; return new Restore(() => _override = prev); }

        sealed class Restore : System.IDisposable
        {
            System.Action _undo;
            public Restore(System.Action undo) { _undo = undo; }
            public void Dispose() { _undo?.Invoke(); _undo = null; }
        }

        static RealityCoefficient C(string id, string label, string unit, float value, float min, float max, string status, string source) =>
            new RealityCoefficient { Id = id, LabelJa = label, Unit = unit, Value = value, Min = min, Max = max, Status = status, Source = source };
    }
}
