using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ImpossibleLab.Core;
using UnityEngine;
using UnityEngine.Events;

namespace ImpossibleLab
{
    /// <summary>
    /// 編集の画面の「版の一覧」（2026-12-14、SERVICE_READINESS 137）：版を並べ、2 つの版の違いと実験の結果を比べ、選んだ版の中身で新しい版を作る。
    /// 前は「元に戻す」で 1 段ずつ捨てるしかなく、前の版と比べたり、良かった版を選んで戻ったりできなかった。
    /// </summary>
    public sealed partial class LabUI
    {
        const int VersionRowsPerPage = 6, DiffRowsPerPage = 6;
        int _verPage, _diffPage;
        string _diffFor;
        bool _versionsShown;

        void BuildVersions()
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var inv = App.Current;
            var cur = inv.Current;
            var all = VersionCompare.Lineage(inv);
            var newest = Enumerable.Reverse(all).ToList(); // 一覧は新しい順
            var pick = all.FirstOrDefault(d => d.Revision == App.VersionPick) ?? cur;
            var bas = all.FirstOrDefault(d => d.Revision == App.VersionBase) ?? cur;

            // 行の高さは作り方の行数で変わる（長い作り方は 2 行。切らない）。頁は高さで分ける
            string cy = "#" + ColorUtility.ToHtmlStringRGB(LabTheme.ConCy);
            string Title(InventionDna d)
            {
                var tags = new List<string>();
                if (d == cur) tags.Add("今の版");
                if (d == bas) tags.Add("比べる相手");
                return $"Rev.{d.Revision}" + (tags.Count > 0 ? $"<size=80%><color={cy}>　{string.Join("・", tags)}</color></size>" : "");
            }
            string Right(InventionDna d) { var g = ResultCriteria.Headline(VersionCompare.LastResult(inv, d.Revision)); return g != null ? $"{g.LabelJa} {VerValue(g)}" : "未実験"; }
            float RowH(InventionDna d) => c.RowHeight(PW, 64f, Title(d), VerHowMade(inv, d, all), Right(d)) + 4f;
            var starts = PageStarts(newest.Select(RowH).ToList(), VersionRowsPerPage * 68f);
            int pages = starts.Count;
            // 開いた直後は、選んでいる版が見えるページにする
            if (!_versionsShown) { int at = Mathf.Max(0, newest.IndexOf(pick)); _verPage = Mathf.Max(0, starts.FindLastIndex(st => st <= at)); }
            _versionsShown = true;
            _verPage = Mathf.Clamp(_verPage, 0, pages - 1);

            // 真ん中：選んだ版の立体と、その版の最後の実験
            ConProduct(pick, -1);
            // どの版の形かは立体の左上に書く（下の大きい数字と重ならないように）
            c.T(ProductX + 8f, ProductY + 30f, pick == cur ? $"Rev.{pick.Revision} の形（今の版）" : $"Rev.{pick.Revision} の形", 19f, LabTheme.ConInk, bold: true, halo: true);
            var pickRes = VersionCompare.LastResult(inv, pick.Revision);
            var pg = ResultCriteria.Headline(pickRes);
            if (pg != null) c.BigNumber(pg.ValueText, pg.Unit, $"Rev.{pick.Revision} の実験の{pg.LabelJa}{VerPass(pg)}");
            else c.BigWord("未実験", $"Rev.{pick.Revision} はまだ実験していません");

            // 左上：比べる相手から選んだ版への違い
            ConDiff(bas, pick);

            // 左下：2 つの版の実験の結果
            ConVersionResults(inv, bas, pick);

            // 右上：版の一覧（新しい順）
            c.Plate(RX, 78f, PW, 468f, "版の一覧");
            ConPager(RX, _verPage, pages, () => { _verPage--; Refresh(); }, () => { _verPage++; Refresh(); });
            var (from, to) = PageRange(starts, _verPage, newest.Count);
            float vy = 124f;
            for (int i = from; i < to; i++)
            {
                var d = newest[i]; int rev = d.Revision; bool on = d == pick;
                c.Row(RX, vy, PW, 64f, Title(d), VerHowMade(inv, d, all), Right(d),
                    sel: on, onClick: on ? (UnityAction)null : () => App.PickVersion(rev), name: "Version_" + rev);
                vy += RowH(d);
            }

            // 右下：選んだ版の記録
            c.Plate(RX, 558f, PW, 190f, "選んだ版", $"Rev.{pick.Revision}");
            var note = inv.NoteFor(pick.Revision);
            var info = new List<(string, string)>
            {
                ("作った", note != null && !string.IsNullOrEmpty(note.At) ? VerWhen(note.At) : "記録なし"),
                ("作り方", VerHowMade(inv, pick, all)),
            };
            if (note != null && !string.IsNullOrEmpty(note.Request)) info.Add(("頼んだ", note.Request));
            bool same = pick != cur && VersionCompare.SameDesign(cur, pick);
            string hint = pick == cur ? "今の版です。戻すときは、ほかの版を選びます"
                : same ? "今の版と同じ中身なので、戻す必要はありません"
                : $"戻すと、この中身で Rev.{inv.UsedMaxRevision + 1} を作ります。後の版も残ります";
            // 作り方・頼んだ文は切らずに折り返す。入りきらなければ右下の ◀ ▶ で送る（2026-12-20）
            var blocks = new List<(float h, System.Action<float> draw)>();
            foreach (var (label, value) in info)
            {
                float extra = c.NameHeight(value, 334f, 17f, false, 4);
                blocks.Add((28f + extra, yy => { c.T(RX + 20f, yy + 22f, label, 16f, LabTheme.ConMut); c.Name(RX + 100f, yy + 22f, 334f, value, 17f, maxLines: 4); }));
            }
            Color hintCol = same || pick == cur ? LabTheme.ConMut : LabTheme.ConCy;
            float hx = c.NameHeight(hint, 414f, 16f);
            blocks.Add((30f + hx, yy => c.Name(RX + 20f, yy + 26f, 414f, hint, 16f, hintCol)));
            ConBlocks("verinfo", 602f, 744f, blocks, new Rect(RX, 558f, PW, 190f), RX + 434f);

            int pickRev = pick.Revision;
            ConFrame(new List<ConBtn> { new ConBtn("編集に戻る", App.CloseVersions, ConKind.Quiet, 200f) },
                new ConBtn("この版に戻す", () => App.RestoreVersion(pickRev), ConKind.Primary, 260f, pick != cur && !same),
                right: new List<ConBtn> { new ConBtn("比べる相手にする", App.UseVersionAsBase, ConKind.Quiet, 230f, pick != bas) });
        }

        /// <summary>左上の板：比べる相手（Before）から選んだ版（After）への違い。</summary>
        void ConDiff(InventionDna bas, InventionDna pick)
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW;
            c.Plate(LX, 78f, PW, 468f, "違い");
            var lines = bas == pick ? new List<ChangeLine>() : VersionCompare.Changes(bas, pick);
            string key = bas.Revision + ">" + pick.Revision;
            if (key != _diffFor) { _diffFor = key; _diffPage = 0; }
            int pages = Mathf.Max(1, (lines.Count + DiffRowsPerPage - 1) / DiffRowsPerPage);
            _diffPage = Mathf.Clamp(_diffPage, 0, pages - 1);
            ConPager(LX, _diffPage, pages, () => { _diffPage--; Refresh(); }, () => { _diffPage++; Refresh(); });
            c.T(48f, 142f, bas == pick ? $"Rev.{pick.Revision} どうし" : $"比べる相手 Rev.{bas.Revision} → 選んだ版 Rev.{pick.Revision}", 16f, LabTheme.ConMut);
            if (bas == pick) { ConParasJa(48f, 176f, 414f, 530f, new[] { ("比べる相手と同じ版です。一覧からほかの版を選ぶと、違いが出ます", LabTheme.ConMut) }, 17f); return; }
            if (lines.Count == 0) { ConParasJa(48f, 176f, 414f, 530f, new[] { ("部品も値も同じです（名前と外観は比べません）", LabTheme.ConMut) }, 17f); return; }
            int shown = 0;
            foreach (var l in lines.Skip(_diffPage * DiffRowsPerPage).Take(DiffRowsPerPage))
            {
                float y = 156f + shown++ * 64f;
                bool pair = !string.IsNullOrEmpty(l.Before) || !string.IsNullOrEmpty(l.After);
                c.TLine(48f, y + 22f, 414f, l.Label, 17f, LabTheme.ConInk);
                if (pair) c.TLine(48f, y + 48f, 414f, $"{l.Before} → {l.After}", 18f, LabTheme.ConCy, bold: true);
            }
        }

        /// <summary>左下の板：2 つの版の最後の実験。同じ条件のときだけ差を出す。</summary>
        void ConVersionResults(SavedInvention inv, InventionDna bas, InventionDna pick)
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW;
            c.Plate(LX, 558f, PW, 190f, "実験の結果");
            var rows = bas == pick ? new[] { pick } : new[] { bas, pick };
            var res = rows.Select(d => VersionCompare.LastResult(inv, d.Revision)).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 626f + i * 30f;
                var g = ResultCriteria.Headline(res[i]);
                c.T(48f, y, $"Rev.{rows[i].Revision}", 17f, rows[i] == pick ? LabTheme.ConOr : LabTheme.ConMut, bold: true);
                c.TLine(130f, y, 332f, g != null ? $"{g.LabelJa} {VerValue(g)}{VerPass(g)}" : "未実験", 17f, g != null ? LabTheme.ConInk : LabTheme.ConMut);
            }
            if (rows.Length < 2) return;
            string note;
            if (res[0] == null || res[1] == null) note = "どちらかの版を実験すると、ここで比べられます";
            else if (!VersionCompare.Comparable(res[0], res[1])) note = "実験の条件が違うので、数字はそのまま比べられません";
            else
            {
                var a = ResultCriteria.Headline(res[0]); var b = ResultCriteria.Headline(res[1]);
                note = a != null && b != null && a.Key == b.Key && !a.YesNo
                    ? $"同じ条件の実験です。選んだ版は {(b.Value - a.Value).ToString("+0.0;-0.0;±0", CultureInfo.InvariantCulture)}{(a.Unit == "%" ? " ポイント" : string.IsNullOrEmpty(a.Unit) ? "" : " " + a.Unit)}"
                    : "同じ条件の実験です";
            }
            ConParasJa(48f, 690f, 414f, 744f, new[] { (note, LabTheme.ConMut) }, 16f);
        }

        /// <summary>その版をどう作ったか（改良の記録から）。</summary>
        static string VerHowMade(SavedInvention inv, InventionDna d, List<InventionDna> all)
        {
            var note = inv.NoteFor(d.Revision);
            if (note == null) return d == all.FirstOrDefault() && d.ParentRevision == null ? "最初の設計" : "記録なし";
            string how = note.Source == "ai" ? "AI の改良案" : note.Source == "offline" ? "見本の決まりの改良案" : "画面で変更";
            string what = !string.IsNullOrEmpty(note.Summary) ? note.Summary : note.Changes.FirstOrDefault()?.Label;
            return string.IsNullOrEmpty(what) ? how : $"{how}：{what}";
        }

        static string VerValue(GaugeReading g) => string.IsNullOrEmpty(g.Unit) ? g.ValueText : $"{g.ValueText} {g.Unit}";
        static string VerPass(GaugeReading g) => g.HasCriterion ? (g.Passed ? "・合格" : "・不合格") : "";

        /// <summary>記録の日時（yyyy-MM-ddTHH:mm:ss）を「MM-dd HH:mm」にする。</summary>
        static string VerWhen(string at) => at.Length >= 16 && at[10] == 'T' ? at.Substring(5, 11).Replace('T', ' ') : at;
    }
}
