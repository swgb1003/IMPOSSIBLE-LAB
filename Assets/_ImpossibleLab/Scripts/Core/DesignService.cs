using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ImpossibleLab.Core
{
    /// <summary>S02 の段階表示。実際の処理段階に対応させ、擬似的な％は出さない。</summary>
    public enum DesignStage { IntentAnalysis, FeatureSelection, PartDesign, Assembly, Complete }

    public static class DesignStageText
    {
        public static readonly DesignStage[] All = { DesignStage.IntentAnalysis, DesignStage.FeatureSelection, DesignStage.PartDesign, DesignStage.Assembly, DesignStage.Complete };
        public static string Label(DesignStage s)
        {
            switch (s)
            {
                case DesignStage.IntentAnalysis: return "意図解析";
                case DesignStage.FeatureSelection: return "機能選定";
                case DesignStage.PartDesign: return "部品設計";
                case DesignStage.Assembly: return "組み立て";
                default: return "完成";
            }
        }
    }

    public enum DesignStatus { Success, Unsupported, InvalidInput, Failed, Offline, Cancelled }

    public sealed class DesignOutcome
    {
        public DesignStatus Status;
        public InventionDna Dna;
        public ValidationReport Report;
        public string Message = "";
        public string Source = "offline";
        public List<string> DesignPoints = new List<string>();
        public List<string> Suggestions = new List<string>();
        /// <summary>AI が設計と一緒に提案した実験計画（アプリで検証を通ったものだけ）。</summary>
        public List<ProposedPlan> Plans = new List<ProposedPlan>();
        /// <summary>検証に通らなかった実験計画の理由（黙って捨てない）。</summary>
        public List<string> PlanErrors = new List<string>();
        /// <summary>
        /// 実験計画は設計のあとに別に頼む（プロキシが plansLater を返したとき。2026-12-03）。
        /// 設計の答えから計画を外して、設計の待ち時間を短くするため。承認を待つ間に POST /v1/plan で頼む。
        /// </summary>
        public bool PlansLater;
    }

    /// <summary>AI が提案した実験計画1案。</summary>
    public sealed class ProposedPlan
    {
        public string Title = "", Aim = "";
        public ExperimentPlan Plan;
    }

    public sealed class RevisionOutcome
    {
        public DesignStatus Status;
        public RevisionProposal Proposal;
        public string Message = "";
    }

    public interface IInventionDesignService
    {
        string DisplayName { get; }
        Task<DesignOutcome> GenerateAsync(string requestText, IProgress<DesignStage> progress, CancellationToken ct);
        Task<RevisionOutcome> ReviseAsync(InventionDna current, RainExperimentResult lastExperiment, string requestText, CancellationToken ct);
    }

    public static class RequestRules
    {
        public const int MaxRequestLength = 200;
        public static string Check(string text)
        {
            // 発明の依頼と改良の依頼の両方に使う
            if (string.IsNullOrWhiteSpace(text)) return "依頼を入力するか、例から選んでください";
            if (text.Trim().Length > MaxRequestLength) return $"{MaxRequestLength} 文字以内で入力してください";
            return null;
        }
    }

    /// <summary>
    /// 利用者が発明の名前を変えるときの決まり（2026-12-09）。設計の検証（DnaJson の name）と同じく、前後の空白を除き、
    /// 書式のタグとして読まれる山かっこと制御文字を普通の文字にして、1〜40 字。改行は断る。
    /// </summary>
    public static class NameRules
    {
        /// <summary>問題があればその知らせ、無ければ null（clean に使う名前）。</summary>
        public static string Check(string text, out string clean)
        {
            clean = null;
            if (text != null && (text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0)) return "名前は 1 行で入れてください";
            var s = PlainText.Of((text ?? "").Trim());
            if (s.Length == 0) return "名前を入れてください";
            if (s.Length > LabCatalog.MaxNameLength) return $"名前は {LabCatalog.MaxNameLength} 字までです";
            clean = s;
            return null;
        }

        /// <summary>声から入れた名前の終わりの句点を取る（「雨よけ帽子。」→「雨よけ帽子」）。</summary>
        public static string FromSpeech(string text) => (text ?? "").Trim().TrimEnd('。', '.', '．', '、', ',').Trim();
    }

    /// <summary>
    /// ネットワーク不要のサンプル設計サービス（仕様2 MUST-11, 6.3）。AIではないことをUIに明示する。
    /// キーワードでサンプル設計図を選び、必ず DnaJson で検証する。
    /// </summary>
    public sealed class OfflineDesignService : IInventionDesignService
    {
        readonly Dictionary<string, string> _samples; // 種類（下の Kinds のキー） -> json
        readonly int _stageDelayMs;

        /// <param name="samples">種類 → 設計図の JSON。種類は Kinds のキー（protection・mobility・carrier と、機能ブロックの例 sun_shade など）。</param>
        public OfflineDesignService(Dictionary<string, string> samples, int stageDelayMs = 0)
        {
            _samples = samples;
            _stageDelayMs = stageDelayMs;
        }

        public string DisplayName => "見本の設計図";

        static readonly string[] RainWords = { "雨", "傘", "濡れ", "ぬれ", "防水", "かさ", "umbrella", "rain" };
        static readonly string[] MobilityWords = { "飛", "靴", "シューズ", "浮", "移動" };
        static readonly string[] CarrierWords = { "運", "荷物", "ついてくる", "追従", "ロボット" };

        /// <summary>依頼文からサンプル設計図の種類を決める（上から順に判定）。機能ブロックの例は代表6件の AI 設計（評価セット r03・r15・r18・r09・r22・r05）と、
        /// 機能 第1弾の 7 件（評価セット f01〜f04・f06〜f08）、第2弾の 8 件（g01〜g08）、第3弾の 7 件（h01〜h07）。見本の一覧には出さず、話した・書いた依頼で選ぶ。
        /// 持ち上げは「荷物」を含むことがあるので運搬より先に見る。画面は「画面が割れない」（衝撃吸収）に当たらないよう「画面に」「画面で」だけを見る。</summary>
        public static readonly (string Key, string[] Words)[] Kinds =
        {
            // 分野の実験 15 種類（2026-12-25）。言葉が短い前からの見本（「雨」「傘」「水やり」「えさ」など）に当たらないよう先に判定する
            ("wind_up", new[] { "ぜんまい", "オルゴール" }),
            ("body_assist", new[] { "腰の負担", "腰を助け", "腰が楽", "腰を楽" }),
            ("boat", new[] { "ボート", "水に浮", "池に浮" }),
            ("water_filter", new[] { "にごった水", "水をきれい", "ろ過", "浄水" }),
            ("parachute", new[] { "パラシュート", "落下傘" }),
            ("windmill", new[] { "風車", "風力", "水車" }),
            ("cooking", new[] { "鍋", "おかゆ", "煮込" }),
            ("magnifier", new[] { "拡大鏡", "虫めがね", "ルーペ", "老眼" }),
            ("circuit", new[] { "ショート", "非常停止", "ヒューズ" }),
            ("medicine", new[] { "薬" }),
            ("handrail", new[] { "手すり", "すべり止め", "滑り止め" }),
            ("quiet", new[] { "耳当て", "イヤーマフ", "耳栓", "防音" }),
            ("laundry", new[] { "洗濯", "洗って乾か" }),
            ("away", new[] { "枯れ", "水耕" }),
            ("music", new[] { "楽器", "鍵盤", "演奏" }),
            ("protection", RainWords),
            ("motion_bin", new[] { "ゴミ箱", "ごみ箱", "フタ", "ふた" }), // 動作プログラムの見本（「近づ」で検知の見本に当たらないよう先に判定）
            ("motion_light", new[] { "点く", "点灯", "センサーライト", "人感" }), // 動作プログラムの見本2（照明の見本より先に判定）
            // 機能 第1弾（D-66）。「暑いので風を」は日よけより、「知らせ」「教えて」は検知より先に判定する
            ("spray", new[] { "水をまく", "水まき", "水やり", "じょうろ", "花壇", "水をかけ" }),
            ("breeze", new[] { "扇風機", "風を当て", "風を送", "そよ風" }),
            ("display", new[] { "画面に", "画面で", "表示", "大きな文字", "文字で見せ", "掲示" }),
            ("attach", new[] { "くっつ", "貼り付", "はりつ", "磁石", "吸盤" }),
            ("voice", new[] { "読み上げ", "声で", "音声", "しゃべ" }),
            ("phone", new[] { "スマホに知らせ", "スマホに通知", "スマホへ知らせ", "スマホへ通知", "郵便", "ポスト" }),
            ("guide", new[] { "道案内", "曲がり角", "曲がる角", "道を教え", "ナビ" }),
            // 機能 第2弾（D-68）。「肩」は「いす」より、「映す」は「暗い」（照明）より先に判定する
            ("vacuum", new[] { "掃除機", "吸い取", "吸い込", "ゴミを吸", "ごみを吸" }),
            ("scrub", new[] { "拭い", "拭き", "モップ", "こすって", "磨" }),
            ("purify", new[] { "空気清浄", "花粉", "空気をきれい" }),
            ("humidify", new[] { "加湿", "乾燥", "アロマ", "香り" }),
            ("dispense", new[] { "えさ", "給餌", "決まった量" }),
            ("massage", new[] { "肩", "もんで", "もみ", "マッサージ", "ほぐ" }),
            ("seat", new[] { "スツール", "いす", "椅子", "座れ", "腰掛" }),
            ("projector", new[] { "プロジェクター", "映して", "映す" }),
            // 機能 第3弾（D-69）。「ふくら」は「落と」（衝撃吸収）より、「発電」は「ライト」（照明）より、「折りたた」は「日よけ」より先に判定する
            ("hoist", new[] { "吊り上げ", "吊るし", "巻き上げ", "ウインチ" }),
            ("conveyor", new[] { "コンベア", "流して運" }),
            ("turntable", new[] { "回転台", "ターンテーブル", "回して見せ" }),
            ("airbag", new[] { "ふくら", "膨ら", "エアバッグ" }),
            ("generator", new[] { "発電", "電気を作", "手回し" }),
            ("folding", new[] { "折りたた", "たためる", "たたんで" }),
            ("brake", new[] { "ブレーキ", "転がっていかない" }),
            ("sun_shade", new[] { "日陰", "日差し", "日よけ", "日傘", "暑" }),
            ("lighting", new[] { "照ら", "ライト", "暗く", "暗い", "夜道" }),
            ("heating", new[] { "温め", "あたため", "暖", "寒", "ヒーター" }),
            ("lifting", new[] { "持ち上げ", "棚", "段ボール", "だんボール" }),
            ("sensing", new[] { "気づ", "検知", "教えて", "知らせ", "近づ", "見守" }),
            ("impact", new[] { "落と", "割れ", "衝撃" }),
            ("mobility", MobilityWords),
            ("carrier", CarrierWords),
        };

        public static string KindOf(string requestText)
        {
            string text = (requestText ?? "").Trim().ToLowerInvariant();
            foreach (var (key, words) in Kinds) if (words.Any(text.Contains)) return key;
            return null;
        }

        public async Task<DesignOutcome> GenerateAsync(string requestText, IProgress<DesignStage> progress, CancellationToken ct)
        {
            var err = RequestRules.Check(requestText);
            if (err != null) return new DesignOutcome { Status = DesignStatus.InvalidInput, Message = err };

            progress?.Report(DesignStage.IntentAnalysis);
            await Pause(ct);
            string category = KindOf(requestText);

            progress?.Report(DesignStage.FeatureSelection);
            await Pause(ct);
            if (category == null || !_samples.TryGetValue(category, out var json))
            {
                var cat = category == null ? null : LabCatalog.Category(category);
                return new DesignOutcome
                {
                    Status = DesignStatus.Unsupported,
                    Message = cat == null
                        ? "この依頼に合う見本の設計図がありません"
                        : $"{cat.LabelJa}の見本の設計図は、この版にはまだありません",
                    Suggestions = { "AI につながると、自由な依頼から設計できます" },
                };
            }

            progress?.Report(DesignStage.PartDesign);
            await Pause(ct);
            var report = DnaJson.Parse(json);
            if (!report.IsValid)
                return new DesignOutcome { Status = DesignStatus.Failed, Report = report, Message = "見本の設計図が検証を通りませんでした：" + report.Summary };

            var dna = report.Dna;
            var points = new List<string>();
            foreach (var b in dna.Behaviors)
            {
                var info = LabCatalog.Behavior(b.Type);
                points.Add(info.LabelJa + "：" + string.Join("、", info.Parameters.Select(p => $"{p.LabelJa} {LabCatalog.FormatValue(p, b.Parameters[p.Key])}")));
            }
            return new DesignOutcome
            {
                Status = DesignStatus.Success, Dna = dna, Report = report, Source = "offline",
                Message = "見本の設計図を使いました", DesignPoints = points,
            };
        }

        public async Task<RevisionOutcome> ReviseAsync(InventionDna current, RainExperimentResult last, string requestText, CancellationToken ct)
        {
            var err = RequestRules.Check(requestText);
            if (err != null) return new RevisionOutcome { Status = DesignStatus.InvalidInput, Message = err };
            await Pause(ct);
            var proposal = OfflineRevisionRules.Propose(current, requestText);
            if (proposal.Operations.Count == 0)
                return new RevisionOutcome { Status = DesignStatus.Unsupported, Proposal = proposal, Message = "見本の決まりでは、この依頼に対応できません" };
            return new RevisionOutcome { Status = DesignStatus.Success, Proposal = proposal, Message = proposal.Summary };
        }

        async Task Pause(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (_stageDelayMs > 0) await Task.Delay(_stageDelayMs, ct);
        }
    }

    /// <summary>オフライン改良ルール。キーワード→許可された update_parameter 操作。</summary>
    public static class OfflineRevisionRules
    {
        sealed class Rule
        {
            public string[] Words;
            public string Behavior, Parameter;
            public float Delta;
            public string Text;
            /// <summary>このカテゴリの発明にだけ使う（null なら全カテゴリ）。</summary>
            public string Category;
            /// <summary>この言葉を含む依頼には使わない（「風上に寄せて」で姿勢安定まで強めないため）。</summary>
            public string[] Unless;
        }

        static readonly Rule[] Rules =
        {
            // 防護（ハンズフリー雨具）
            new Rule { Category = "protection", Words = new[] { "横", "側面", "吹き込", "斜め" }, Behavior = "rain_shield", Parameter = "skirtLength", Delta = 0.25f, Text = "側面カバーを伸ばして横からの雨を防ぐ" },
            new Rule { Category = "protection", Words = new[] { "範囲", "広", "大き" }, Behavior = "rain_shield", Parameter = "radius", Delta = 0.2f, Text = "防護半径を広げる" },
            new Rule { Category = "protection", Words = new[] { "狭", "小さ", "コンパクト", "軽" }, Behavior = "rain_shield", Parameter = "radius", Delta = -0.15f, Text = "防護半径を小さくする" },
            new Rule { Category = "protection", Words = new[] { "風上", "雨の来る", "傾け" }, Behavior = "follow_head", Parameter = "windLead", Delta = 0.5f, Text = "雨の傾きに合わせて風上へ寄る" },
            new Rule { Category = "protection", Words = new[] { "低く", "近づけ", "下げ" }, Behavior = "follow_head", Parameter = "heightOffset", Delta = -0.1f, Text = "頭上との距離を縮める" },
            new Rule { Category = "protection", Words = new[] { "高く", "上げ" }, Behavior = "follow_head", Parameter = "heightOffset", Delta = 0.1f, Text = "頭上との距離を広げる" },
            new Rule { Category = "protection", Words = new[] { "漏れ", "遮水" }, Behavior = "rain_shield", Parameter = "effectiveness", Delta = 0.05f, Text = "遮水効率を上げる" },
            // 運搬（追従運搬ロボット）
            new Rule { Category = "carrier", Words = new[] { "よけ", "避け", "回避", "ぶつか", "障害" }, Behavior = "avoid_obstacle", Parameter = "detectionRange", Delta = 0.8f, Text = "障害物の検知距離を延ばしてよける" },
            new Rule { Category = "carrier", Words = new[] { "速", "遅れ", "急い" }, Behavior = "follow_user", Parameter = "speed", Delta = 0.4f, Text = "追従速度を上げる" },
            new Rule { Category = "carrier", Words = new[] { "近く", "そば", "離れないで" }, Behavior = "follow_user", Parameter = "followDistance", Delta = -0.3f, Text = "追従距離を縮める" },
            new Rule { Category = "carrier", Words = new[] { "離れて", "距離をとって", "遠く" }, Behavior = "follow_user", Parameter = "followDistance", Delta = 0.4f, Text = "追従距離を広げる" },
            new Rule { Category = "carrier", Words = new[] { "重い", "たくさん", "積", "大きな荷物" }, Behavior = "carry_load", Parameter = "capacity", Delta = 10f, Text = "積載量を増やす" },
            // 移動（空飛ぶ靴）
            new Rule { Category = "mobility", Words = new[] { "高く", "浮", "上がら" }, Behavior = "hover", Parameter = "maxHeight", Delta = 0.5f, Text = "最大高度を上げる" },
            new Rule { Category = "mobility", Words = new[] { "高く", "浮", "上がら", "揚力" }, Behavior = "hover", Parameter = "lift", Delta = 0.2f, Text = "揚力を上げる" },
            new Rule { Category = "mobility", Words = new[] { "速", "遅い", "時間がかか" }, Behavior = "move_forward", Parameter = "thrust", Delta = 0.25f, Text = "推力を上げる" },
            new Rule { Category = "mobility", Words = new[] { "速", "遅い", "時間がかか" }, Behavior = "move_forward", Parameter = "speedLimit", Delta = 0.6f, Text = "速度上限を上げる" },
            new Rule { Category = "mobility", Words = new[] { "ゆっくり", "安全" }, Behavior = "move_forward", Parameter = "speedLimit", Delta = -0.4f, Text = "速度上限を下げる" },
            // 共通
            new Rule { Words = new[] { "風", "安定", "揺れ", "ぶれ", "流され" }, Unless = new[] { "風上" }, Behavior = "stabilize", Parameter = "stabilizationStrength", Delta = 0.3f, Text = "姿勢安定を強めて風で揺れにくくする" },
            // 6週目：機能ブロック（分類に関係なく、発明にその機能があれば使う）
            new Rule { Words = new[] { "明る", "照らし" }, Behavior = "illuminate", Parameter = "lumens", Delta = 150f, Text = "照明を明るくする" },
            new Rule { Words = new[] { "日陰", "日差し", "まぶし" }, Behavior = "sun_shade", Parameter = "radius", Delta = 0.2f, Text = "日よけを広げる" },
            new Rule { Words = new[] { "温か", "暖か", "寒" }, Behavior = "heat", Parameter = "powerW", Delta = 5f, Text = "加温の電力を上げる" },
            new Rule { Words = new[] { "涼し", "冷や", "暑" }, Behavior = "cool", Parameter = "powerW", Delta = 5f, Text = "冷却の電力を上げる" },
            new Rule { Words = new[] { "衝撃", "壊れ", "割れ" }, Behavior = "impact_cushion", Parameter = "thicknessM", Delta = 0.01f, Text = "緩衝材を厚くする" },
            // 硬くすると、つぶれは小さく（∝ 1/√k）、衝撃は大きく（∝ √k）なる。docs/blocks.md 4章
            new Rule { Words = new[] { "硬く", "つぶれ", "底つき" }, Behavior = "impact_cushion", Parameter = "stiffness", Delta = 5000f, Text = "緩衝材を硬くして、つぶれ切らないようにする" },
            new Rule { Words = new[] { "落とさ", "しっかり", "滑ら" }, Behavior = "grip", Parameter = "gripForceN", Delta = 20f, Text = "つかむ力を強める" },
            new Rule { Words = new[] { "持ち上げ" }, Behavior = "lift_load", Parameter = "speed", Delta = 0.1f, Text = "持ち上げる速さを上げる" },
            new Rule { Words = new[] { "重い" }, Behavior = "lift_load", Parameter = "maxLoadKg", Delta = 5f, Text = "持ち上げられる重さを増やす" },
            new Rule { Words = new[] { "遠く" }, Behavior = "detect", Parameter = "rangeM", Delta = 3f, Text = "検知距離を延ばす" },
            new Rule { Words = new[] { "広く", "死角", "見逃" }, Behavior = "detect", Parameter = "fovDeg", Delta = 120f, Text = "検知の視野を広げる" },
            new Rule { Words = new[] { "目立", "聞こえ", "知らせ" }, Behavior = "alert", Parameter = "loudnessDb", Delta = 10f, Text = "通知の音を大きくする" },
            new Rule { Words = new[] { "目立", "見え", "知らせ" }, Behavior = "alert", Parameter = "lightLumens", Delta = 100f, Text = "通知の光を明るくする" },
            new Rule { Words = new[] { "坂", "上れ", "登れ" }, Behavior = "drive", Parameter = "maxSlopeDeg", Delta = 5f, Text = "上れる坂の角度を上げる" },
            // 2026-12-01：機能 第1弾の追加
            new Rule { Words = new[] { "遠く", "届", "勢い" }, Behavior = "spray_water", Parameter = "pressureKPa", Delta = 100f, Text = "水の圧力を上げて遠くまで届かせる" },
            new Rule { Words = new[] { "広く", "まんべん", "全体" }, Behavior = "spray_water", Parameter = "sprayDeg", Delta = 20f, Text = "水の広がりを広げる" },
            new Rule { Words = new[] { "強く", "涼し", "風" }, Behavior = "blow_air", Parameter = "airSpeed", Delta = 3f, Text = "風を強くする" },
            new Rule { Words = new[] { "文字", "読め", "大きく" }, Behavior = "show_display", Parameter = "charHeightMm", Delta = 20f, Text = "文字を大きくする" },
            new Rule { Words = new[] { "画面", "見え", "明る" }, Behavior = "show_display", Parameter = "brightnessNits", Delta = 600f, Text = "画面を明るくする" },
            new Rule { Words = new[] { "早く開", "すぐ開", "待た" }, Behavior = "open_close", Parameter = "triggerM", Delta = 0.5f, Text = "もっと手前から開き始める" },
            new Rule { Words = new[] { "外れ", "しっかり", "落ち" }, Behavior = "attach", Parameter = "holdForceN", Delta = 30f, Text = "取り付けの力を強くする" },
            new Rule { Words = new[] { "声", "聞こえ", "聞き取" }, Behavior = "play_audio", Parameter = "loudnessDb", Delta = 10f, Text = "声を大きくする" },
            new Rule { Words = new[] { "電波", "届", "遠く" }, Behavior = "notify_phone", Parameter = "txPowerDbm", Delta = 6f, Text = "電波を強くする" },
            new Rule { Words = new[] { "早め", "通り過ぎ", "曲がれ" }, Behavior = "navigate", Parameter = "noticeM", Delta = 5f, Text = "曲がり角の手前で早めに知らせる" },
            new Rule { Words = new[] { "振動", "気づ" }, Behavior = "navigate", Parameter = "vibrationG", Delta = 1f, Text = "振動を強くする" },
            // 2026-12-01：機能 第2弾
            new Rule { Words = new[] { "吸", "ゴミ", "取り残" }, Behavior = "vacuum", Parameter = "airflowM3h", Delta = 40f, Text = "吸い込む風量を増やす" },
            new Rule { Words = new[] { "汚れ", "落ち", "ピカピカ" }, Behavior = "scrub", Parameter = "pressN", Delta = 10f, Text = "押し付ける力を強くする" },
            new Rule { Words = new[] { "空気", "花粉", "ほこり" }, Behavior = "purify_air", Parameter = "airflowM3h", Delta = 60f, Text = "風量を増やして空気を早くきれいにする" },
            new Rule { Words = new[] { "加湿", "乾燥", "潤" }, Behavior = "humidify", Parameter = "mistMlH", Delta = 150f, Text = "霧の量を増やす" },
            new Rule { Words = new[] { "多く", "増や" }, Behavior = "dispense", Parameter = "portionG", Delta = 10f, Text = "1回の量を増やす" },
            new Rule { Words = new[] { "少なく", "減ら" }, Behavior = "dispense", Parameter = "portionG", Delta = -10f, Text = "1回の量を減らす" },
            new Rule { Words = new[] { "強く", "効" }, Unless = new[] { "弱く" }, Behavior = "massage", Parameter = "pressN", Delta = 10f, Text = "押す力を強くする" },
            new Rule { Words = new[] { "痛", "弱く", "やさし" }, Behavior = "massage", Parameter = "pressN", Delta = -10f, Text = "押す力を弱くする" },
            // 2026-12-01：機能 第3弾
            new Rule { Words = new[] { "重い", "吊" }, Behavior = "hoist", Parameter = "maxLoadKg", Delta = 10f, Text = "巻き上げられる重さを増やす" },
            new Rule { Words = new[] { "速く巻", "早く巻", "巻き上げを速" }, Behavior = "hoist", Parameter = "speed", Delta = 0.1f, Text = "巻き上げる速さを上げる" },
            new Rule { Words = new[] { "たくさん", "流" }, Behavior = "convey", Parameter = "beltSpeed", Delta = 0.1f, Text = "ベルトを速くして、たくさん運ぶ" },
            new Rule { Words = new[] { "滑", "落ち", "ゆっくり" }, Behavior = "rotate_table", Parameter = "rpm", Delta = -2f, Text = "ゆっくり回して、載せた物を滑らせない" },
            new Rule { Words = new[] { "早く", "間に合" }, Behavior = "inflate", Parameter = "inflateSec", Delta = -0.2f, Text = "早くふくらむようにする" },
            new Rule { Words = new[] { "発電", "電気" }, Behavior = "generate_power", Parameter = "useMinutes", Delta = 10f, Text = "回す・踏む時間を延ばして、たくさん発電する" },
            new Rule { Words = new[] { "小さく", "コンパクト", "入らな" }, Behavior = "fold", Parameter = "sections", Delta = 1f, Text = "たたむ段数を増やして小さくする" },
            new Rule { Words = new[] { "すぐ広", "早く広", "早く開" }, Behavior = "fold", Parameter = "openSec", Delta = -1f, Text = "広げる時間を短くする" },
            new Rule { Words = new[] { "止ま", "転が", "ブレーキ" }, Behavior = "brake_stop", Parameter = "brakeForceN", Delta = 100f, Text = "ブレーキの力を強くする" },
            // 2026-12-25：分野の機能 22
            new Rule { Words = new[] { "長く動", "長い時間", "たくさん巻" }, Behavior = "spring_drive", Parameter = "turns", Delta = 5f, Text = "ぜんまいを多く巻いて長く動かす" },
            new Rule { Words = new[] { "ゆっくり閉", "静かに閉", "バタン" }, Behavior = "soft_stop", Parameter = "closeSec", Delta = 2f, Text = "もっとゆっくり閉める" },
            new Rule { Words = new[] { "腰", "楽に", "助けて", "強く助け" }, Behavior = "assist_motion", Parameter = "assistForceN", Delta = 60f, Text = "助ける力を強くする" },
            new Rule { Words = new[] { "沈ま", "浮", "たくさん載せ" }, Behavior = "float_on_water", Parameter = "floatVolumeL", Delta = 4f, Text = "浮きの体積を増やす" },
            new Rule { Words = new[] { "速く進", "流れに負け", "早く渡" }, Behavior = "propel_water", Parameter = "thrustN", Delta = 4f, Text = "押す力を強くする" },
            new Rule { Words = new[] { "速く進", "早く渡" }, Behavior = "propel_water", Parameter = "speedLimit", Delta = 0.5f, Text = "速さの上限を上げる" },
            new Rule { Words = new[] { "にごり", "きれいに", "澄" }, Unless = new[] { "早く", "速く" }, Behavior = "purify_water", Parameter = "flowLpm", Delta = -0.5f, Text = "ゆっくり流して、にごりをよく取る" },
            new Rule { Words = new[] { "早くろ過", "早く通", "速く通" }, Behavior = "purify_water", Parameter = "flowLpm", Delta = 0.5f, Text = "水を速く流して、早く終わらせる" },
            new Rule { Words = new[] { "ゆっくり降", "そっと", "着地" }, Behavior = "glide_down", Parameter = "areaM2", Delta = 0.3f, Text = "風を受ける面積を広げて、ゆっくり降ろす" },
            new Rule { Words = new[] { "早く温", "早く煮", "早く沸", "早く調理" }, Behavior = "heat_cook", Parameter = "powerW", Delta = 200f, Text = "加熱の電力を上げる" },
            new Rule { Words = new[] { "焦げ", "こげ" }, Behavior = "heat_cook", Parameter = "powerW", Delta = -150f, Text = "弱火にして、底の温度を下げる" },
            new Rule { Words = new[] { "焦げ", "こげ", "むら", "混ぜ" }, Behavior = "stir", Parameter = "rpm", Delta = 20f, Text = "速く混ぜて、温めむらを減らす" },
            new Rule { Words = new[] { "大きく見", "拡大", "読みやす" }, Behavior = "magnify", Parameter = "magnify", Delta = 1f, Text = "倍率を上げて大きく見せる" },
            new Rule { Words = new[] { "まぶし", "やわらか" }, Behavior = "soften_light", Parameter = "transmission", Delta = -0.2f, Text = "光を通す割合を下げて、まぶしさをおさえる" },
            new Rule { Words = new[] { "早く止", "すぐ止" }, Behavior = "protect_circuit", Parameter = "stopSec", Delta = -0.1f, Text = "危ないときに早く止める" },
            new Rule { Words = new[] { "電流", "熱くな" }, Behavior = "protect_circuit", Parameter = "ratingA", Delta = 5f, Text = "流せる電流を大きくする" },
            new Rule { Words = new[] { "分けて", "見つけ", "取り出し", "探" }, Behavior = "store_sort", Parameter = "slots", Delta = 2f, Text = "分ける数を増やして、見つけやすくする" },
            new Rule { Words = new[] { "当てられ", "番号", "桁" }, Behavior = "lock_access", Parameter = "digits", Delta = 2f, Text = "番号の桁数を増やして、当てられにくくする" },
            new Rule { Words = new[] { "すべ", "滑" }, Behavior = "prevent_slip", Parameter = "friction", Delta = 0.15f, Text = "まさつの大きい物にして、すべりにくくする" },
            new Rule { Words = new[] { "寄りかか", "支え", "しっかり", "丈夫" }, Behavior = "support_lean", Parameter = "ratedLoadN", Delta = 500f, Text = "支えられる力を大きくする" },
            new Rule { Words = new[] { "静か", "うるさ", "音を" }, Behavior = "block_sound", Parameter = "coverPct", Delta = 5f, Text = "すき間を減らして、音をさえぎる" },
            new Rule { Words = new[] { "汚れ", "落ち", "しっかり洗" }, Behavior = "wash", Parameter = "washMin", Delta = 10f, Text = "長く洗って、汚れを落とす" },
            new Rule { Words = new[] { "早く乾", "乾か" }, Behavior = "dry", Parameter = "airSpeed", Delta = 1f, Text = "布に当たる風を強くして、早く乾かす" },
            new Rule { Words = new[] { "水やり", "水がもつ", "留守", "枯れ" }, Behavior = "grow", Parameter = "waterStoreL", Delta = 1.5f, Text = "ためる水を増やす" },
            new Rule { Words = new[] { "高い音" }, Behavior = "play_tone", Parameter = "pitchHz", Delta = 100f, Text = "音を高くする" },
            new Rule { Words = new[] { "低い音" }, Behavior = "play_tone", Parameter = "pitchHz", Delta = -100f, Text = "音を低くする" },
            new Rule { Words = new[] { "大きな音", "大きい音", "聞こえ" }, Behavior = "play_tone", Parameter = "strikeN", Delta = 3f, Text = "強く鳴らして、音を大きくする" },
            new Rule { Words = new[] { "遅れ", "すぐ反応", "反応を" }, Behavior = "play_control", Parameter = "delayMs", Delta = -10f, Text = "動くまでの遅れを短くする" },
        };

        /// <summary>
        /// 機能ブロックごとのおすすめの依頼文（上の規則で必ず改良案になる言い方）。既存3カテゴリ以外の発明の例と、結果画面の改善案に使う。
        /// </summary>
        static readonly (string behavior, string request)[] BehaviorRequests =
        {
            ("illuminate", "もっと明るくして"), ("sun_shade", "日陰を広げて"), ("heat", "もっと温かくして"), ("cool", "もっと涼しくして"),
            ("impact_cushion", "落としても壊れなくして"), ("grip", "落とさずしっかりつかんで"), ("lift_load", "もっと速く持ち上げて"),
            ("detect", "もっと遠く広く気づいて"), ("alert", "もっと目立つように知らせて"), ("drive", "急な坂も上れるようにして"),
            ("stabilize", "風で揺れないようにして"),
            ("spray_water", "もっと遠くまで水を届かせて"), ("blow_air", "もっと強い風にして"), ("show_display", "文字をもっと大きくして"),
            ("open_close", "待たずにすぐ開いて"), ("attach", "外れないように付けて"), ("play_audio", "声をもっと大きくして"),
            ("notify_phone", "電波を遠くまで届かせて"), ("navigate", "曲がり角を早めに知らせて"),
            ("vacuum", "もっと強く吸い込んで"), ("scrub", "汚れをもっと落として"), ("purify_air", "空気を早くきれいにして"),
            ("humidify", "もっと加湿して"), ("dispense", "1回の量を増やして"), ("massage", "もっと強くもんで"),
            ("hoist", "もっと重い物も吊り上げて"), ("convey", "もっとたくさん流して運んで"), ("rotate_table", "もっとゆっくり回して"),
            ("inflate", "もっと早くふくらませて"), ("generate_power", "もっと発電して"), ("fold", "もっと小さくたたんで"),
            ("brake_stop", "坂でしっかり止まって"),
            // 2026-12-25：分野の機能 22
            ("spring_drive", "もっと長く動くようにして"),
            ("soft_stop", "もっとゆっくり閉めて"),
            ("assist_motion", "もっと腰を助けて"),
            ("float_on_water", "もっと沈まないようにして"),
            ("propel_water", "流れに負けずに速く進んで"),
            ("purify_water", "水のにごりをもっと取って"),
            ("glide_down", "もっとゆっくり降ろして"),
            ("heat_cook", "もっと早く温めて"),
            ("stir", "温めむらをなくして"),
            ("magnify", "もっと大きく見せて"),
            ("soften_light", "まぶしくないようにして"),
            ("protect_circuit", "危ないときに早く止めて"),
            ("store_sort", "もっと見つけやすくして"),
            ("lock_access", "番号を当てられにくくして"),
            ("prevent_slip", "ぬれてもすべらなくして"),
            ("support_lean", "もっとしっかり支えて"),
            ("block_sound", "もっと静かにして"),
            ("wash", "汚れをもっと落として"),
            ("dry", "もっと早く乾かして"),
            ("grow", "留守でも枯れなくして"),
            ("play_tone", "もっと大きな音で鳴らして"),
            ("play_control", "遅れなくすぐ反応して"),
        };

        /// <summary>計測項目 → その値を良くする依頼文（どの機能を変えるか）。</summary>
        static readonly (string metric, string behavior)[] MetricBehavior =
        {
            ("footIlluminance", "illuminate"), ("illuminanceMin", "illuminate"), ("shadeRatio", "sun_shade"), ("sunExposureW", "sun_shade"),
            ("temperatureGain", "heat"), ("timeToTarget", "heat"), ("peakImpactG", "impact_cushion"), ("dropCount", "grip"),
            ("liftTime", "lift_load"), ("detectionRate", "detect"), ("alertRange", "alert"), ("climbedRatio", "drive"), ("climbTime", "drive"),
            ("gardenCoverRatio", "spray_water"), ("waterReachM", "spray_water"), ("breezeAtTargetMs", "blow_air"), ("breezeReachM", "blow_air"),
            ("readMarginM", "show_display"), ("readableM", "show_display"), ("openWaitSec", "open_close"), ("holdKg", "attach"),
            ("voiceClearM", "play_audio"), ("phoneMarginDb", "notify_phone"), ("phoneRangeM", "notify_phone"), ("turnRate", "navigate"), ("missedTurns", "navigate"),
            ("pickedRatio", "vacuum"), ("inletSpeedMs", "vacuum"), ("stainLeft", "scrub"), ("airChangesH", "purify_air"), ("cleanHalfMin", "purify_air"),
            ("humidityPct", "humidify"), ("massageKPa", "massage"),
            ("conveyRatio", "convey"), ("conveyPerMin", "convey"), ("slideMargin", "rotate_table"), ("inflateMarginSec", "inflate"),
            ("selfPowerRatio", "generate_power"), ("generatedWh", "generate_power"), ("bagFitRatio", "fold"), ("foldedM", "fold"), ("slopeHoldRatio", "brake_stop"),
            // 2026-12-25：分野の実験
            ("springRunSec", "spring_drive"), ("slamSpeedMps", "soft_stop"), ("lowBackLoadRatio", "assist_motion"), ("assistShare", "assist_motion"), ("buoyancyRatio", "float_on_water"),
            ("waterCourseSec", "propel_water"), ("waterSpeedMps", "propel_water"), ("clearTurbidity", "purify_water"), ("landingSpeedMps", "glide_down"), ("landingG", "glide_down"),
            ("cookMinutes", "heat_cook"), ("unevenC", "stir"), ("readRatio", "magnify"), ("glareRatio", "soften_light"), ("pageLux", "illuminate"),
            ("emergencyStopSec", "protect_circuit"), ("takeSec", "store_sort"), ("guessPct", "lock_access"), ("slipMargin", "prevent_slip"), ("leanMargin", "support_lean"),
            ("insideDb", "block_sound"), ("dirtRemovedPct", "wash"), ("dryHours", "dry"), ("waterDaysRatio", "grow"), ("toneDb", "play_tone"),
            ("responseMs", "play_control"),
        };

        /// <summary>機能ごとの依頼文とは別の言い方が必要な計測項目（同じ機能でも、変える値が違う）。</summary>
        static readonly (string metric, string behavior, string request)[] MetricRequests =
        {
            ("cushionCompression", "impact_cushion", "緩衝材を硬くして"),
            ("painRatio", "massage", "痛くないように弱くして"),
            ("liftTime", "hoist", "もっと速く巻き上げて"),
            ("deploySec", "fold", "すぐ広げられるようにして"),
            ("cleanMinutes", "purify_water", "もっと早く通して"),
            ("scorchMarginC", "heat_cook", "焦げないようにして"),
            ("unevenC", "heat_cook", "焦げないようにして"),
        };

        /// <summary>この計測項目を良くするための依頼文（発明にその機能がなければ null）。加温・冷却は発明にある方を選ぶ。</summary>
        public static string RequestForMetric(InventionDna dna, string metric)
        {
            if (dna?.Program != null)
            {
                if (metric == "reactionTime") return "もっと早く開いて";
                if (metric == "expectationRate") return "もっと早く開いて"; // 既定の実験（留まる2秒）では開くまでの時間が効く
            }
            foreach (var (m, b, req) in MetricRequests) if (m == metric && dna.FindBehavior(b) != null) return req;
            foreach (var (m, b) in MetricBehavior)
            {
                if (m != metric) continue;
                string behavior = b == "heat" && dna.FindBehavior("heat") == null && dna.FindBehavior("cool") != null ? "cool" : b;
                if (dna.FindBehavior(behavior) == null) continue;
                foreach (var (bb, req) in BehaviorRequests) if (bb == behavior) return req;
            }
            return null;
        }

        /// <summary>
        /// S03 の例の依頼文。既存3カテゴリはこれまでの例、それ以外は発明にある機能ブロックの依頼文（最大4件）。
        /// </summary>
        public static IEnumerable<string> SuggestedRequestsFor(InventionDna dna)
        {
            if (dna == null) return Suggested["protection"];
            if (dna.Program != null)
            {
                bool joint = dna.Parts.Any(x => x.Joint != null);
                var prog = joint ? new List<string> { "もっと早く開いて", "5秒開けておいて", "もっと遠くから反応して" } : new List<string> { "10秒点けておいて", "もっと遠くから反応して" };
                prog.AddRange(BehaviorRequests.Where(x => dna.FindBehavior(x.behavior) != null && x.behavior != "detect").Select(x => x.request));
                return prog.Take(4).ToList();
            }
            if (Suggested.TryGetValue(dna.Category ?? "", out var s)) return s;
            var list = BehaviorRequests.Where(x => dna.FindBehavior(x.behavior) != null).Select(x => x.request).Take(4).ToList();
            return list.Count > 0 ? list : Suggested["protection"];
        }

        static readonly Dictionary<string, string[]> Suggested = new Dictionary<string, string[]>
        {
            ["protection"] = new[] { "風上に寄せて", "風に流されないようにして", "もう少し低くして", "防ぐ範囲を広げて" },
            ["carrier"] = new[] { "障害物をよけて", "もっと速くついてきて", "重い荷物も運んで", "もっと近くでついてきて" },
            ["mobility"] = new[] { "風で揺れないようにして", "もっと速く飛んで", "もっと高く飛んで", "ゆっくり安全に飛んで" },
        };

        static readonly Dictionary<string, string> Capabilities = new Dictionary<string, string>
        {
            ["protection"] = "防護範囲 / 横からの雨 / 風への強さ / 高さ / 遮水効率",
            ["carrier"] = "障害物の回避 / 追従速度 / 追従距離 / 積載量 / 揺れにくさ",
            ["mobility"] = "高度・揚力 / 速さ / 揺れにくさ",
        };

        public static IEnumerable<string> SuggestedRequests => Suggested["protection"];
        public static IEnumerable<string> SuggestedRequestsFor(string category) =>
            category != null && Suggested.TryGetValue(category, out var s) ? s : Suggested["protection"];

        // ---- 動作プログラムの改良（仕様 28.8 オフライン）：ルールの値だけを変える（update_rule） ----
        static readonly string[] FasterWords = { "早く開", "速く開", "すぐ開", "早く反応", "すばやく", "素早く", "もっと早く" };
        static readonly string[] HoldWords = { "開けておい", "開けたまま", "長く開", "点けておい", "長く点", "ついたまま", "秒" };
        static readonly string[] FartherWords = { "遠くから", "手前で", "早めに" };

        static void ProposeProgram(InventionDna dna, string text, RevisionProposal p, List<string> texts)
        {
            if (dna?.Program == null) return;
            var rules = dna.Program.Rules.Where(r => r.Enabled && r.Trigger == ProgramRule.Rise).ToList();
            // 速く：最初に関節を動かすルールの「動かす速さ」を上げる（関節の上限まで）
            if (FasterWords.Any(text.Contains))
                foreach (var r in rules)
                {
                    int i = r.Do.FindIndex(a => a.Action == ProgramAction.MoveJoint);
                    if (i < 0) continue;
                    var a = r.Do[i]; var j = dna.FindPart(a.Joint)?.Joint;
                    if (j == null) continue;
                    float now = a.Speed ?? j.Speed;
                    if (now >= j.Speed - 1e-3f) { p.Notes.Add($"動かす速さは、すでに関節の上限の {j.Speed:0.##}{(j.IsHinge ? "°/秒" : " m/秒")} です"); break; }
                    p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = r.Id, RuleField = "speed", Index = i, Value = UnityEngine.Mathf.Min(j.Speed, now * 1.5f) });
                    texts.Add("動かす速さを上げる");
                    break;
                }
            // 長く：最初の wait を「N秒」（数字がなければ +2 秒）にする
            if (HoldWords.Any(text.Contains))
                foreach (var r in rules)
                {
                    int i = r.Do.FindIndex(a => a.Action == ProgramAction.Wait);
                    if (i < 0) continue;
                    var m = System.Text.RegularExpressions.Regex.Match(text, @"([0-9０-９]+(?:\.[0-9]+)?)\s*秒");
                    float sec = r.Do[i].Seconds + 2f;
                    if (m.Success && float.TryParse(m.Groups[1].Value.Normalize(System.Text.NormalizationForm.FormKC), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) sec = v;
                    sec = UnityEngine.Mathf.Clamp(sec, ProgramCatalog.MinWait, ProgramCatalog.MaxWait);
                    if (UnityEngine.Mathf.Approximately(sec, r.Do[i].Seconds)) break;
                    p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = r.Id, RuleField = "seconds", Index = i, Value = sec });
                    texts.Add($"待つ時間を {sec:0.#} 秒にする");
                    break;
                }
            // 遠くから：距離の条件を 0.5 m 広げる（検知距離まで）
            if (FartherWords.Any(text.Contains))
                foreach (var r in rules)
                {
                    int i = r.When.FindIndex(c => c.Sensor == "target_distance" && (c.Op == "<" || c.Op == "<="));
                    if (i < 0) continue;
                    float max = dna.GetParameter("detect", "rangeM", 3f);
                    float v = UnityEngine.Mathf.Min(max, r.When[i].Value + 0.5f);
                    if (UnityEngine.Mathf.Approximately(v, r.When[i].Value)) { p.Notes.Add("反応する距離はすでに検知距離の上限です"); break; }
                    p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateRule, RuleId = r.Id, RuleField = "when", Index = i, Value = v });
                    texts.Add("反応する距離を広げる");
                    break;
                }
        }

        public static RevisionProposal Propose(InventionDna current, string request)
        {
            var p = new RevisionProposal { Source = "offline" };
            string text = request.Trim();
            var used = new HashSet<string>();
            var texts = new List<string>();
            ProposeProgram(current, text, p, texts);
            // 動作プログラムの改良になった言葉は、機能の値の規則には回さない（「遠く」が検知距離に当たるなど）
            if (p.Operations.Count > 0) { p.Summary = string.Join("、", texts); return p; }
            foreach (var rule in Rules)
            {
                if (rule.Category != null && rule.Category != current.Category) continue;
                if (!rule.Words.Any(text.Contains)) continue;
                if (rule.Unless != null && rule.Unless.Any(text.Contains)) continue;
                string key = rule.Behavior + "." + rule.Parameter;
                if (!used.Add(key)) continue;
                var b = current.FindBehavior(rule.Behavior);
                var info = LabCatalog.Behavior(rule.Behavior)?.Param(rule.Parameter);
                if (b == null || info == null) { p.Notes.Add($"{rule.Text}には、この発明に無い機能が必要です"); continue; }
                float now = b.Parameters.TryGetValue(rule.Parameter, out var cur) ? cur : info.Default; // あとから足した値（風上への寄せなど）は既定値から
                float target = UnityEngine.Mathf.Clamp(now + rule.Delta, info.Min, info.Max);
                // 音を出さない設計（0 dB）に 10 dB 足しても聞こえないので、聞こえる大きさから始める（2026-12-27）
                if (rule.Parameter == "loudnessDb" && rule.Delta > 0f) target = UnityEngine.Mathf.Max(target, UnityEngine.Mathf.Min(60f, info.Max));
                // 部品の能力を超える分は切られる（SERVICE_READINESS 126）：能力の高い品番があれば品番も替え、無ければ能力の上限まで
                var cap = rule.Delta > 0f ? PartModels.CapacityOf(current, b, rule.Parameter) : null;
                if (cap.HasValue && target > cap.Value.Value * 1.001f)
                {
                    var up = PartModels.StrongerModels(current, b, rule.Parameter);
                    var pick = up.FirstOrDefault(x => x.cap >= target * 0.999f);
                    if (pick.model == null && up.Count > 0) pick = up[up.Count - 1];
                    if (pick.model != null)
                    {
                        p.Operations.Add(new RevisionOperation { Op = RevisionOps.SetModel, PartId = pick.part.Id, Model = pick.model.Id });
                        p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = rule.Behavior, Parameter = rule.Parameter, Value = UnityEngine.Mathf.Min(target, pick.cap) });
                        texts.Add($"{LabCatalog.Part(pick.part.Type)?.LabelJa ?? pick.part.Type}を{pick.model.LabelJa}に替えて、{rule.Text}");
                        continue;
                    }
                    target = UnityEngine.Mathf.Max(now, cap.Value.Value);
                    if (UnityEngine.Mathf.Approximately(now, target) || target <= now) { p.Notes.Add($"{info.LabelJa}は、部品の能力の上限の {LabCatalog.FormatValue(info, now)} です"); continue; }
                }
                if (UnityEngine.Mathf.Approximately(now, target)) { p.Notes.Add($"{info.LabelJa}は、すでに範囲の端の {LabCatalog.FormatValue(info, now)} です"); continue; }
                p.Operations.Add(new RevisionOperation { Op = RevisionOps.UpdateParameter, BehaviorType = rule.Behavior, Parameter = rule.Parameter, Value = target });
                texts.Add(rule.Text);
            }
            if (p.Operations.Count == 0 && p.Notes.Count == 0)
            {
                if (current.Category != null && Capabilities.ContainsKey(current.Category))
                    p.Notes.Add("対応できる改良：" + Capabilities[current.Category]);
                p.Notes.Add("例：「" + string.Join("」「", SuggestedRequestsFor(current)) + "」");
            }
            // 機能が無い規則のメモは、改良案ができたときは出さない（言葉が別の分類の規則にも当たるため）
            if (p.Operations.Count > 0) p.Notes.RemoveAll(n => n.Contains("この発明に無い機能が必要です"));
            p.Summary = texts.Count > 0 ? string.Join("、", texts) : "改良案なし";
            return p;
        }
    }

    public static class LabClock
    {
        public static string NowIso() => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    }
}
