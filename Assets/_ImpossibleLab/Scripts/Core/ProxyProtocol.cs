using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Core
{
    /// <summary>AI設計プロキシとのやり取りの組み立てと解釈（通信そのものは Runtime 側）。ここは EditMode でテストする。</summary>
    public static class ProxyProtocol
    {
        public const int MaxResponseChars = 64 * 1024;

        /// <summary>
        /// 通信の取り決めの版（要求の x-ilab-protocol。2026-12-09、SERVICE_READINESS 17）。要求・応答の形や発明 DNA の版を、
        /// 古いサーバーやアプリが読めない形に変えたら上げ、proxy/src/version.ts の PROTOCOL_VERSION も同じ値にする。
        /// サーバーは古すぎるアプリに 426（app_outdated）、サーバーより新しいアプリに 409（server_outdated）を返し、その文を画面に出す。
        /// </summary>
        public const int Version = 1;
        public const string VersionHeader = "x-ilab-protocol";
        /// <summary>アプリの版（Application.version）を送る見出し。記録と問い合わせの手がかり用で、断る判断には使わない。</summary>
        public const string AppVersionHeader = "x-ilab-app";

        public static string DesignRequestJson(string requestText) => new JObject { ["request"] = requestText.Trim() }.ToString(Newtonsoft.Json.Formatting.None);

        public static string ReviseRequestJson(InventionDna current, RainExperimentResult last, string instruction)
        {
            var o = new JObject { ["dna"] = DnaJson.ToJObject(current), ["instruction"] = instruction.Trim() };
            if (last != null && !last.IsRain)
            {
                var c = last.Config;
                var lr = new JObject { ["mode"] = c.Mode, ["environment"] = last.Environment };
                foreach (var m in last.Metrics) lr[m.Key] = m.Value;
                if (last.Environment == LabEnvironments.ObstacleCourse) { lr["obstacleCount"] = c.ObstacleCount; lr["payloadKg"] = c.PayloadKg; }
                else if (last.Environment == LabEnvironments.FlightDeck) { lr["targetDistance"] = c.TargetDistance; lr["windSpeed"] = c.WindSpeed; lr["windDirectionDeg"] = c.WindDirectionDeg; }
                if (!string.IsNullOrEmpty(last.Scenario)) lr["scenario"] = last.Scenario;
                if (last.Passed.HasValue) lr["passed"] = last.Passed.Value;
                // 計算の前提の文（アプリが作る文。6 件まで）：値が変わらない理由（例：ファンが小さくて回転を下げられない）を AI が知るため（2026-12-07）
                if (last.Assumptions.Count > 0) lr["notes"] = new JArray(last.Assumptions.Take(6));
                o["lastResult"] = lr;
            }
            else if (last != null)
            {
                var c = last.Config;
                o["lastResult"] = new JObject
                {
                    ["mode"] = c.Mode, ["coverageRatio"] = last.CoverageRatio, ["wetnessScore"] = last.WetnessScore,
                    ["headHits"] = last.HeadHits, ["upperHits"] = last.UpperHits, ["lowerHits"] = last.LowerHits,
                    ["baselineHits"] = last.BaselineHits, ["deviceHits"] = last.DeviceHits, ["driftM"] = last.DriftM,
                    ["rainIntensity"] = c.RainIntensity, ["windSpeed"] = c.WindSpeed, ["windDirectionDeg"] = c.WindDirectionDeg,
                };
                if (last.RuntimeMinutes.HasValue) o["lastResult"]["runtimeMinutes"] = last.RuntimeMinutes.Value;
            }
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>HTTPの結果を設計結果に変換する。status 0 は通信失敗（オフライン扱い）。</summary>
        public static DesignOutcome ParseDesign(long httpStatus, string body, string transportError)
        {
            if (httpStatus == 0) return new DesignOutcome { Status = DesignStatus.Offline, Message = ReasonJa(0, null) };
            if (!TryParse(body, out var o)) return new DesignOutcome { Status = httpStatus >= 500 ? DesignStatus.Offline : DesignStatus.Failed, Message = httpStatus >= 500 ? ReasonJa(httpStatus, null) : $"AI の応答を読み取れません：HTTP {httpStatus}" };
            string status = o.Value<string>("status");
            string message = Clip(o.Value<string>("message"), 200);
            if (httpStatus != 200 || status == "error")
            {
                string code = o.Value<string>("code");
                bool offline = IsConnectivityProblem(httpStatus, code);
                return new DesignOutcome { Status = offline ? DesignStatus.Offline : DesignStatus.Failed, Message = offline ? ReasonJa(httpStatus, code) : string.IsNullOrEmpty(message) ? $"AI の側でエラーが起きました：HTTP {httpStatus}" : message };
            }
            if (status == "unsupported")
                return new DesignOutcome { Status = DesignStatus.Unsupported, Source = "ai", Message = string.IsNullOrEmpty(message) ? "この依頼は、この版では設計できません" : message, Suggestions = Strings(o["suggestions"], 3) };
            if (status != "ok" || !(o["dna"] is JObject dna))
                return new DesignOutcome { Status = DesignStatus.Failed, Message = "AI の応答に設計がありません" };
            var report = DnaJson.Parse(dna.ToString());
            if (!report.IsValid)
                return new DesignOutcome { Status = DesignStatus.Failed, Report = report, Source = "ai", Message = "AI の設計が検証を通りませんでした：" + report.Summary };
            // AI は座標を数字だけで決めるので、浮いた部品・深いめり込み・左右のずれを整える（位置だけ。実験の計算には使わない）
            // 値を補正した件数は、検証の結果（report.Summary）が画面に出す
            int moved = LayoutFixer.Apply(report.Dna);
            // 頭上追従の形（頭に付ける・浮かぶ）に合わない部品を外し、頭上からの高さの値を形に合わせる
            int dropped = HeadForm.FixParts(report.Dna);
            HeadForm.SyncHeight(report.Dna);
            MassBudget.SyncCanopy(report.Dna);
            var outcome = new DesignOutcome
            {
                Status = DesignStatus.Success, Dna = report.Dna, Report = report, Source = "ai",
                Message = (moved > 0 ? $"AI が設計し、部品の位置 {moved} 個を整えました" : "AI が設計しました") + (dropped > 0 ? $"。浮かぶ形に合わないベルト {dropped} 個を外しました" : ""),
                DesignPoints = Strings(o["designPoints"], 4),
            };
            ParsePlans(o["plans"], report.Dna, outcome.Plans, outcome.PlanErrors);
            outcome.PlansLater = o.Value<bool?>("plansLater") ?? false;
            return outcome;
        }

        public const int MaxPlans = 3;

        /// <summary>
        /// AI の実験計画案（{ title, aim, plan }）を、アプリの検証（ExperimentPlanJson）に通す。通らないものは理由だけ残す。
        /// </summary>
        public static void ParsePlans(JToken t, InventionDna dna, List<ProposedPlan> plans, List<string> errors)
        {
            if (!(t is JArray arr)) return;
            int i = 0;
            foreach (var item in arr.Take(MaxPlans))
            {
                i++;
                if (!(item is JObject po) || !(po["plan"] is JObject plan)) { errors.Add($"案{i}：形式が不正です"); continue; }
                string title = Clip(po.Value<string>("title"), 40);
                var r = ExperimentPlanJson.Parse(plan.ToString(Newtonsoft.Json.Formatting.None), dna);
                if (!r.IsValid) { errors.Add($"{(title.Length > 0 ? title : $"案{i}")}：{r.Summary}"); continue; }
                plans.Add(new ProposedPlan { Title = title.Length > 0 ? title : $"実験案{i}", Aim = Clip(po.Value<string>("aim"), 120), Plan = r.Plan });
            }
        }

        /// <summary>
        /// 実験計画だけの提案（POST /v1/plan）の答えを読む。検証を通った案を plans に、使えなかった理由を errors に入れる。
        /// つながらない・断られたときは plans は空のまま（標準の計画から選べる）。
        /// </summary>
        /// <param name="ruleNotes">プロキシが指示文の決まりで直した・外した内容（fixes・dropped。記録に残すだけ。2026-12-07）。</param>
        public static void ParsePlanResponse(long httpStatus, string body, string transportError, InventionDna dna, List<ProposedPlan> plans, List<string> errors, List<string> ruleNotes = null)
        {
            if (httpStatus == 0) { errors.Add(ReasonJa(0, null)); return; }
            if (!TryParse(body, out var o)) { errors.Add($"AI の応答を読み取れません：HTTP {httpStatus}"); return; }
            string status = o.Value<string>("status"), message = Clip(o.Value<string>("message"), 200);
            if (httpStatus != 200 || status == "error")
            {
                string code = o.Value<string>("code");
                errors.Add(IsConnectivityProblem(httpStatus, code) ? ReasonJa(httpStatus, code) : string.IsNullOrEmpty(message) ? $"AI の側でエラーが起きました：HTTP {httpStatus}" : message);
                return;
            }
            if (ruleNotes != null)
                foreach (var key in new[] { "fixes", "dropped" })
                    if (o[key] is JArray a) ruleNotes.AddRange(a.Select(x => Clip(PlainText.Of(x.Type == JTokenType.String ? (string)x : ""), 200)).Where(x => x.Length > 0));
            if (status != "ok") { errors.Add(string.IsNullOrEmpty(message) ? "この発明に合う実験の案を作れませんでした" : message); return; }
            ParsePlans(o["plans"], dna, plans, errors);
        }

        public static string PlanRequestJson(InventionDna current, string wish = null)
        {
            var o = new JObject { ["dna"] = DnaJson.ToJObject(current) };
            if (!string.IsNullOrWhiteSpace(wish)) o["wish"] = wish.Trim();
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        public static RevisionOutcome ParseRevision(long httpStatus, string body, string transportError)
        {
            if (httpStatus == 0) return new RevisionOutcome { Status = DesignStatus.Offline, Message = ReasonJa(0, null) };
            if (!TryParse(body, out var o)) return new RevisionOutcome { Status = httpStatus >= 500 ? DesignStatus.Offline : DesignStatus.Failed, Message = httpStatus >= 500 ? ReasonJa(httpStatus, null) : $"AI の応答を読み取れません：HTTP {httpStatus}" };
            string status = o.Value<string>("status");
            string message = Clip(o.Value<string>("message"), 200);
            if (httpStatus != 200 || status == "error")
            {
                string code = o.Value<string>("code");
                bool offline = IsConnectivityProblem(httpStatus, code);
                return new RevisionOutcome { Status = offline ? DesignStatus.Offline : DesignStatus.Failed, Message = offline ? ReasonJa(httpStatus, code) : string.IsNullOrEmpty(message) ? $"AI の側でエラーが起きました：HTTP {httpStatus}" : message };
            }
            if (status == "unsupported") return new RevisionOutcome { Status = DesignStatus.Unsupported, Message = string.IsNullOrEmpty(message) ? "この依頼では改良案を作れませんでした" : message };
            if (status != "ok" || !(o["proposal"] is JObject p)) return new RevisionOutcome { Status = DesignStatus.Failed, Message = "AI の応答に改良案がありません" };
            if (!RevisionEngine.TryParseProposal(p.ToString(), out var proposal, out var err))
                return new RevisionOutcome { Status = DesignStatus.Failed, Message = "AI の改良案が検証を通りませんでした：" + err };
            proposal.Source = "ai";
            return new RevisionOutcome { Status = DesignStatus.Success, Proposal = proposal, Message = proposal.Summary };
        }

        // 接続・混雑・鍵の問題だけをオフライン切替の対象にする。AIの出力が不正・拒否された場合はエラーとして見せる
        static readonly HashSet<string> ConnectivityCodes = new HashSet<string>
        {
            "no_api_key", "upstream_billing", "upstream_timeout", "upstream_unreachable", "upstream_rate_limited", "rate_limited", "upstream_auth", "upstream_error", "internal",
        };

        /// <summary>AI を使えなかった理由を、利用者に通じる言葉で返す（つながらない・混雑・上限・設定の問題を分ける）。</summary>
        public static string ReasonJa(long httpStatus, string code)
        {
            switch (code)
            {
                case "rate_limited": case "upstream_rate_limited": return "AI が混み合っているか、使える回数の上限に達しました";
                case "upstream_billing": return "AI の利用枠が残っていません";
                case "no_api_key": case "upstream_auth": return "AI の設定に問題があります";
                case "upstream_timeout": return "AI の応答が時間内に返りませんでした";
                case "upstream_unreachable": return "AI のサービスにつながりません";
                case "upstream_error": case "internal": return "AI の側で一時的なエラーが起きました";
            }
            if (httpStatus == 0) return "AI につながりません";
            if (httpStatus == 504) return "AI の応答が時間内に返りませんでした";
            return "AI の側で一時的なエラーが起きました";
        }

        public static bool IsConnectivityProblem(long httpStatus, string code) =>
            httpStatus == 503 || httpStatus == 504 || (code != null && ConnectivityCodes.Contains(code));

        static bool TryParse(string body, out JObject o)
        {
            o = null;
            if (string.IsNullOrEmpty(body) || body.Length > MaxResponseChars) return false;
            try { o = JObject.Parse(body); return true; }
            catch (Newtonsoft.Json.JsonException) { return false; }
        }

        static List<string> Strings(JToken t, int max) =>
            t is JArray a ? a.Where(x => x.Type == JTokenType.String).Select(x => Clip((string)x, 120)).Where(s => s.Length > 0).Take(max).ToList() : new List<string>();

        // サーバーと AI の文（エラーの理由・実験案の名前と狙い・説明）は画面にそのまま出すので、書式のタグとして読まれないようにする
        static string Clip(string s, int n) => string.IsNullOrEmpty(s) ? "" : PlainText.Of(s.Length > n ? s.Substring(0, n) : s);
    }
}
