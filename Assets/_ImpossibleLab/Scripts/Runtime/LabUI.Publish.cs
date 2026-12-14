using System.Collections.Generic;
using System.Linq;
using ImpossibleLab.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ImpossibleLab
{
    /// <summary>輪の計器コンソール：保存の画面から発明ライブラリへ公開する（確認・同意・送信）と、採用の知らせ。</summary>
    public sealed partial class LabUI
    {
        TMP_InputField _publishInput;

        /// <summary>公開の確認・同意・送信中の画面。保存の画面（Saved）の中の段。</summary>
        void BuildPublish(SavedInvention inv)
        {
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW, RX = ConsoleLayer.RX;
            var dna = inv.Current;
            // 実際に送る実験の数（今の版は今の計算のしかたで測ったものだけ・新しい 40 件まで。PublicationBuilder と同じ数え方）
            int experiments = PublicationBuilder.PublishedExperiments(inv).Count;
            var ink = LabTheme.ConInk; var mut = LabTheme.ConMut;

            if (App.Publish == PublishStep.Sending)
            {
                c.Dial();
                c.BigWord("送っています", "宛先：発明ライブラリー", LabTheme.ConCy);
                c.Plate(LX, 78f, PW, 468f, "公開する発明");
                ConParasJa(48f, 130f, 414f, 540f, new[] { ($"{dna.Name} Rev.{dna.Revision}", LabTheme.ConCy), ("試作品の3D と写真を作って送ります。数秒かかります", ink) }, 18f);
                ConFrame(new List<ConBtn>(), null);
                return;
            }

            // 真ん中は、写真に撮って載せる試作品そのもの
            ConProduct(dna, -1);
            c.T(ConsoleLayer.C.x, 650f, "この試作品を撮って、写真1枚として載せます", 17f, mut, anchor: 0);

            if (App.Publish == PublishStep.Confirm)
            {
                string request = string.IsNullOrWhiteSpace(inv.RequestText) ? "依頼の言葉の記録はありません" : ConsoleLayer.Fit(inv.RequestText.Trim(), 70);
                c.Plate(LX, 78f, PW, 468f, "公開するもの");
                ConParasJa(48f, 130f, 414f, 540f, new[]
                {
                    ("だれでも見られる", mut),
                    ($"名前・試作品の3D・写真1枚・実験 {experiments} 回の結果", ink),
                    ("発案者の表示：右で選ぶ", ink),
                    ("ログインした開発者だけが読める", mut),
                    ("依頼の言葉：" + request, ink),
                    ("部品としくみ", ink),
                    ("不合格も含む実験の条件と数値", ink),
                    ($"Rev.1 から Rev.{dna.Revision} までの改良の履歴", ink),
                }, 18f);
                c.Plate(LX, 558f, PW, 190f, "載せないもの");
                ConParasJa(48f, 606f, 414f, 742f, new[] { ("声そのもの", ink), ("ほかの保存した発明", ink), ("この端末の情報", ink) });

                bool anon = App.PublishAnonymous;
                c.Plate(RX, 78f, PW, 468f, "発案者の表示");
                c.Row(RX, 124f, PW, 64f, "匿名で載せる", "サイトには発案者とだけ出ます", sel: anon,
                    onClick: anon ? (UnityAction)null : () => App.SetPublishAnonymous(true), name: "PubAnon");
                c.Row(RX, 192f, PW, 64f, "表示名で載せる", "サイトに発案者のページができます", sel: !anon,
                    onClick: !anon ? (UnityAction)null : () => App.SetPublishAnonymous(false), name: "PubNamed");
                if (!anon)
                {
                    _publishInput = c.Input(RX + 20f, 276f, 414f, 56f, $"{LibraryLocal.MaxDisplayName} 文字までの表示名", LibraryLocal.MaxDisplayName, App.SetPublishName, strong: true);
                    _publishInput.SetTextWithoutNotify(App.PublishName);
                    ConParasJa(RX + 20f, 346f, 414f, 540f, new[] { ("本名でなくてかまいません。採用した人とのやりとりにも、この名前で出ます", mut) });
                }
                c.Plate(RX, 558f, PW, 190f, "載る場所");
                ConParasJa(RX + 20f, 606f, 414f, 742f, new[] { ("発明ライブラリーのサイト", ink), (App.SiteIsLocal ? "インターネットには出ません" : "インターネットのだれでも見られます", mut), ("公開はあとでやめられます", mut) });
                ConFrame(new List<ConBtn> { new ConBtn("やめる", App.CancelPublish, ConKind.Quiet, 140f) },
                    new ConBtn("同意の確認へ進む", App.PublishToConsent, ConKind.Primary, 300f));
                return;
            }

            // 同意：短い版（docs/PUBLISH_LIBRARY.md 6章）。全文はサイトの利用規約
            c.Plate(LX, 78f, PW, 670f, "公開の前に読んでください");
            ConParasJa(48f, 130f, 414f, 740f, new[]
            {
                ("この発明を発明ライブラリーに公開します。名前と3D、実験の結果は、だれでも見られます。", ink),
                ("依頼の言葉と設計の詳しい内容は、ログインした開発者だけが読めます。", ink),
                ("アイデアの権利はあなたに残ります。開発者は、許諾なく製品にしないことに同意しています。", ink),
                ("採用されたら知らせが届き、その先の条件は別に話し合います。", ink),
                ("公開すると、特許が取りにくくなることがあります。特許を考えているなら、公開の前に専門家に相談してください。", ink),
                ("試作品と実験は簡単な計算によるもので、安全や性能は保証しません。", ink),
                ("設計には AI の手伝いが入っています。", ink),
                ("公開はいつでも取り下げられます。", ink),
                ("採用されると、相手とあなただけが読める連絡の場ができます。", ink),
                ("18歳未満の人は、保護者の同意を得てから公開してください。", LabTheme.ConInk),
            }, 17f);
            c.Plate(RX, 78f, PW, 190f, "公開する内容");
            ConParasJa(RX + 20f, 130f, 414f, 262f, new[]
            {
                ($"{dna.Name} Rev.{dna.Revision}", LabTheme.ConCy),
                ("発案者の表示：" + (App.PublishAnonymous ? "匿名" : App.PublishName), ink),
                ($"実験 {experiments} 回・試作品の3D・写真1枚", ink),
            }, 18f);
            // 製品にするときの希望：開発者が連絡の前に読む（許諾ではない）
            c.Plate(RX, 280f, PW, 266f, "製品にするときの希望");
            float ty = 326f;
            foreach (var (id, label) in PublishTerms.All)
            {
                bool on = App.PublishTermsChoice == id;
                string termId = id;
                c.Row(RX, ty, PW, 50f, label, sel: on, onClick: on ? (UnityAction)null : () => App.SetPublishTerms(termId), size: 18f, name: "PubTerms_" + id);
                ty += 54f;
            }
            c.Plate(RX, 558f, PW, 190f, "利用規約");
            ConParasJa(RX + 20f, 606f, 414f, 742f, new[] { ("全文はサイトの利用規約にあります", ink), (App.TermsAddress, mut) });
            ConFrame(new List<ConBtn> { new ConBtn("やめる", App.CancelPublish, ConKind.Quiet, 140f), new ConBtn("戻る", App.PublishBack, ConKind.Normal, 120f) },
                new ConBtn("同意して公開する", App.AgreeAndPublish, ConKind.Primary, 320f));
        }

        /// <summary>保存の画面の「次にすること」の下：公開する・公開の状態・公開をやめる確認。</summary>
        void ConLibrarySection(SavedInvention inv)
        {
            var c = _con;
            const float RX = ConsoleLayer.RX;
            var ink = LabTheme.ConInk; var mut = LabTheme.ConMut;
            string id = inv?.Current.Id;
            var mine = App.MineFor(id);
            c.T(RX + 20f, 228f, "発明ライブラリー", 18f, mut, bold: true);

            if (App.Publish == PublishStep.ConfirmWithdraw && mine != null)
            {
                ConParasJa(RX + 20f, 248f, 414f, 402f, new[] { ("公開をやめますか", ink), ("サイトの一覧から消えます。すでに読まれた内容は戻せません", LabTheme.ConOr) });
                c.Button(RX + 20f, 408f, 200f, 52f, "やめない", App.CancelPublish, ConKind.Normal, 18f);
                c.Button(RX + 228f, 408f, 206f, 52f, "公開をやめる", App.ConfirmWithdraw, ConKind.Danger, 18f);
                return;
            }
            if (mine != null)
            {
                int wants = mine.WantsTotal;
                // 名前を変えたあと：公開中のページは、公開を更新するまで前の名前のまま（2026-12-09、D-97）
                bool renamed = !string.IsNullOrEmpty(mine.Name) && inv != null && mine.Name != inv.Current.Name;
                ConParasJa(RX + 20f, 248f, 414f, 402f, new[]
                {
                    ($"{mine.StatusJa}　Rev.{mine.Revision} を公開しています", LabTheme.ConCy),
                    ($"ほしい {wants} 人・採用 {mine.Adoptions.Count} 件", ink),
                    renamed ? ("公開中のページは前の名前のままです。「公開を更新する」で変わります", LabTheme.ConOr)
                            : ("ブラウザで " + App.SiteAddress + " を開くと見られます", mut),
                }, 17f);
                c.Button(RX + 20f, 408f, 200f, 52f, "公開を更新する", App.StartPublish, ConKind.Normal, 18f, App.PublishProblemNow == null);
                c.Button(RX + 228f, 408f, 206f, 52f, "公開をやめる", App.AskWithdraw, ConKind.Quiet, 18f);
                return;
            }
            string problem = App.PublishProblemNow;
            bool publishedBefore = id != null && App.Library != null && App.Library.Published.ContainsKey(id) && !App.MineLoaded;
            string note = App.PublishError != null ? "公開できませんでした：" + App.PublishError
                : problem ?? (publishedBefore ? "前に公開しています。サイトとつながると状態を読みます" : "開発者が読むサイトに載せます");
            ConParasJa(RX + 20f, 248f, 414f, 342f, new[] { (note, App.PublishError != null ? LabTheme.ConRed : problem != null ? mut : ink) }, 17f);
            c.Button(RX + 20f, 352f, 414f, 56f, "発明ライブラリーに公開する", App.StartPublish, ConKind.Normal, 20f, problem == null);
        }

        /// <summary>保存の画面の右下：公開したことがある端末だけ、サイトに発案者として入る番号を出す。</summary>
        void ConPairSection()
        {
            if (App.Mine.Count == 0) return;
            var c = _con;
            const float RX = ConsoleLayer.RX, PW = ConsoleLayer.PW;
            var ink = LabTheme.ConInk; var mut = LabTheme.ConMut;
            c.Plate(RX, 558f, PW, 190f, "サイトに入る番号");
            string code = App.PairCodeNow;
            if (code != null)
            {
                c.T(RX + 20f, 632f, LibraryProtocol.SpacedPair(code), 40f, LabTheme.ConCy, bold: true); // y は字の中心
                ConParasJa(RX + 20f, 664f, 414f, 742f, new[]
                {
                    ("ブラウザで " + App.PairAddress + " を開いて、この番号を入れてください", ink),
                    ($"{App.PairExpiresUtc.ToLocalTime():H:mm} まで使えます", mut),
                }, 16f);
                return;
            }
            ConParasJa(RX + 20f, 600f, 414f, 670f, new[]
            {
                (App.PairError != null ? "番号をもらえませんでした：" + App.PairError : "サイトに、発案者として入るための番号です", App.PairError != null ? LabTheme.ConRed : ink),
            }, 16f);
            c.Button(RX + 20f, 680f, 414f, 52f, App.PairBusy ? "番号をもらっています" : "サイトに入る番号を出す", App.RequestPairCode, ConKind.Normal, 18f, !App.PairBusy && App.ProxyOnline == true);
        }

        /// <summary>最初の指示の画面に出す採用の知らせ（今日の課題の板の代わりに、一度だけ）。</summary>
        bool ConAdoptionNotice()
        {
            if (App.AdoptionNotices.Count == 0) return false;
            var c = _con;
            const float LX = ConsoleLayer.LX, PW = ConsoleLayer.PW;
            var (pub, a) = App.AdoptionNotices[0];
            int more = App.AdoptionNotices.Count - 1;
            c.Plate(LX, 354f, PW, 394f, "採用されました");
            var who = string.IsNullOrWhiteSpace(a.AdopterAffiliation) ? $"開発者　{a.AdopterName}" : $"開発者　{a.AdopterAffiliation}の{a.AdopterName}";
            ConParasJa(48f, 404f, 414f, 686f, new[]
            {
                (pub.Name, LabTheme.ConCy),
                (who + (a.AdopterVerified ? "　所属は運営が確かめています" : ""), LabTheme.ConInk),
                ("理由：" + a.Reason, LabTheme.ConInk),
                (more > 0 ? $"ほかに {more} 件の採用があります" : null, LabTheme.ConInk),
                ("やりとりはサイトの「やりとり」で読めます", LabTheme.ConMut),
            }, 17f);
            c.Button(48f, 692f, 200f, 46f, "読んだ", App.DismissAdoptionNotices, ConKind.Normal, 18f);
            return true;
        }

        /// <summary>保存した発明の一覧の行に出す公開の状態（公開していなければ空）。</summary>
        string GalleryPublishState(string inventionId)
        {
            var m = App.MineFor(inventionId);
            return m != null ? "・" + m.StatusJa : "";
        }

        /// <summary>折り返す文を上から積む（語の切れ目だけで折り返す）。</summary>
        float ConParasJa(float x, float y, float w, float yMax, IEnumerable<(string text, Color col)> items, float size = 16f) =>
            ConParas(x, y, w, yMax, items.Select(p => (JaWrap.Wrap(p.text, w / size - 0.6f), p.col)), size);

        /// <summary>真ん中の試作品を、全体が見える向きで撮って JPEG にする（撮れなければ null）。</summary>
        byte[] CaptureProductJpg(InventionDna dna)
        {
            if (dna == null) return null;
            if (_product == null) _product = ProductPreview.Create(App.Assets);
            _product.Show(dna, -1);
            if (!_product.Shown) return null;
            // サイトの写真の枠と同じ地の色（#0e1519）で、画面用の 2 倍の大きさに撮る
            return _product.CaptureJpg(ProductPreview.Width * 2, ProductPreview.Height * 2, new Color32(0x0e, 0x15, 0x19, 0xff), LibraryProtocol.MaxJpegBytes);
        }
    }
}
