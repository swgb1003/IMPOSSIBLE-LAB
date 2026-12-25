using System.Linq;
using UnityEngine;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 確かめる実験（2026-11-27）のシナリオ：計算は開始時に一括で行い（CheckModels）、再生は短い動き（歩く揺れ・段差へ進む・時間の早送り）だけ。
    /// 人型モデルは立ったまま、発明は取り付け位置に付く（段差は床を進む）。
    /// </summary>
    public sealed class CheckScenario : IScenario
    {
        public const float PlaybackSec = 8f;
        /// <summary>段差の実験：発明が進み始める位置と、段の手前の面（z）。</summary>
        public const float StepStartZ = -1.2f, StepEdgeZ = 0f, StepSpeed = 0.3f;
        readonly string _id;
        public CheckScenario(string id) { _id = id; }
        public float MaxTime => PlaybackSec;

        public void Begin(SimContext ctx)
        {
            ctx.Run.Layout = new CourseLayout();
            var dna = ctx.Dna;
            string mount = LabCatalog.Mount(dna.Mount)?.LabelJa ?? dna.Mount;
            if (_id == ExperimentCatalog.StepOver)
            {
                ctx.Device = new Vector3(0f, 0f, StepStartZ);
                ctx.Result.Assumptions.Add($"発明が {StepSpeed:0.0} m/s で床を進み、高さ {ctx.Plan.Get("step", "heightM") * 100f:0} cm の段差に当たる");
                return;
            }
            ctx.Device = new Vector3(0f, BodyGeometry.MountHeight(dna.Mount), 0f);
            if (_id == ExperimentCatalog.WearWalk)
                ctx.Result.Assumptions.Add($"身長 {BodyGeometry.Height:0.00} m の人型モデルが発明を{mount}に付けて歩く。再生の揺れは見本");
            else if (_id == ExperimentCatalog.GuidedWalk)
                ctx.Result.Assumptions.Add($"人型モデルが発明を{mount}に付けて、曲がり角が {ctx.Plan.Get("route", "turns"):0} か所ある知らない道を {ctx.Plan.Get("route", "speedMps"):0.0} m/s で歩く。再生の揺れは見本");
            else if (_id == ExperimentCatalog.KeepTemp)
                ctx.Result.Assumptions.Add($"{ctx.Plan.Get("keep", "hours"):0.#} 時間を {PlaybackSec:0} 秒に早送りして再生する");
            else
                ctx.Result.Assumptions.Add($"発明は{mount}の高さ {ctx.Device.y:0.00} m。部品の形・大きさ・素材・品番の値から、止まった状態で計算する");
        }

        public void StepAvatar(SimContext ctx)
        {
            float t = ctx.T;
            switch (_id)
            {
                case ExperimentCatalog.WearWalk:
                case ExperimentCatalog.GuidedWalk:
                    // 歩くときの上下の揺れ（1 秒に約 2 歩）
                    ctx.Device = new Vector3(0f, BodyGeometry.MountHeight(ctx.Dna.Mount) + 0.02f * Mathf.Abs(Mathf.Sin(Mathf.PI * 1.8f * t)), 0f);
                    break;
                case ExperimentCatalog.SafetyCheck:
                case ExperimentCatalog.NoiseCheck:
                    ctx.DeviceYaw = 25f * t; // 回して全体を見せる
                    break;
            }
        }
    }

    /// <summary>確かめる実験の計算：計測・前提・制限を結果に入れる。再生の値（Aux・段差の位置）も決める。</summary>
    public sealed class CheckBlock : StaticBlockModel
    {
        readonly string _id;
        CheckModels.KeepResult _keep;
        CheckModels.StrengthResult _str;
        float _maxStep, _front;
        bool _cleared;
        public CheckBlock(string id) { _id = id; }

        static string F(float v, string fmt) => v.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
        static string MountJa(InventionDna dna) => LabCatalog.Mount(dna.Mount)?.LabelJa ?? dna.Mount;

        public override void Begin(SimContext ctx)
        {
            var dna = ctx.Dna; var plan = ctx.Plan; var res = ctx.Result;
            switch (_id)
            {
                case ExperimentCatalog.WearWalk:
                {
                    var r = CheckModels.Body(dna);
                    if (!r.Worn) { res.Limits.Add("体に付ける発明ではない。床に置く・空中に浮かぶ・頭の上についていく発明は対象外"); break; }
                    ctx.AddMetric("walkLoadRatio", r.WalkRatio);
                    ctx.AddMetric("loadArmM", r.ArmM);
                    res.Assumptions.Add($"総質量 {F(r.Kg, "0.00")} kg × 歩くときの倍率 {F(BlockCoefficients.V("walkLoadFactor"), "0.0")} = {F(r.WalkKg, "0.00")} kg を、{LabCatalog.Mount(dna.Mount)?.LabelJa}の重さの目安 {F(r.LimitKg, "0.0")} kg と比べる");
                    res.Assumptions.Add($"重心は取り付けた点から横に {F(r.ArmM * 100f, "0")} cm ずれている");
                    // 使う人の体重に対する割合と、体格ごとの割合（2026-12-07。SERVICE_READINESS 110・113）
                    var body = BodyStats.ForUsers(dna.Users);
                    ctx.AddMetric("bodyWeightRatio", r.Kg / body.Kg);
                    res.Assumptions.Add($"使う人（{(string.IsNullOrWhiteSpace(dna.Users) ? "指定なし" : dna.Users.Trim())}）は{body.LabelJa}の平均の体重 {F(body.Kg, "0.0")} kg で比べる：総質量は体重の {F(r.Kg / body.Kg * 100f, "0.0")}%。"
                        + $"子どものかばんは体重の {F(BodyStats.ChildBackpackRatio * 100f, "0")}% 以下が目安（米国小児科学会）");
                    res.Assumptions.Add("体格ごとの体重に対する割合：" + string.Join("・", BodyStats.Listed.Select(b => $"{b.LabelJa} {F(r.Kg / b.Kg * 100f, "0.0")}%"))
                        + "（平均の体重。大人は国民健康・栄養調査 令和6年、子どもは学校保健統計 令和7年度の軽い方の性別）");
                    if (r.Head)
                    {
                        ctx.AddMetric("neckMomentNm", r.MomentNm);
                        ctx.AddMetric("viewBlockedRatio", r.ViewBlocked);
                        res.Assumptions.Add($"首にかかる力のモーメントは、首の付け根（頭のてっぺんから下 {F(-CheckModels.NeckBaseFromHeadTop.y * 100f, "0")} cm）を支点に、重さ × g × 歩くときの倍率 {F(BlockCoefficients.V("walkLoadFactor"), "0.0")} × 付け根から重心までの水平の距離で出す。"
                            + $"まっすぐな頭と、スマホを見るように前に {F(BlockCoefficients.V("neckFlexDeg"), "0")}° 傾けた頭の大きい方を使う（今回は{(r.NeckFlexed ? "傾けた頭" : "まっすぐな頭")}で {F(r.NeckArmM * 100f, "0")} cm、{F(r.MomentNm, "0.00")} N·m）。"
                            + $"目安の {F(BlockCoefficients.V("neckMomentLimitNm"), "0.0")} N·m は、515 g の物の重心が目の高さで頭の前 10 cm にあるときの値");
                        res.Assumptions.Add($"左右 ±{CheckModels.ViewHalfWidthDeg:0}°・下 {CheckModels.ViewDownDeg:0}°〜上 {CheckModels.ViewUpDeg:0}° の前の視界に目から光線を出し、部品に当たる割合を数える。透明な窓・ガラスは数えない");
                    }
                    res.Limits.Add(r.Head ? "頭そのものの重さ、振り向く・走るときの揺れ、蒸れ・肌に当たる所の痛み・長い時間の疲れは扱わない"
                        : "蒸れ・肌に当たる所の痛み・長い時間の疲れは扱わない");
                    break;
                }
                case ExperimentCatalog.OutdoorWeather:
                {
                    float puddle = plan.Get("outdoor", "puddleM"), air = plan.Get("outdoor", "ambientC");
                    // 風の条件があれば、横風で斜めに降る雨も確かめる（2026-12-03）
                    float wind = plan.Has("wind") ? plan.Get("wind", "speed") : 0f;
                    var r = CheckModels.Weather(dna, puddle, air, wind);
                    ctx.AddMetric("wetPartCount", r.Wet.Count);
                    if (r.HasBattery) ctx.AddMetric("coldBatteryRatio", r.ColdRatio);
                    res.Assumptions.Add($"雨が上から直接当たる電気部品は IPX4、深さ {F(puddle * 100f, "0")} cm の水たまりにつかる電気部品は IPX7 が要る。防水の等級は品番の値で、品番のない部品は等級なし");
                    res.Assumptions.Add(r.Sealed ? "防水パッキンがあるので、硬い本体・格納部の中の部品は濡れない" : "防水パッキンがないので、本体・格納部の中の部品にもすき間から雨が入る");
                    if (wind > 0f)
                        res.Assumptions.Add($"横風 {F(wind, "0.#")} m/s：雨粒は落ちる速さ {F(RainSimulator.FallSpeed, "0")} m/s のまま横へ風速の {F(RainSimulator.WindFactor * 100f, "0")}% で流され（雨と風の実験場と同じ）、真上から {F(CheckModels.RainSlantDeg(wind), "0")}° 傾いて降る。使う人がどちらを向いても濡れないかを、8 方向から確かめる");
                    if (r.HasBattery) res.Assumptions.Add($"気温 {F(air, "0")} °C で電池の使える容量は {F(r.ColdRatio * 100f, "0")}%。20 °C 以上なら 100%");
                    if (r.FabricCovers.Count > 0) res.Assumptions.Add(CheckModels.FabricWaterNote(r.FabricCovers));
                    foreach (var w in r.Wet.Take(3))
                        res.Limits.Add($"{w.Name}：{w.Why}のに防水の等級が足りない。IPX{w.Need} が要るが、品番は{(w.Have < 0 ? "等級なし" : "IPX" + w.Have)}");
                    if (r.Wet.Count > 3) res.Limits.Add($"ほか {r.Wet.Count - 3} 個の電気部品も濡れるおそれがある");
                    res.Limits.Add(wind > 0f ? "雨は部品の上の面に当たるかで見て、横の面と跳ね返りは見ない。結露、長い時間の劣化は扱わない"
                        : "横風で斜めに降る雨は、風の条件を足したときだけ確かめる。結露、長い時間の劣化は扱わない");
                    break;
                }
                case ExperimentCatalog.SafetyCheck:
                {
                    var r = CheckModels.Safety(dna);
                    if (r.PinchN.HasValue)
                    {
                        ctx.AddMetric("pinchForceN", r.PinchN.Value);
                        res.Assumptions.Add($"{r.PinchPart}の関節：はさまれる力 = 止められたときの力のモーメント ÷ 支点から先までの長さ = {F(r.PinchN.Value, "0")} N。手・指の目安は {F(BlockCoefficients.V("pinchLimitN"), "0")} N。品番がなければ、止められたときの力のモーメントは関節の電力 ÷ 速さの {CheckModels.StallFactor:0} 倍");
                    }
                    if (r.SurfaceC.HasValue)
                    {
                        ctx.AddMetric("surfaceTempC", r.SurfaceC.Value);
                        // 既定の合格条件は、使い方に合う上限までの余裕で判定する（身に付ける物 43 °C・ほか 48 °C。D-81）
                        ctx.AddMetric("burnMarginC", CheckModels.BurnLimitC(dna) - r.SurfaceC.Value);
                        res.Assumptions.Add($"{r.HotPart}の表面温度 = 室温 {CheckModels.RoomC:0} °C ＋ 熱 ÷ (熱伝達率 × 表面積) = {F(r.SurfaceC.Value, "0.0")} °C");
                        // 触れる時間で、やけどの目安が変わる（2026-12-07。SERVICE_READINESS 112）
                        string longC = F(BlockCoefficients.V("burnLimitC"), "0"), minuteC = F(BlockCoefficients.V("burnLimitMinuteC"), "0");
                        res.Assumptions.Add(CheckModels.WornOnBody(dna)
                            ? $"身に付けて長く触れるので、目安は {longC} °C（低温やけどは 44 °C で 3〜4 時間触れると起きる：NITE）"
                            : $"身に付けない物も、倒れかかって離れられないと 1 分を超えて触れる。その上限は {minuteC} °C（IEC 62368-1）");
                        string col = CheckModels.TouchColumn(r.HotMaterial);
                        string matJa = LabCatalog.Material(r.HotMaterial)?.LabelJa ?? r.HotMaterial;
                        res.Assumptions.Add(col == null
                            ? $"{matJa}の部品の、触れる時間ごとの上限は、確かめた資料に無い"
                            : $"{matJa}の部品に短く触れる場合の上限（IEC 62368-1）：" + string.Join("、", CheckModels.TouchLimits.Skip(1).Select(t => $"{t.Ja} {F(col == "metal" ? t.Metal : t.Plastic, "0")} °C")));
                    }
                    if (r.TipDeg.HasValue)
                    {
                        ctx.AddMetric("standTipDeg", r.TipDeg.Value);
                        res.Assumptions.Add($"重心と床に着く範囲から、床に置いたとき前・後ろ・横のうち {F(r.TipDeg.Value, "0.0")}° 傾くと倒れる");
                    }
                    if (r.FallJ.HasValue)
                    {
                        ctx.AddMetric("fallEnergyJ", r.FallJ.Value);
                        res.Assumptions.Add(r.GlideMps.HasValue
                            ? $"高さ {F(r.FallHeightM, "0.0")} m から、開いたまま {F(r.GlideMps.Value, "0.0")} m/s で着くときのエネルギー = ½ × 重さ × 速さ² = {F(r.FallJ.Value, "0.0")} J。開かずに落ちた場合は含まない"
                            : $"高さ {F(r.FallHeightM, "0.0")} m から落ちたときのエネルギー = 重さ × g × 高さ = {F(r.FallJ.Value, "0.0")} J");
                    }
                    if (r.Lift.HasValue)
                    {
                        var l = r.Lift.Value;
                        ctx.AddMetric("liftIndex", l.Index);
                        string coupling = l.Coupling == "good" ? "握りやすい取っ手" : l.Coupling == "fair" ? (l.HasHandle ? "握りにくい取っ手" : "取っ手の無い小さな箱") : "取っ手の無い大きな物";
                        res.Assumptions.Add($"1 人で床から机の高さ（{F(CheckModels.LiftDestCm, "0")} cm）へ、まれに、体をひねらずに両手で持ち上げる（NIOSH の持ち上げ式）。持ち上げ指数 = 重さ {F(l.Kg, "0.00")} kg ÷ 推奨重量 {F(l.RwlKg, "0.0")} kg = {F(l.Index, "0.00")}。推奨重量 = 23 kg × 水平 {F(l.HM, "0.00")}（体から {F(l.Hcm, "0")} cm）× 高さ {F(l.VM, "0.00")}（手の高さ {F(l.Vcm, "0")} cm）× 距離 {F(l.DM, "0.00")} × 持ちやすさ {F(l.CM, "0.00")}（{coupling}）。1.0 を超えると、安全に持ち上げられる人の割合が減る");
                        if (l.HM <= 0f) res.Limits.Add("物の奥行きが大きく、体から 63 cm より遠くを持つことになるので、NIOSH の式では 1 人で持ち上げられない（推奨重量 0）");
                        res.Limits.Add(l.HasHandle ? "NIOSH の式は健康な大人の作業者が対象。子ども・片手・体をひねる持ち方は扱わない"
                            : "取っ手が無いので、側面の高さの真ん中を持つとした。NIOSH の式は健康な大人の作業者が対象で、子ども・片手・体をひねる持ち方は扱わない");
                    }
                    // 取っ手の握りやすさ（2026-12-07。SERVICE_READINESS 113）
                    var grip = CheckModels.Grip(dna);
                    if (grip.HasValue)
                    {
                        var g = grip.Value;
                        ctx.AddMetric("handleOffMm", g.OffMm);
                        res.Assumptions.Add($"{g.Part}：太さ {F(g.ThickMm, "0")} mm・長さ {F(g.LengthMm, "0")} mm（いちばん細い寸法と長い寸法）。"
                            + (g.Tool
                                ? $"手に持って力を入れる道具の取っ手は、太さ {F(g.MinMm, "0")}〜{F(g.MaxMm, "0")} mm で、手のいちばん広い所より長く（ふつう 4〜6 インチ。{F(g.MinLengthMm, "0")} mm を下限にした）：NIOSH の手工具の手引き"
                                : $"運ぶ取っ手は、太さ {F(g.MinMm, "0")}〜{F(g.MaxMm, "0")} mm・長さ {F(g.MinLengthMm, "0")} mm 以上が握りやすい：NIOSH の持ち上げの手引きの表 6")
                            + $"。外れる量 {F(g.OffMm, "0")} mm");
                    }
                    if (!r.PinchN.HasValue && !r.SurfaceC.HasValue && !r.TipDeg.HasValue && !r.FallJ.HasValue && !r.Lift.HasValue && !grip.HasValue && dna.FindBehavior("support_body") == null)
                        res.Limits.Add("関節・加熱部・床に置く形・空中に浮かぶ機能がないため、測れる項目がない");
                    res.Limits.Add("角のとがり・電気の感電・誤った使い方は扱わない");
                    break;
                }
                case ExperimentCatalog.KeepTemp:
                {
                    float start = plan.Get("keep", "startC"), limit = plan.Get("keep", "limitC"), air = plan.Get("keep", "ambientC"), hours = plan.Get("keep", "hours");
                    _keep = CheckModels.Keep(dna, start, air, limit, hours);
                    var r = _keep;
                    if (!r.HasContainer) { res.Limits.Add("格納部がないため、中身の温度を計算できない"); ctx.Aux = start; break; }
                    ctx.AddMetric("keepRatio", hours > 0f ? r.HoldHours / hours : 0f);
                    ctx.AddMetric("holdHours", r.HoldHours);
                    ctx.AddMetric("endTempC", r.EndC);
                    res.Assumptions.Add($"{r.Container}の中身は容積の {F(BlockCoefficients.V("contentFill") * 100f, "0")}% で {F(r.ContentKg, "0.00")} kg、熱容量は水と同じ。断熱材の厚み {F(r.InsulationM * 1000f, "0")} mm");
                    res.Assumptions.Add($"熱の通りやすさ UA = {F(r.UaWPerK, "0.00")} W/K、温度が変わる速さの目安 τ = {F(r.TauH, "0.0")} 時間。中身の温度 T(t) = T∞ ＋ (T0 − T∞) e^(−t/τ)");
                    res.Assumptions.Add(r.Sealed ? "防水パッキンで密閉していて、においも漏れにくい" : $"防水パッキンがないので、すき間から熱が {F(BlockCoefficients.V("leakFactor") * 100f, "0")}% 多く出入りし、においも漏れる");
                    if (Mathf.Abs(r.ActiveW) > 0f) res.Assumptions.Add($"加温・冷却の機能で中身へ {F(r.ActiveW, "0.0")} W の熱を入れ続ける");
                    if (!r.Holds) res.Limits.Add($"{F(r.HoldHours, "0.0")} 時間で {F(limit, "0")} °C を越える。保ちたい時間 {F(hours, "0.#")} 時間より短い");
                    res.Limits.Add("ふたを開ける回数、日差し、中身の量の違いは扱わない");
                    ctx.Aux = start;
                    break;
                }
                case ExperimentCatalog.StrengthCheck:
                {
                    float wind = plan.Has("wind") ? plan.Get("wind", "speed") : 0f;
                    float? crush = plan.Has("fragile") ? plan.Get("fragile", "crushN") : (float?)null;
                    _str = CheckModels.Strength(dna, wind, crush);
                    var r = _str;
                    if (r.HoldRatio.HasValue)
                    {
                        ctx.AddMetric("holdRatio", r.HoldRatio.Value);
                        if (r.HoldKg.HasValue) ctx.AddMetric("holdKg", r.HoldKg.Value);
                        res.Assumptions.Add($"{r.HoldBy}の取り付けの力 {F(r.HoldN, "0")} N を、重さ × g × 揺れの倍率 {F(BlockCoefficients.V("shakeFactor"), "0.0")} = {F(r.NeedN, "0")} N と比べる");
                    }
                    if (r.WindRatio.HasValue && plan.Has("wind"))
                    {
                        ctx.AddMetric("windRatio", r.WindRatio.Value);
                        ctx.AddMetric("blowAwayMs", r.BlowAwayMs);
                        res.Assumptions.Add($"風速 {F(wind, "0")} m/s の風の力 = ½ × 空気の密度 × 抗力係数 × 正面の面積 {F(r.FrontAreaM2, "0.00")} m² × 風速² = {F(r.DragN, "0.0")} N。{(r.HoldN > 0f ? "取り付け具" : "床との摩擦")}で押さえる力 {F(r.ResistN, "0")} N");
                    }
                    if (r.SqueezeRatio.HasValue)
                    {
                        ctx.AddMetric("squeezeRatio", r.SqueezeRatio.Value);
                        res.Assumptions.Add($"つかむ力 {F(r.GripN, "0")} N を、物がつぶれる力 {F(crush ?? 0f, "0")} N と比べる");
                    }
                    if (!r.HoldRatio.HasValue && !r.WindRatio.HasValue && !r.SqueezeRatio.HasValue)
                        res.Limits.Add("取り付け具・つかむ機能がなく、床にも置かないため、測れる項目がない");
                    res.Limits.Add("部品が折れる・割れる強さ、突風、くり返しの疲れは扱わない");
                    break;
                }
                case ExperimentCatalog.NightRoad:
                {
                    float speed = plan.Get("car", "speedKmh");
                    var r = CheckModels.Night(dna, speed);
                    ctx.AddMetric("visibleM", r.VisibleM);
                    ctx.AddMetric("visibleMarginM", r.MarginM);
                    res.Assumptions.Add($"夜、下向きのライトの車から {F(r.VisibleM, "0")} m 先で{r.By}に気づく");
                    res.Assumptions.Add($"時速 {F(speed, "0")} km の車が止まるのに要る距離 = 速さ × 反応 {F(BlockCoefficients.V("reactionSec"), "0.0#")} 秒 ＋ 速さ² ÷ (2 × 摩擦係数 × g) = {F(r.StopM, "0")} m");
                    res.Limits.Add("雨の夜・街灯・対向車のまぶしさ、光や反射材の向きは扱わない");
                    break;
                }
                case ExperimentCatalog.NoiseCheck:
                {
                    float amb = plan.Get("noise", "ambientDb");
                    var r = CheckModels.Noise(dna, amb);
                    if (r.OperatingDb.HasValue)
                    {
                        ctx.AddMetric("operatingNoiseDb", r.OperatingDb.Value);
                        res.Assumptions.Add($"動く部品 {r.Sources} 個の音を足し合わせた 1 m 先の大きさ = {F(r.OperatingDb.Value, "0")} dB。いちばん大きいのは{r.Loudest}。品番がなければ同じ種類の中央値");
                        if (r.FanNote != null) res.Assumptions.Add(r.FanNote);
                    }
                    if (r.HeardM.HasValue)
                    {
                        ctx.AddMetric("alertHeardM", r.HeardM.Value);
                        res.Assumptions.Add($"1 m 先で {F(r.AlertDb ?? 0f, "0")} dB の知らせる音は、距離が 2 倍で 6 dB 小さくなる。周りの騒音 {F(amb, "0")} dB より {F(BlockCoefficients.V("audibleMarginDb"), "0")} dB 大きければ気づく");
                    }
                    var voice = dna.FindBehavior("play_audio");
                    if (voice != null)
                    {
                        float vdb = dna.GetParameter("play_audio", "loudnessDb", 70f);
                        ctx.AddMetric("voiceClearM", VoiceModel.ClearRangeM(vdb, amb));
                        ctx.BlockPowerW += VoiceModel.PowerW(vdb);
                        res.Assumptions.Add($"1 m 先で {F(vdb, "0")} dB の声は、周りの騒音 {F(amb, "0")} dB より {F(BlockCoefficients.V("speechSnrDb"), "0")} dB 大きい所まで聞き取れる = {F(VoiceModel.ClearRangeM(vdb, amb), "0.0")} m");
                    }
                    if (!r.OperatingDb.HasValue && !r.HeardM.HasValue) res.Limits.Add("モーター・ファン・推進ユニット・ポンプ・スピーカーのどれもないため、測れる項目がない");
                    res.Limits.Add("耳ざわりな音の高さ、反響、壁で遮られる分は扱わない");
                    break;
                }
                case ExperimentCatalog.GuidedWalk:
                {
                    if (dna.FindBehavior("navigate") == null) { res.Limits.Add("道案内の機能がないため、曲がり角を知らせられない"); break; }
                    int turns = Mathf.RoundToInt(plan.Get("route", "turns"));
                    float speed = plan.Get("route", "speedMps");
                    float g = dna.GetParameter("navigate", "vibrationG", 1f), notice = dna.GetParameter("navigate", "noticeM", 10f);
                    float gps = BlockParts.GpsErrorM(dna, out string by);
                    var r = GuideModel.Evaluate(g, notice, dna.Mount, gps, turns, speed, plan.Seed);
                    ctx.AddMetric("turnRate", r.Rate);
                    ctx.AddMetric("missedTurns", r.Turns - r.Made);
                    ctx.BlockPowerW += r.PowerW;
                    res.Assumptions.Add($"曲がり角の {F(notice, "0")} m 手前で {F(g, "0.0")} G の振動で知らせる。{(gps >= 0f ? $"位置は{by}で、±{F(gps, "0")} m ずれる（曲がり角ごとにシードで決める）" : "")}");
                    res.Assumptions.Add($"気づいて曲がり始めるまで {F(BlockCoefficients.V("navReactionSec"), "0.0")} 秒、その間に {F(BlockCoefficients.V("navReactionSec") * speed, "0.0")} m 歩く。{MountJa(dna)}で振動に気づく強さは {F(r.FeelG, "0.00")} G");
                    if (gps < 0f) res.Limits.Add("GPS のセンサーも、スマホとつなぐ無線もないため、曲がり角の位置が分からない");
                    else if (!r.Felt) res.Limits.Add($"振動 {F(g, "0.0")} G が、{MountJa(dna)}で気づく強さ {F(r.FeelG, "0.00")} G より弱く、知らせに気づかない");
                    else if (r.Made < r.Turns) res.Limits.Add($"{r.Turns - r.Made} か所で、知らせが遅れて曲がり角を通り過ぎた（GPS のずれで近くで知らせた）");
                    res.Limits.Add("曲がる向きの見分け（右・左の振動の違い）、道の混み具合、GPS が届かない屋内は扱わない");
                    break;
                }
                case ExperimentCatalog.StepOver:
                {
                    float h = plan.Get("step", "heightM");
                    var r = CheckModels.Step(dna);
                    if (!r.Ground) { res.Limits.Add("床を走る発明ではない"); break; }
                    _maxStep = r.MaxStepM;
                    _cleared = r.MaxStepM >= h - 1e-4f;
                    ctx.AddMetric("stepCleared", _cleared ? 1f : 0f);
                    ctx.AddMetric("maxStepM", r.MaxStepM);
                    res.Assumptions.Add(r.By != null
                        ? $"{r.By}で越えられる段差 {F(r.WheelLimitM * 100f, "0.0")} cm。車輪は h = r (1 − 1/√(1+μ²))、摩擦係数 μ = {F(BlockCoefficients.V("wheelStepFriction"), "0.0")}"
                        : "車輪・クローラー・脚がないので、段差を越えられない");
                    res.Assumptions.Add($"床から本体の底までの高さ {F(r.ClearanceM * 100f, "0.0")} cm。これより高い段差には底がつかえる");
                    if (!_cleared) res.Limits.Add($"高さ {F(h * 100f, "0")} cm の段差を越えられない。越えられるのは {F(r.MaxStepM * 100f, "0.0")} cm まで");
                    res.Limits.Add("車輪は自分の力だけで段の角に乗り上がる計算。ほかの車輪に押される分、勢い、斜めに越えるとき、段差を下りるときは扱わない");
                    break;
                }
            }
        }

        public override void AfterTick(SimContext ctx)
        {
            if (_id == ExperimentCatalog.KeepTemp && _keep.HasContainer)
            {
                float hours = ctx.Plan.Get("keep", "hours");
                ctx.Aux = CheckModels.KeepTempAt(_keep, ctx.Plan.Get("keep", "startC"), ctx.Plan.Get("keep", "ambientC"), ctx.T / CheckScenario.PlaybackSec * hours);
            }
            else if (_id == ExperimentCatalog.StrengthCheck && _str.WindRatio.HasValue && ctx.Plan.Has("wind"))
            {
                // 風に負けると、風下へ押し流される（再生の見本）
                float push = _str.WindRatio.Value < 1f ? Mathf.Min(1.5f, 0.2f * ctx.T * ctx.T) : 0.01f * Mathf.Sin(ctx.T * 9f);
                float dir = ctx.Plan.Get("wind", "directionDeg") * Mathf.Deg2Rad;
                ctx.Device = new Vector3(Mathf.Sin(dir) * push, ctx.Device.y, Mathf.Cos(dir) * push);
            }
            else if (_id == ExperimentCatalog.StepOver && ctx.Dna.Mount == "ground")
            {
                if (_front <= 0f) _front = Mathf.Max(0.05f, ctx.Dna.Parts.Max(p => p.Position.z + LayoutFixer.Half(p).z));
                float h = ctx.Plan.Get("step", "heightM");
                float z = CheckScenario.StepStartZ + CheckScenario.StepSpeed * ctx.T;
                float stopAt = CheckScenario.StepEdgeZ - _front;
                if (!_cleared) z = Mathf.Min(z, stopAt);
                // 越えられるときは、段の上に乗った分だけ高くなる（前の端が段に乗ってから、長さの半分で上がり切る）
                float up = _cleared ? Mathf.Clamp01((z - stopAt) / Mathf.Max(0.05f, _front)) * h : 0f;
                ctx.Device = new Vector3(0f, up, z);
                ctx.Aux = z - stopAt;
            }
        }
    }
}
