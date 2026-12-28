using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ImpossibleLab.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ImpossibleLab
{
    /// <summary>
    /// 開発用：縦切りの一連操作（指示→生成→承認→実験→改良→再実験→モード比較→保存→ギャラリー→再読込）を自動実行し、
    /// 各画面を撮影して計測値をログに出す。Editor の検証用（-ilabVerify）。実機のVR操作の代替ではない。
    /// </summary>
    public sealed class DemoAutopilot : MonoBehaviour
    {
        public static bool Finished;
        public static int ExitCode;
        public string OutputDir;
        /// <summary>見比べ用：このフォルダの AI の応答（*.json）を1件ずつ設計させ、製品の説明と試作品を撮るだけ（通しの検証はしない）。</summary>
        public string ShowcaseDir;
        LabApp _app;
        Camera _cam;
        RenderTexture _rt;
        readonly StringBuilder _log = new StringBuilder();
        int _shot;
        /// <summary>直前に撮った画面写真のファイル（見本の写真を切り出すため）。</summary>
        string _lastShot;
        string _rainRunningShot, _rainResultShot, _rainRealityShot;

        IEnumerator Start()
        {
            _app = FindFirstObjectByType<LabApp>();
            Directory.CreateDirectory(OutputDir);
            // 見本の書き出しは毎回作り直す（前の回の古いフォルダーが npm run samples に入らないように）
            string libOut = Path.Combine(OutputDir, "library");
            if (string.IsNullOrEmpty(ShowcaseDir) && Directory.Exists(libOut)) Directory.Delete(libOut, true);
            var go = new GameObject("CaptureCamera");
            _cam = go.AddComponent<Camera>();
            _cam.enabled = false; _cam.fieldOfView = 62f; _cam.nearClipPlane = 0.05f;
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.62f, 0.70f, 0.78f);
            _rt = new RenderTexture(1600, 900, 24);
            Time.timeScale = 3f;
            yield return null;
            yield return null;
            bool ok = true;
            IEnumerator run = string.IsNullOrEmpty(ShowcaseDir) ? Run() : Showcase(ShowcaseDir);
            if (string.IsNullOrEmpty(ShowcaseDir)) StartCoroutine(HumanWatch());
            while (true)
            {
                object cur;
                try { if (!run.MoveNext()) break; cur = run.Current; }
                catch (Exception e) { Log("EXCEPTION " + e); ok = false; break; }
                yield return cur;
            }
            WriteTextAudit();
            Log(ok ? "AUTOPILOT_OK" : "AUTOPILOT_FAILED");
            File.WriteAllText(Path.Combine(OutputDir, "verify_log.txt"), _log.ToString(), Encoding.UTF8);
            ExitCode = ok && !_failed ? 0 : 1;
            Finished = true;
        }

        bool _failed;
        /// <summary>発明ライブラリの PC の代わり：公開を受け取り、自分の公開に採用を1件付けて返す。</summary>
        sealed class FakeLibrary : ILibraryTransport
        {
            public string InventionId, Name, LastBody;
            public readonly string Id = "p-verify000001", AdoptionId = "a-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            public bool Withdrawn;
            public System.Threading.Tasks.Task<(long code, string body, string transportError)> SendAsync(string method, string path, string json, int timeoutSec)
            {
                (long, string, string) r;
                if (method == "POST" && path == "/library")
                {
                    LastBody = json;
                    r = (201, new JObject { ["status"] = "ok", ["id"] = Id, ["created"] = true }.ToString(Newtonsoft.Json.Formatting.None), null);
                }
                else if (method == "GET" && path == "/library/mine") r = (200, Mine(), null);
                else if (method == "POST" && path == $"/library/{Id}/withdraw") { Withdrawn = true; r = (200, new JObject { ["id"] = Id, ["withdrawn"] = true }.ToString(), null); }
                else if (method == "POST" && path == "/library/pair") r = (200, new JObject { ["code"] = "042917", ["expiresAt"] = DateTime.UtcNow.AddMinutes(10).ToString("o") }.ToString(), null);
                else r = (404, new JObject { ["status"] = "error", ["message"] = "not found" }.ToString(), null);
                return System.Threading.Tasks.Task.FromResult(r);
            }

            string Mine()
            {
                if (LastBody == null) return new JObject { ["items"] = new JArray() }.ToString();
                var adopter = new JObject { ["id"] = "u-verify", ["name"] = "高瀬 真央", ["affiliation"] = "北辰工科大学 人間支援ロボティクス研究室", ["field"] = "", ["intro"] = "", ["verified"] = true };
                var adoption = new JObject
                {
                    ["id"] = AdoptionId, ["at"] = "2026-11-26T01:00:00Z", ["reason"] = "体に付ける支援機器の研究で、頭の動きに合わせて追従する制御の題材に使いたい。",
                    ["adopter"] = adopter, ["threadId"] = "t-verify", ["messageCount"] = 0, ["lastFrom"] = null,
                };
                var item = new JObject
                {
                    ["id"] = Id, ["inventionId"] = InventionId, ["revision"] = 3, ["name"] = Name, ["status"] = Withdrawn ? "withdrawn" : "adopted",
                    ["withdrawnBy"] = Withdrawn ? "creator" : null, ["wants"] = new JObject { ["vr"] = 2, ["site"] = 5 }, ["tried"] = 4, ["considering"] = 1,
                    ["adoptions"] = new JArray(adoption),
                };
                return new JObject { ["items"] = new JArray(item) }.ToString(Newtonsoft.Json.Formatting.None);
            }
        }

        /// <summary>保存の画面から公開：確認（表示名）→ 同意 → 送信 → 公開の状態 → 公開をやめる確認。</summary>
        IEnumerator PublishFlow(FakeLibrary library)
        {
            _app.SetLibraryTransportForVerify(library);
            _app.VerifyHoldsPc = true;
            _app.ProxyOnline = true;
            _app.Notify();
            yield return null;
            Check(_app.PublishProblemNow == null, "publish: allowed after an experiment");
            yield return Shot("S06_library_face", facePanel: "MainConsole");
            _app.StartPublish();
            yield return null;
            Check(_app.Publish == PublishStep.Confirm, "publish: confirm step");
            _app.SetPublishAnonymous(false);
            _app.SetPublishName("");
            _app.PublishToConsent();
            Check(_app.Publish == PublishStep.Confirm, "publish: a display name is needed when not anonymous");
            _app.SetPublishName("あおい");
            _app.Notify();
            yield return null;
            yield return Shot("S06_publish_confirm_face", facePanel: "MainConsole");
            _app.PublishToConsent();
            yield return null;
            Check(_app.Publish == PublishStep.Consent, "publish: consent step");
            _app.SetPublishTerms(PublishTerms.Royalty);
            _app.Notify();
            yield return null;
            Check(_app.PublishTermsChoice == PublishTerms.Royalty, "publish: the creator picks what they want when it becomes a product");
            yield return Shot("S06_publish_consent_face", facePanel: "MainConsole");
            _app.AgreeAndPublish();
            float t0 = Time.realtimeSinceStartup;
            while ((_app.Publish != PublishStep.None || _app.MineFor(library.InventionId) == null) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            Check(library.LastBody != null && _app.PublishError == null, "publish: sent " + _app.PublishError);
            if (library.LastBody != null)
            {
                var body = JObject.Parse(library.LastBody);
                var pub = body["publication"];
                Check((int)pub["format"] == 1 && (string)pub["creator"]["displayName"] == "あおい" && !(bool)pub["creator"]["anonymous"] && (bool)pub["consent"]["agreed"],
                    "publish: publication carries the display name and the consent");
                Check((string)pub["creator"]["terms"] == "royalty", "publish: publication carries the creator's wish for a product");
                var problems = PublicationCheck.Problems((JObject)pub["invention"]);
                Check(problems.Count == 0, "publish: no contradictions in the publication " + string.Join(" / ", problems));
                var parts = (JArray)pub["invention"]["parts"];
                double partsKg = parts.Sum(p => (double)p["massKg"]);
                Check(Math.Abs(partsKg - (double)pub["invention"]["developer"]["totalMassKg"]) < 0.01 && ((JArray)pub["invention"]["developer"]["spec"]).Count >= 3,
                    $"publish: the parts list adds up to the total mass ({partsKg:0.00} kg) and the spec summary is filled");
                var glb = Convert.FromBase64String((string)body["glbBase64"]);
                Check(GlbWriter.Inspect(glb, out var gErr) != null && gErr == null && glb.Length <= ProductExport.CompactTargetBytes, $"publish: model {glb.Length / 1024} KB {gErr}");
                var images = (JArray)body["images"];
                byte[] jpg = images.Count == 1 ? Convert.FromBase64String((string)images[0]["jpgBase64"]) : null;
                Check(jpg != null && jpg.Length > 2000 && jpg[0] == 0xff && jpg[1] == 0xd8 && jpg.Length <= LibraryProtocol.MaxJpegBytes, $"publish: one product photo {(jpg?.Length ?? 0) / 1024} KB");
                if (jpg != null)
                {
                    var photo = new Texture2D(2, 2);
                    bool ok = photo.LoadImage(jpg);
                    Check(ok && photo.width == ProductPreview.Width * 2 && photo.height == ProductPreview.Height * 2 && !ProductPreview.Blank(photo),
                        $"publish: the product photo is {photo.width}x{photo.height} and not one flat color");
                    Destroy(photo);
                }
                // PC 側の形で確かめるために残す（proxy の tools/check-publish.ts）
                Directory.CreateDirectory(Path.Combine(OutputDir, "library"));
                File.WriteAllText(Path.Combine(OutputDir, "library-publish-body.json"), library.LastBody);
                if (jpg != null) File.WriteAllBytes(Path.Combine(OutputDir, "library-publish-photo.jpg"), jpg);
            }
            Check(_app.Library.Published.TryGetValue(library.InventionId, out var pid) && pid == library.Id, "publish: the device remembers the publication id");
            var mine = _app.MineFor(library.InventionId);
            Check(mine != null && mine.StatusJa == "採用" && mine.Adoptions.Count == 1, "publish: status read back from the PC");
            yield return Shot("S06_published_face", facePanel: "MainConsole");
            // サイトに入る番号：PC にもらって保存の画面に出す
            _app.RequestPairCode();
            t0 = Time.realtimeSinceStartup;
            while (_app.PairCodeNow == null && _app.PairError == null && Time.realtimeSinceStartup - t0 < 5f) yield return null;
            Check(_app.PairCodeNow == "042917", "pair: the save screen shows the code for the site " + _app.PairError);
            yield return Shot("S06_pair_face", facePanel: "MainConsole");
            _app.AskWithdraw();
            yield return null;
            Check(_app.Publish == PublishStep.ConfirmWithdraw, "publish: withdraw asks first");
            yield return Shot("S06_withdraw_confirm_face", facePanel: "MainConsole");
            _app.CancelPublish();
            yield return null;
            Check(_app.Publish == PublishStep.None && !library.Withdrawn, "publish: withdraw can be cancelled");
        }

        /// <summary>
        /// 名前を変える（D-97）：保存の画面から編集に戻って変える。版は上がらず、前の版にも同じ名前が入り、保存するまで残らない。
        /// 公開中のページは、公開を更新するまで前の名前のまま（保存の画面に出す）。最後に元の名前に戻す（あとの確認は元の名前で進む）。
        /// </summary>
        /// <summary>今出ているボタンのうち、この文字のもの：押せるなら true、押せなければ false、無ければ null。</summary>
        static bool? ButtonOn(string label)
        {
            var b = FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
                .FirstOrDefault(x => x.gameObject.activeInHierarchy && x.GetComponentInChildren<TMPro.TMP_Text>()?.text == label);
            return b == null ? (bool?)null : b.interactable;
        }

        /// <summary>今出ている文に、これがあるか（折り返しの改行と空白は除いて比べる。折り返すと、行の終わりの空白が消えるため）。</summary>
        static bool HasText(string text) => FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)
            .Any(t => t.gameObject.activeInHierarchy && NoSpace(t.text) == NoSpace(text));

        static string NoSpace(string s) => (s ?? "").Replace("\n", "").Replace(" ", "");

        /// <summary>
        /// 削除とごみ箱（2026-12-14、SERVICE_READINESS 131）：公開中の発明は「公開をやめて削除」になり、PC とつながっていないと押せない。
        /// 削除すると公開をやめてからごみ箱へ移り、ごみ箱から戻すと改良の履歴と実験の記録も戻る。公開していない発明は、ごみ箱に移すとだけ書く。
        /// </summary>
        /// <summary>
        /// 版の一覧（SERVICE_READINESS 137）：開く・比べる・比べる相手を変える・選んだ版に戻す。
        /// 戻したあとは「元に戻す」で前の状態にし、このあとの確認（保存した版と改良の記録）を変えない。
        /// </summary>
        IEnumerator VersionsFlow()
        {
            var inv = _app.Current;
            int cur = inv.Current.Revision, hist = inv.History.Count, notes = inv.RevisionNotes.Count, exps = inv.Experiments.Count;
            int prev = inv.History[inv.History.Count - 1].Revision, first = inv.History[0].Revision;
            var firstDna = inv.History[0];
            yield return null;
            Check(ButtonOn("版の一覧") == true && ButtonOn("元に戻す") == true, "versions: the edit screen has an enabled version list button beside undo");
            _app.OpenVersions();
            yield return null; yield return null;
            Check(_app.VersionsOpen && _app.VersionBase == cur && _app.VersionPick == prev, "versions: opens comparing the current version with the one before");
            var lines = VersionCompare.Changes(inv.Current, inv.History[inv.History.Count - 1]);
            Check(HasText($"比べる相手 Rev.{cur} → 選んだ版 Rev.{prev}") && lines.Count > 0 && HasText(lines[0].Label) && HasText($"{lines[0].Before} → {lines[0].After}"),
                $"versions: the differences from Rev.{cur} to Rev.{prev} are listed ({lines.Count})");
            var texts = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
            Check(texts.Count(t => t == "最初の設計") >= 1 && texts.Count(t => t.StartsWith("見本の改良案")) >= hist,
                "versions: each row says how the version was made");
            Check(ButtonOn("この版に戻す") == true && ButtonOn("比べる相手にする") == true && ButtonOn("編集に戻る") == true, "versions: restore, compare-with and back are enabled");
            yield return Shot("S03_versions_face", facePanel: "MainConsole");

            // 今の版を選ぶと戻せない。選んだ版を比べる相手にすると、同じ版どうしになる
            _app.PickVersion(cur);
            yield return null;
            Check(ButtonOn("この版に戻す") == false, "versions: the current version cannot be restored");
            _app.PickVersion(first);
            _app.UseVersionAsBase();
            yield return null;
            Check(_app.VersionBase == first && ButtonOn("比べる相手にする") == false && HasText("比べる相手と同じ版です"),
                "versions: the picked version becomes the one to compare with");
            _app.PickVersion(cur);
            yield return null;
            Check(HasText($"比べる相手 Rev.{first} → 選んだ版 Rev.{cur}"), "versions: then another pick is compared with it");
            yield return Shot("S03_versions_base_face", facePanel: "MainConsole");

            // Rev.1 に戻す：新しい版として足し、後の版と実験の記録は残す
            _app.PickVersion(first);
            yield return null;
            _app.RestoreVersion(first);
            yield return null; yield return null;
            int now = inv.Current.Revision;
            var lineage = VersionCompare.Lineage(inv).Select(d => d.Revision).ToList();
            Check(!_app.VersionsOpen && _app.Sm.State == LabState.Editing && now > cur && inv.History.Count == hist + 1 && inv.Experiments.Count == exps
                && VersionCompare.SameDesign(inv.Current, firstDna) && lineage.Contains(prev) && lineage.Contains(cur),
                $"versions: restoring Rev.{first} adds Rev.{now} and keeps the later versions ({string.Join(",", lineage)})");
            Check(_app.Toast != null && _app.Toast.Contains($"Rev.{now} を作りました") && HasText($"Rev.{now}") && inv.NoteFor(now)?.Summary == $"Rev.{first} の中身に戻した",
                "versions: the restore is announced and recorded");
            yield return Shot("S03_versions_restored_face", facePanel: "MainConsole");
            _app.Undo();
            yield return null;
            Check(inv.Current.Revision == cur && inv.History.Count == hist && inv.RevisionNotes.Count == notes, "versions: undo after restoring goes back");
        }

        IEnumerator TrashFlow(FakeLibrary library, string id)
        {
            var before = _app.Repo.Load(id, out _);
            int exps = before?.Experiments.Count ?? -1, hist = before?.History.Count ?? -1;
            _app.OpenGallery();
            yield return WaitState(LabState.Gallery);
            _app.AskDelete(id);
            yield return null; yield return null;
            Check(_app.PublicationToWithdraw(id, out bool unsure) == library.Id && !unsure && ButtonOn("公開をやめて削除") == true && HasText("公開中です。公開もやめます"),
                "trash: deleting a published invention withdraws it first");
            // 自分の公開をまだ読めていないときは、端末の記録から「公開したことがある」と出す
            _app.ForgetMineForVerify();
            yield return null; yield return null;
            Check(_app.PublicationToWithdraw(id, out unsure) == library.Id && unsure && HasText("公開中なら、公開もやめます"),
                "trash: before the publications are read, the device record still asks to withdraw");
            _app.RefreshMine();
            yield return null; yield return null;
            // PC とつながっていないときは押せず、押しても削除しない
            _app.ProxyOnline = false;
            _app.Notify();
            yield return null; yield return null;
            Check(ButtonOn("公開をやめて削除") == false && HasText("公開中です。PC とつながると削除できます"), "trash: without the PC, a published invention cannot be deleted");
            yield return Shot("S06_delete_offline_face", facePanel: "MainConsole");
            _app.ConfirmDelete();
            yield return null;
            Check(_app.Repo.Exists(id) && !library.Withdrawn, "trash: nothing deleted or withdrawn without the PC");
            _app.ProxyOnline = true;
            _app.Notify();
            yield return null;
            _app.ConfirmDelete();
            yield return null; yield return null;
            Check(library.Withdrawn && !_app.Repo.Exists(id) && _app.Repo.InTrash(id) && _app.MineFor(id) == null && _app.PendingDeleteId == null && (_app.Toast?.Contains("公開をやめて、ごみ箱に移しました") ?? false),
                "trash: withdrawn, then moved to the trash");
            _app.OpenTrash();
            yield return null; yield return null;
            var entry = _app.TrashEntries.FirstOrDefault(e => e.Id == id);
            Check(_app.GalleryTrash && entry != null && entry.DaysLeft(DateTime.UtcNow) == InventionRepository.TrashDays && HasText("ごみ箱の発明") && ButtonOn("戻す") == true,
                "trash: the trash lists it with 30 days left");
            yield return Shot("S06_trash_face", facePanel: "MainConsole");
            _app.RestoreFromTrash(id);
            yield return null; yield return null;
            var back = _app.Repo.Load(id, out var err);
            Check(back != null && back.Experiments.Count == exps && back.History.Count == hist && !_app.TrashEntries.Any(e => e.Id == id) && _app.GalleryEntries.Any(e => e.Id == id),
                $"trash: restored with its {hist} older versions and {exps} experiments " + err);
            _app.CloseTrash();
            yield return null; yield return null;
            // 公開をやめた発明は、ごみ箱に移すとだけ書く
            _app.AskDelete(id);
            yield return null; yield return null;
            Check(!_app.GalleryTrash && ButtonOn("削除する") == true && HasText($"{InventionRepository.TrashDays} 日のうちは戻せます"), "trash: an unpublished invention just goes to the trash");
            yield return Shot("S06_delete_plain_face", facePanel: "MainConsole");
            _app.CancelDelete();
            _app.CloseGallery();
            yield return null;
        }

        IEnumerator RenameFlow()
        {
            var inv = _app.Current;
            string oldName = inv.Current.Name; int rev = inv.Current.Revision, hist = inv.History.Count;
            _app.ContinueEditing();
            yield return WaitState(LabState.Editing);
            Check(_app.CanRename && FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text == "名前を変える"),
                "rename: the edit screen offers renaming");
            _app.OpenRename();
            yield return null; yield return null;
            Check(_app.RenameOpen && FindObjectsByType<TMPro.TMP_InputField>(FindObjectsSortMode.None).Any(f => f.gameObject.activeInHierarchy && f.text == oldName),
                "rename: the input opens with the current name");
            _app.SetRenameDraft("　 ");
            _app.ApplyRename();
            yield return null;
            Check(_app.RenameOpen && _app.RenameWarning == "名前を入れてください" && inv.Current.Name == oldName, "rename: a blank name is refused");
            _app.SetRenameDraft(new string('長', LabCatalog.MaxNameLength + 1));
            _app.ApplyRename();
            yield return null;
            Check(_app.RenameOpen && _app.RenameWarning != null && _app.RenameWarning.Contains($"{LabCatalog.MaxNameLength} 字まで") && inv.Current.Name == oldName,
                "rename: a name over the limit is refused: " + _app.RenameWarning);
            yield return null; yield return null;
            Check(FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text == _app.RenameWarning && t.overflowMode == TMPro.TextOverflowModes.Overflow),
                "rename: the warning is shown in full");
            yield return Shot("S03_rename_warning_face", facePanel: "MainConsole");
            _app.SetRenameDraft("頭の上の<雨よけ>");
            yield return null; yield return null;
            yield return Shot("S03_rename_face", facePanel: "MainConsole");
            _app.ApplyRename();
            yield return null; yield return null;
            const string want = "頭の上の＜雨よけ＞";
            Check(!_app.RenameOpen && inv.Current.Name == want && inv.Current.Revision == rev && inv.History.Count == hist && hist > 0 && inv.History.All(h => h.Name == want) && _app.HasUnsavedChanges,
                $"rename: renamed without a new revision (Rev.{inv.Current.Revision}), the {hist} older versions too, not saved yet");
            Check(FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text == want), "rename: the header shows the new name");
            _app.Save();
            yield return WaitState(LabState.Saved);
            var saved = _app.Repo.Load(inv.Current.Id, out var rerr);
            Check(saved != null && saved.Current.Name == want && saved.Current.Revision == rev && saved.History.All(h => h.Name == want) && saved.Experiments.Count == inv.Experiments.Count,
                "rename: saved and read back with the experiments kept " + rerr);
            yield return null;
            Check(FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text.Contains("前の名前のまま")),
                "rename: the save screen says the published page keeps the old name until it is updated");
            yield return Shot("S06_renamed_face", facePanel: "MainConsole");
            // 元の名前に戻す
            _app.ContinueEditing();
            yield return WaitState(LabState.Editing);
            _app.OpenRename();
            _app.SetRenameDraft(oldName);
            _app.ApplyRename();
            _app.Save();
            yield return WaitState(LabState.Saved);
            yield return null;
            Check(inv.Current.Name == oldName && !FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text.Contains("前の名前のまま")),
                "rename: back to the published name, the note goes away");
        }

        /// <summary>今の画面に出ているか、頁に分けた文の別の頁にある（◀ ▶ で見られる）か。</summary>
        bool ShownOrPaged(string needle)
        {
            if (FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text.Contains(needle))) return true;
            var con = FindFirstObjectByType<LabUI>()?.ConsoleForVerify;
            return con != null && con.Paged.Any(p => p.Contains(needle));
        }

        void Check(bool cond, string what) { Log((cond ? "PASS " : "FAIL ") + what); if (!cond) _failed = true; }
        void Log(string s) { _log.AppendLine(s); Debug.Log("[ILAB_VERIFY] " + s); }

        IEnumerator WaitState(LabState s, float timeout = 30f)
        {
            float t = 0;
            while (_app.Sm.State != s && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            Check(_app.Sm.State == s, "state reached " + s + " (now " + _app.Sm.State + ")");
            yield return null; yield return null;
            // 実験場との行き来（暗転）の途中は操作を受け付けないので、終わるまで待つ（画面の作り直しが速いと、2フレームでは暗転が終わらない）
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator Shot(string name, bool rainLab = false, bool overview = false, string facePanel = null, bool device = false, string devicePart = null, Vector3? eyeAt = null, Vector3? lookAt = null, bool productView = false, bool hidePanel = false, bool showPanel = false)
        {
            yield return null; // batchmode では WaitForEndOfFrame が呼ばれないため
            Vector3 basePos = rainLab ? _app.RainLab.transform.position : Vector3.zero;
            var panel = facePanel != null ? _app.ConsoleRoot.Find(facePanel) : null;
            bool hideConsole = false;
            Transform hiddenFrame = null;
            if (hidePanel)
            {
                // サイトに載せる実験の写真：パネルは右前にあって写り込むので隠す
                hideConsole = _app.ConsoleRoot.gameObject.activeSelf;
                _app.ConsoleRoot.gameObject.SetActive(false);
            }
            if (eyeAt.HasValue && lookAt.HasValue)
            {
                // 研究室の決まった場所を撮る（小物の見た目の確認用）。パネルは隠す
                _cam.transform.SetPositionAndRotation(eyeAt.Value, Quaternion.LookRotation(lookAt.Value - eyeAt.Value));
                if (!showPanel)
                {
                    hideConsole = _app.ConsoleRoot.gameObject.activeSelf;
                    _app.ConsoleRoot.gameObject.SetActive(false);
                }
            }
            else if (device && _app.View != null)
            {
                // 試作品に寄って撮る（部品の見た目の確認用）。パネルが手前に来るので一時的に隠す
                // devicePart を指定すると、その部品のまわりに寄る（下から見上げる）
                Transform focus = _app.View.transform;
                if (devicePart != null && _app.View.Parts.TryGetValue(devicePart, out var pt)) focus = pt;
                var rs = focus.GetComponentsInChildren<Renderer>();
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds(focus.position, Vector3.one * 0.3f);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                // 前（+Z）から、少し下から見上げる（参考：描き直した画像の角度）
                float d = Mathf.Max(0.35f, b.extents.magnitude * (devicePart != null ? 3.2f : productView ? 2.6f : 1.15f));
                var dir = (devicePart != null ? new Vector3(0.6f, -0.35f, 1f) : productView ? new Vector3(0.7f, 0.55f, 1f) : new Vector3(0.35f, -0.1f, 1f)).normalized;
                // productView：製品の写真のように斜め上の前から全体を撮る（上面の細部・塗り分けの確認用）
                _cam.transform.SetPositionAndRotation(b.center + dir * d, Quaternion.LookRotation(-dir));
                hideConsole = _app.ConsoleRoot.gameObject.activeSelf;
                _app.ConsoleRoot.gameObject.SetActive(false);
                // 選択中の部品の枠は見た目の確認では隠す
                hiddenFrame = _app.View.transform.Find("PartHighlight");
                if (hiddenFrame != null) hiddenFrame.gameObject.SetActive(false);
            }
            else if (panel != null)
            {
                // 側面のパネルを正面から撮る（文字の読みやすさの確認用）
                // メインのコンソールは画面いっぱいに撮る（設計図 1600×900 と見比べるため）
                float dist = facePanel == "MainConsole" ? 0.78f : 1.15f;
                _cam.transform.SetPositionAndRotation(panel.position - panel.forward * dist, Quaternion.LookRotation(panel.forward, panel.up));
            }
            else if (overview) _cam.transform.SetPositionAndRotation(new Vector3(5.5f, 3.4f, -6.8f), Quaternion.LookRotation(new Vector3(0, 1.2f, 0) - new Vector3(5.5f, 3.4f, -6.8f)));
            else
            {
                var eye = basePos + new Vector3(0, 1.6f, rainLab ? -4.5f : -3.3f);
                var look = basePos + new Vector3(0, rainLab ? 1.05f : 1.0f, rainLab ? -1.6f : -0.9f);
                _cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye));
            }
            // 計器の輪の中の試作品は 2 フレームに 1 回描くので、撮る前に今の状態で描かせる
            var preview = FindFirstObjectByType<ProductPreview>();
            if (preview != null) preview.RenderNow();
            _cam.targetTexture = _rt;
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            _cam.targetTexture = null;
            string file = Path.Combine(OutputDir, $"{++_shot:00}_{name}.png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
            _lastShot = file;
            Log("SHOT " + file);
            if (hiddenFrame != null) hiddenFrame.gameObject.SetActive(true);
            if (hideConsole) { _app.ConsoleRoot.gameObject.SetActive(true); yield break; }
            if (!overview) { CheckFits(name); CheckTexts(name); }
        }

        /// <summary>メイン・左右パネルの全要素（文字の実際の描画範囲を含む）がパネルの枠内に収まっているかを確かめる。</summary>
        void CheckFits(string screen, Canvas only = null)
        {
            Canvas.ForceUpdateCanvases();
            var bad = new System.Collections.Generic.List<string>();
            var corners = new Vector3[4];
            foreach (var canvas in only != null ? new[] { only } : _app.ConsoleRoot.GetComponentsInChildren<Canvas>(false))
            {
                if (!canvas.isRootCanvas || canvas.GetComponentInChildren<UnityEngine.UI.Graphic>() == null) continue;
                var root = (RectTransform)canvas.transform;
                Rect r = root.rect;
                foreach (var g in canvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
                {
                    if (!g.enabled || g.GetComponentInParent<UnityEngine.UI.RectMask2D>() != null) continue; // 入力欄の中身はマスクで切り取られる
                    Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                    if (g is TMPro.TMP_Text t)
                    {
                        if (string.IsNullOrWhiteSpace(t.text)) continue;
                        t.ForceMeshUpdate();
                        var b = t.textBounds;
                        if (b.size.x <= 0.01f || b.size.y <= 0.01f) continue;
                        corners[0] = t.transform.TransformPoint(b.min); corners[1] = t.transform.TransformPoint(b.max);
                        for (int i = 0; i < 2; i++) { Vector2 p = root.InverseTransformPoint(corners[i]); min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                    }
                    else
                    {
                        g.rectTransform.GetWorldCorners(corners);
                        foreach (var c in corners) { Vector2 p = root.InverseTransformPoint(c); min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                    }
                    const float tol = 2f;
                    if (min.x < r.xMin - tol || min.y < r.yMin - tol || max.x > r.xMax + tol || max.y > r.yMax + tol)
                        bad.Add($"{canvas.name}/{g.transform.parent?.name}/{g.name}");
                }
            }
            Check(bad.Count == 0, $"{screen}: all UI inside panels" + (bad.Count > 0 ? $" ({bad.Count} outside: {string.Join(", ", bad.GetRange(0, Mathf.Min(6, bad.Count)))})" : ""));
        }

        // ---- 文字の切れと重なり（2026-12-19）----
        // 撮るたびに、メインのコンソールの文字を全部調べる：
        //   …で切れた文字（TMP の省略）・字数で切った文字（ConsoleLayer.Fit）・ほかの文字との重なり・ボタンからのはみ出し・板からのはみ出し。
        // 見つけたものは画面ごとに FAIL にし、終わりに text_audit.tsv（種類・表示・元の文・画面）へまとめる。
        sealed class TextIssue { public string Kind, Shown, Full; public readonly System.Collections.Generic.List<string> Screens = new System.Collections.Generic.List<string>(); }
        readonly System.Collections.Generic.Dictionary<string, TextIssue> _textIssues = new System.Collections.Generic.Dictionary<string, TextIssue>();

        void CheckTexts(string screen)
        {
            var ui = FindFirstObjectByType<LabUI>();
            var con = ui != null ? ui.ConsoleForVerify : null;
            if (con == null || !con.Root.gameObject.activeInHierarchy) return;
            Canvas.ForceUpdateCanvases();
            var root = con.Root;
            Rect rr = root.rect;
            Vector2 ToCon(Vector3 world)
            {
                Vector2 p = root.InverseTransformPoint(world);
                return new Vector2((p.x - rr.xMin) / rr.width * ConsoleLayer.W, (rr.yMax - p.y) / rr.height * ConsoleLayer.H);
            }
            Rect Box(Vector3 a, Vector3 b)
            {
                Vector2 p = ToCon(a), q = ToCon(b);
                return Rect.MinMaxRect(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y), Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y));
            }
            var corners = new Vector3[4];
            var found = new System.Collections.Generic.List<string>();
            void Add(string kind, string shown, string full)
            {
                string key = kind + "\t" + shown;
                if (!_textIssues.TryGetValue(key, out var it)) _textIssues[key] = it = new TextIssue { Kind = kind, Shown = shown, Full = full };
                if (!it.Screens.Contains(screen)) it.Screens.Add(screen);
                found.Add($"{kind}「{Flat(shown)}」");
            }
            var items = new System.Collections.Generic.List<(TMPro.TMP_Text t, Rect b)>();
            foreach (var t in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
            {
                if (!t.enabled || string.IsNullOrWhiteSpace(t.text) || t.GetComponentInParent<UnityEngine.UI.RectMask2D>() != null) continue; // 入力欄の中身は送れるので除く
                t.ForceMeshUpdate();
                // 字の形の外側（行の高さではなく、見えている字の上端と下端）で囲む。textBounds は行の高さで数えるため、
                // Noto Sans JP の大きな数字では、上下の文字と離れていても重なって見えてしまう
                var tinfo = t.textInfo;
                Vector3 lo = new Vector3(float.MaxValue, float.MaxValue), hi = new Vector3(float.MinValue, float.MinValue);
                for (int i = 0; i < tinfo.characterCount; i++)
                {
                    var ch = tinfo.characterInfo[i];
                    if (!ch.isVisible) continue;
                    // 四隅には SDF の余白（atlasPadding）が足されているので、その分を内側へ戻す
                    var fa = ch.fontAsset != null ? ch.fontAsset : t.font;
                    float pad = fa != null && fa.faceInfo.pointSize > 0 ? fa.atlasPadding * ch.pointSize / fa.faceInfo.pointSize : 0f;
                    var a0 = Vector3.Min(ch.bottomLeft, ch.topRight) + new Vector3(pad, pad); var a1 = Vector3.Max(ch.bottomLeft, ch.topRight) - new Vector3(pad, pad);
                    lo = Vector3.Min(lo, a0); hi = Vector3.Max(hi, a1);
                }
                if (lo.x > hi.x || hi.x - lo.x <= 0.01f || hi.y - lo.y <= 0.01f) continue;
                var b = Box(t.transform.TransformPoint(lo), t.transform.TransformPoint(hi));
                items.Add((t, b));
                // …で切れた（TMP の省略）
                if ((t.overflowMode == TMPro.TextOverflowModes.Ellipsis || t.overflowMode == TMPro.TextOverflowModes.Truncate) && t.isTextTruncated)
                {
                    var sb = new StringBuilder();
                    var ti = t.textInfo;
                    for (int i = 0; i < ti.characterCount; i++) sb.Append(ti.characterInfo[i].character);
                    Add("…で切れた", sb.ToString(), t.text);
                }
                // 字数で切った（ConsoleLayer.Fit）
                if (t.text.IndexOf('…') >= 0)
                    foreach (var kv in ConsoleLayer.FitCuts)
                        if (kv.Key.Length >= 2 && t.text.Contains(kv.Key)) { Add("字数で切った", t.text, t.text.Replace(kv.Key, kv.Value)); break; }
                // ボタンからのはみ出し
                var btn = t.transform.parent != null ? t.transform.parent.GetComponent<UnityEngine.UI.Button>() : null;
                if (btn != null)
                {
                    ((RectTransform)btn.transform).GetWorldCorners(corners);
                    var br = Box(corners[0], corners[2]);
                    if (b.xMin < br.xMin - 1f || b.xMax > br.xMax + 1f || b.yMin < br.yMin - 1f || b.yMax > br.yMax + 1f) Add("ボタンからはみ出し", t.text, null);
                    continue;
                }
                // 板からのはみ出し：文字の置き場所（枠の基準点）が入っているいちばん小さい板の中に収まるか
                Vector2 at = ToCon(t.rectTransform.position);
                Rect? plate = null;
                foreach (var pr in con.Plates)
                    if (pr.Contains(at) && (plate == null || pr.width * pr.height < plate.Value.width * plate.Value.height)) plate = pr;
                if (plate.HasValue)
                {
                    var pr = plate.Value;
                    if (b.xMin < pr.xMin - 2f || b.xMax > pr.xMax + 2f || b.yMin < pr.yMin - 2f || b.yMax > pr.yMax + 2f) Add("板からはみ出し", t.text, null);
                }
            }
            // 場所が足りずに出さなかった文と、「ほか N 件」のようにまとめて隠した行
            foreach (var h in con.Hidden) Add("入らず出していない", h, null);
            // 切らない部品が、決めた行数に入らず行を増やした（配置で直すべき所）
            foreach (var h in con.Overfull) Add("行数を超えた", h, null);
            foreach (var (t, _) in items)
                if (HiddenRows.IsMatch(t.text)) Add("まとめて隠した", t.text, null);
            // ほかの文字との重なり（縦横とも 3 px より深く重なるもの）
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                {
                    var a = items[i].b; var c = items[j].b;
                    float w = Mathf.Min(a.xMax, c.xMax) - Mathf.Max(a.xMin, c.xMin), h = Mathf.Min(a.yMax, c.yMax) - Mathf.Max(a.yMin, c.yMin);
                    if (w > 3f && h > 3f) Add("文字の重なり", items[i].t.text + " ／ " + items[j].t.text, null);
                }
            Check(found.Count == 0, $"{screen}: no cut or overflowing text" + (found.Count > 0 ? $" ({found.Count}: {string.Join(", ", found.GetRange(0, Mathf.Min(4, found.Count)))})" : ""));
        }

        static readonly System.Text.RegularExpressions.Regex HiddenRows = new System.Text.RegularExpressions.Regex(@"ほか \d+ (件|点|個)|前に届いた \d+ 点");

        static string Flat(string s) => (s ?? "").Replace("\n", "⏎").Replace("\t", " ");

        void WriteTextAudit()
        {
            if (string.IsNullOrEmpty(OutputDir)) return;
            var sb = new StringBuilder("種類\t表示\t元の文\t画面\n");
            foreach (var it in _textIssues.Values.OrderBy(x => x.Kind).ThenBy(x => x.Screens[0]))
                sb.Append(it.Kind).Append('\t').Append(Flat(it.Shown)).Append('\t').Append(Flat(it.Full ?? "")).Append('\t').Append(string.Join(" ", it.Screens)).Append('\n');
            File.WriteAllText(Path.Combine(OutputDir, "text_audit.tsv"), sb.ToString(), Encoding.UTF8);
            Log($"TEXT_AUDIT {_textIssues.Count} kinds");
        }

        /// <summary>名前の上限（40 字）いっぱいの発明の名前。語の切れ目で折り返せるかも見るため、ふつうの言葉でつなぐ。</summary>
        const string LongName = "両手がふさがっていても頭の上に浮かんで歩く人について行く全自動追従型の雨よけ装置";

        /// <summary>
        /// いちばん長い文字で画面を回る（2026-12-19）：発明の名前を上限の 40 字にして、編集・製品の説明・版の一覧・離れる確認・保存・公開の確認・保存した発明・削除の確認を撮る。
        /// 撮るたびに CheckTexts が切れと重なりを数える。最後に元の名前に戻して保存する。
        /// </summary>
        IEnumerator LongTextFlow()
        {
            var inv = _app.Current;
            string oldName = inv.Current.Name, id = inv.Current.Id;
            var ui = FindFirstObjectByType<LabUI>();
            Check(LongName.Length == LabCatalog.MaxNameLength, $"long text: the long name has {LongName.Length} characters");
            _app.ContinueEditing();
            yield return WaitState(LabState.Editing);
            _app.OpenRename();
            _app.SetRenameDraft(LongName);
            _app.ApplyRename();
            yield return null; yield return null;
            Check(inv.Current.Name == LongName, "long text: renamed to the longest name");
            yield return Shot("L_edit_face", facePanel: "MainConsole");
            ui.OpenExplain();
            yield return null; yield return null;
            yield return Shot("L_explain_face", facePanel: "MainConsole");
            ui.ShowExplain(false);
            yield return null;
            _app.OpenVersions();
            yield return null; yield return null;
            yield return Shot("L_versions_face", facePanel: "MainConsole");
            _app.CloseVersions();
            yield return null;
            // 保存していない名前のまま新しい発明へ進もうとすると、離れる確認が出る
            if (_app.HasUnsavedChanges) _app.NewInvention();
            yield return null; yield return null;
            if (_app.LeavePrompt != null)
            {
                yield return Shot("L_leave_confirm_face", facePanel: "MainConsole");
                _app.LeaveCancel();
                yield return null;
            }
            else Log("long text: no leave prompt");
            _app.Save();
            yield return WaitState(LabState.Saved);
            yield return Shot("L_saved_face", facePanel: "MainConsole");
            _app.StartPublish();
            yield return null; yield return null;
            if (_app.Publish == PublishStep.Confirm) yield return Shot("L_publish_confirm_face", facePanel: "MainConsole");
            else Log("long text: publish confirm not shown " + _app.Publish);
            _app.CancelPublish();
            yield return null;
            _app.OpenGallery();
            yield return WaitState(LabState.Gallery);
            yield return Shot("L_gallery_face", facePanel: "MainConsole");
            _app.AskDelete(id);
            yield return null; yield return null;
            yield return Shot("L_delete_confirm_face", facePanel: "MainConsole");
            _app.CancelDelete();
            _app.CloseGallery();
            yield return WaitState(LabState.Editing);
            // 元の名前に戻す
            _app.OpenRename();
            _app.SetRenameDraft(oldName);
            _app.ApplyRename();
            _app.Save();
            yield return WaitState(LabState.Saved);
            Check(inv.Current.Name == oldName, "long text: the name is back");
        }

        // ---- 実験に出る人の動きを、実験ごとに撮る（2026-12-02）：スイッチを押す瞬間と、実験の 15%・50%・85% ----
        // Logs/verify/human/ に小さな JPEG（番号_実験_発明_段.jpg）。見た目の確認用で、合否は決めない
        Camera _hcam;
        RenderTexture _hrt;

        IEnumerator HumanWatch()
        {
            string dir = Path.Combine(OutputDir, "human");
            // 前の回の画像を消す（フォルダが開かれていて消せなくても、撮るのは続ける）
            try { if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir)) File.Delete(f); } catch (Exception e) { Log("HUMAN_SHOT cleanup skipped: " + e.Message); }
            Directory.CreateDirectory(dir);
            var go = new GameObject("HumanCaptureCamera");
            _hcam = go.AddComponent<Camera>();
            _hcam.enabled = false; _hcam.fieldOfView = 50f; _hcam.nearClipPlane = 0.05f;
            _hcam.clearFlags = CameraClearFlags.SolidColor; _hcam.backgroundColor = new Color(0.62f, 0.70f, 0.78f);
            _hrt = new RenderTexture(640, 480, 24);
            CourseRun seen = null;
            int idx = 0;
            var taken = new System.Collections.Generic.HashSet<int>();
            while (true)
            {
                var c = _app != null ? _app.Course : null;
                var run = c != null ? c.Run : null;
                if (run != null && c.Actor != null && c.DeviceView != null)
                {
                    if (!ReferenceEquals(run, seen)) { seen = run; idx++; taken.Clear(); }
                    float dur = Mathf.Max(0.5f, run.Duration);
                    int k = -1;
                    string mo = c.HumanMoment;
                    int mk = mo == "toss" ? 5 : mo == "crank" ? 6 : mo == "place" ? 7 : mo == "wrist" ? 8 : mo == "rub" ? 9 : -1;
                    if (mk >= 0 && !taken.Contains(mk)) k = mk;
                    else if (c.InPreRoll) { if (c.PreElapsed >= 0.68f && !taken.Contains(0)) k = 0; }
                    else
                    {
                        float e = c.Elapsed;
                        if (e > dur * 0.85f && !taken.Contains(3)) k = 3;
                        else if (e > dur * 0.5f && !taken.Contains(2)) k = 2;
                        else if (e > dur * 0.36f && !taken.Contains(4)) k = 4;
                        else if (e > dur * 0.15f && !taken.Contains(1)) k = 1;
                    }
                    if (k >= 0)
                    {
                        taken.Add(k);
                        string dev = _app.Current?.Current?.Id ?? "device";
                        string name = $"{idx:000}_{run.Result.Scenario}_{dev}_{k}";
                        HumanShot(Path.Combine(dir, name + ".jpg"), c);
                        Log($"HUMAN_SHOT {name}");
                    }
                }
                yield return null;
            }
        }

        void HumanShot(string file, CourseLabController c)
        {
            var space = c.transform;
            var h = c.Actor.transform;
            var chest = h.position + Vector3.up * 1.05f;
            Bounds b = default; bool any = false;
            foreach (var r in c.DeviceView.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var dev = any ? b.center : chest;
            var mid = Vector3.Lerp(chest, dev, 0.4f);
            float sep = Vector3.Distance(new Vector3(chest.x, 0f, chest.z), new Vector3(dev.x, 0f, dev.z));
            float dist = Mathf.Max(2.6f, sep * 1.3f + 1.6f);
            var dir = space.rotation * Quaternion.Euler(0f, 25f, 0f) * Vector3.back;
            var eye = mid + dir * dist + Vector3.up * 0.55f;
            _hcam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(mid - eye));
            _hcam.targetTexture = _hrt; _hcam.Render();
            var prev = RenderTexture.active; RenderTexture.active = _hrt;
            var tex = new Texture2D(_hrt.width, _hrt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _hrt.width, _hrt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev; _hcam.targetTexture = null;
            File.WriteAllBytes(file, tex.EncodeToJPG(80));
            Destroy(tex);
        }

        /// <summary>研究所の見た目の流れ：待機中 → 設計 → 組み立て（1.2 秒ごとに撮る）→ 試作品 → ゲートを通って実験場 → 戻る。</summary>
        IEnumerator RoomFlow()
        {
            Vector3 stand = new Vector3(0f, 1.6f, -3.3f), ahead = new Vector3(0f, 1.6f, 0f);
            yield return Shot("room_idle", eyeAt: stand, lookAt: ahead);
            yield return Shot("room_idle_panel");
            _app.SetRequestText(LabAppText.RainRequest);
            _app.SubmitRequest();
            yield return WaitState(LabState.AwaitingApproval);
            yield return Shot("room_design_panel");
            _app.ApprovePreview();
            int n = 0;
            while (_app.Sm.State != LabState.Editing && n < 24)
            {
                yield return Shot($"room_build_{n++:00}", eyeAt: stand, lookAt: ahead);
                yield return new WaitForSeconds(1.2f);
            }
            Check(_app.Sm.State == LabState.Editing && _app.View != null, "room: the build finishes");
            yield return new WaitForSeconds(2f);
            yield return Shot("room_done", eyeAt: stand, lookAt: ahead);
            yield return Shot("room_done_panel");
            yield return Shot("room_done_near", eyeAt: new Vector3(0.9f, 1.75f, -1.9f), lookAt: new Vector3(0f, 1.45f, 0f));
            yield return Shot("room_done_side", eyeAt: new Vector3(-2.4f, 1.6f, -1.6f), lookAt: new Vector3(0f, 1.3f, 0f));
            yield return Shot("room_product", device: true, productView: true);
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            _app.StartExperiment();
            float t0 = Time.time;
            for (int i = 0; i < 4 && !_app.InRainLab; i++)
            {
                yield return Shot($"room_gate_{i}", eyeAt: new Vector3(3.4f, 1.6f, -1.2f), lookAt: new Vector3(8f, 1.7f, 0f));
                yield return new WaitForSeconds(0.2f);
            }
            while (!_app.InRainLab && Time.time - t0 < 10f) yield return null;
            Check(_app.InRainLab, "room: moves to the experiment area");
            yield return WaitState(LabState.RunningTest);
            yield return new WaitForSeconds(3f);
            yield return Shot("room_rain", rainLab: true);
            Check(_app.Photo == null || !_app.Photo.Room.activeSelf, "room: the lab is not drawn in the experiment area");
            yield return WaitState(LabState.ReviewingResult, 60f);
            _app.ImproveAndRetest();
            yield return WaitState(LabState.Editing);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("room_back", eyeAt: stand, lookAt: ahead);
            Check(_app.Photo == null || _app.Photo.Room.activeSelf, "room: the lab is drawn again after coming back");
        }

        /// <summary>-ilabVerifyNames a,b：見本の名前で絞る（samples・runs と一緒に使う。無ければ全部。2026-12-25）。</summary>
        static readonly string[] NamesOnly = ReadNames();
        static string[] ReadNames()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-ilabVerifyNames");
            return i >= 0 && i + 1 < a.Length ? a[i + 1].Split(',') : null;
        }
        static bool NameWanted(string file) => NamesOnly == null || Array.IndexOf(NamesOnly, file) >= 0;

        IEnumerator Run()
        {
            yield return new WaitForSeconds(1f);
            // -ilabVerifyOnly checks：確かめる実験の流れだけを通す（実験場の見た目の直しを早く確かめるため。2026-12-07）
            var onlyArgs = Environment.GetCommandLineArgs();
            int oi = Array.IndexOf(onlyArgs, "-ilabVerifyOnly");
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "checks")
            {
                yield return new WaitForSeconds(1f);
                yield return CheckFlows();
                yield break;
            }
            // -ilabVerifyOnly ai：AI に頼まないと確かめられない流れだけを、本物の AI で通す（-ilabLiveAi <url> と一緒に。料金がかかる。2026-12-09）
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "ai")
            {
                yield return new WaitForSeconds(1f);
                yield return LiveAiFlow();
                yield break;
            }
            // -ilabVerifyOnly samples：見本の設計図の試用だけを通す（試用の机・壁の板・枠を早く確かめるため。2026-12-07）
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "samples")
            {
                yield return new WaitForSeconds(1f);
                yield return SampleRequestFlows();
                yield break;
            }
            // -ilabVerifyOnly trial：試用で必ず目の前に出るかだけを通す（-ilabVerifyNames で絞れる。2026-12-25）
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "trial")
            {
                yield return new WaitForSeconds(1f);
                yield return TrialPlaceFlow();
                yield break;
            }
            // -ilabVerifyOnly runs：見本の設計図の実験だけを通す（人の動きと道具の見え方を早く確かめるため。-ilabVerifyNames と一緒に使う。2026-12-25）
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "runs")
            {
                yield return new WaitForSeconds(1f);
                yield return SampleExperimentFlows();
                yield break;
            }
            // -ilabVerifyOnly fix：失敗した段差の実験から改良の案で合格するまでだけを通す（2026-12-25）
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "fix")
            {
                yield return new WaitForSeconds(1f);
                yield return FixFlow();
                yield return FixLimitFlow();
                yield break;
            }
            // -ilabVerifyOnly room：研究所の見た目だけを通す（部屋・組み立ての演出・試作品・ゲートの扉。写真のような研究所の確認用。2026-12-24）
            if (oi >= 0 && oi + 1 < onlyArgs.Length && onlyArgs[oi + 1] == "room")
            {
                yield return RoomFlow();
                yield break;
            }
            yield return Shot("overview_lab", overview: true);
            yield return Shot("lab_left_wall", eyeAt: new Vector3(-4.0f, 1.7f, 1.0f), lookAt: new Vector3(-8f, 2.0f, -2.5f));
            yield return Shot("lab_gate", eyeAt: new Vector3(4.5f, 1.6f, -4.5f), lookAt: new Vector3(8f, 1.0f, -1.0f));
            yield return Shot("lab_arm_pedestal", eyeAt: new Vector3(2.8f, 1.4f, -2.6f), lookAt: new Vector3(1.4f, 1.0f, -0.6f));
            yield return Shot("lab_ceiling", eyeAt: new Vector3(-1.0f, 1.6f, -3.5f), lookAt: new Vector3(5.5f, 4.6f, 3.0f));
            yield return Shot("lab_window", eyeAt: new Vector3(-1.5f, 1.6f, 3.0f), lookAt: new Vector3(1.5f, 0.6f, 7.8f));
            var grab = UnityEngine.Object.FindFirstObjectByType<ConsoleGrabHandle>();
            Check(grab != null && grab.Target == _app.ConsoleRoot && grab.isActiveAndEnabled, "panel grab handle exists under console");
            // 初めての人への案内（最初の起動だけ出る。検証では呼び出して撮り、終える）。設定の画面も撮る
            _app.RestartGuide();
            yield return null; yield return null;
            Check(_app.GuideStep == 0, "guide: starts on the request screen");
            yield return Shot("S01_guide_welcome_face", facePanel: "MainConsole");
            _app.GuideNext(); _app.GuideNext();
            yield return null; yield return null;
            yield return Shot("S01_guide_pick_face", facePanel: "MainConsole");
            _app.EndGuide();
            Check(!_app.GuideActive, "guide: can be ended");
            var uiForSettings = FindFirstObjectByType<LabUI>();
            uiForSettings.ToggleSettings();
            yield return null; yield return null;
            yield return Shot("settings_face", facePanel: "MainConsole");
            uiForSettings.ToggleSettings();
            yield return null;
            // 座って使う：視点を 40 cm 上げ、Quest の正面の合わせ直しで XR Origin が高さを戻しても保つ（134）
            if (_app.Origin != null && _app.Origin.CameraFloorOffsetObject != null)
            {
                var offT = _app.Origin.CameraFloorOffsetObject.transform;
                float y0 = offT.localPosition.y;
                _app.ToggleSeated();
                yield return null;
                Check(_app.Seated && Mathf.Abs(offT.localPosition.y - (y0 + LabApp.SeatedLift)) < 0.01f, $"seated: the view goes up 40 cm ({y0:0.00} -> {offT.localPosition.y:0.00}, mode {_app.Origin.CurrentTrackingOriginMode})");
                var lp = offT.localPosition; lp.y = y0; offT.localPosition = lp; // XR Origin が合わせ直しで高さを戻したとき
                yield return null; yield return null;
                Check(Mathf.Abs(offT.localPosition.y - (y0 + LabApp.SeatedLift)) < 0.01f, $"seated: the lift comes back after the origin resets the height ({offT.localPosition.y:0.00})");
                _app.ToggleSeated();
                yield return null;
                Check(!_app.Seated && Mathf.Abs(offT.localPosition.y - y0) < 0.01f, $"seated: standing returns to the original height ({offT.localPosition.y:0.00})");
                _app.Toast = null; _app.Notify();
                yield return null;
            }
            else Check(false, "seated: the XR Origin has a camera offset object");
            // S01：クイック発明は入力欄に反映するだけ
            _app.PickQuickInvention(LabAppText.RainRequest);
            Check(_app.Sm.State == LabState.Drafting, "quick pick does not start generation");
            Check(_app.InputWarning == null && _app.Toast == null && _app.PendingDeleteId == null, "runtime state starts as null (not serialized as empty string)");
            // パネルの高さ：目より下に出る／頭上に置かれても戻る／下げるボタンで下がる
            var head = _app.Origin != null ? _app.Origin.Camera.transform : null;
            Vector3 headLocal0 = head != null ? head.localPosition : Vector3.zero;
            if (head != null && head.localPosition.sqrMagnitude < 1e-6f)
            {
                head.localPosition = new Vector3(0, 1.15f, 0); // エディターでは頭の姿勢が来ないため、座った人の目の高さを疑似的に与える
                yield return new WaitForSeconds(1f);           // 起動時の位置合わせ（頭の姿勢が来るのを待っている）を走らせる
            }
            if (head != null && head.localPosition.sqrMagnitude > 1e-6f)
            {
                Check(_app.ConsoleRoot.position.y < head.position.y - 0.1f, $"console center starts below eye (eye={head.position.y:F2} console={_app.ConsoleRoot.position.y:F2})");
                var cp = _app.ConsoleRoot.position;
                _app.ConsoleRoot.position = new Vector3(cp.x, head.position.y + 0.8f, cp.z); // 頭上に置かれた状態を再現
                yield return new WaitForSeconds(2.5f);
                Check(_app.ConsoleRoot.position.y < head.position.y - 0.1f, "overhead console is pulled back below eye");
                float y0 = _app.ConsoleRoot.position.y;
                _app.NudgeConsoleHeight(-1);
                Check(_app.ConsoleRoot.position.y < y0 - 0.05f, "lower button moves console down");
                _app.NudgeConsoleHeight(+1);
                // 座っている人が立ち上がった→座り直したなど、目の高さが大きく変わった後も目より下に戻る
                head.localPosition = new Vector3(0, 1.65f, 0);
                yield return new WaitForSeconds(2.5f);
                head.localPosition = new Vector3(0, 1.10f, 0);
                yield return new WaitForSeconds(2.5f);
                Check(_app.ConsoleRoot.position.y < head.position.y - 0.1f, $"console follows when user sits down (eye={head.position.y:F2} console={_app.ConsoleRoot.position.y:F2})");
                head.localPosition = headLocal0;
            }
            else Log("SKIP console height checks (head pose not available in editor)");
            yield return Shot("S01_invention_input");
            yield return Shot("S01_invention_input_face", facePanel: "MainConsole");
            foreach (var tx in GameObject.Find("MainConsole").GetComponentsInChildren<TMPro.TMP_Text>())
            {
                var rt = tx.rectTransform;
                string txt = tx.text.Length > 24 ? tx.text.Substring(0, 24) : tx.text;
                Log($"TMP {tx.name} active={tx.isActiveAndEnabled} size={rt.rect.width:0}x{rt.rect.height:0} font={tx.font?.name} text={txt.Replace('\n', ' ')}");
            }
            // 空入力の警告
            _app.SetRequestText("  ");
            _app.SubmitRequest();
            Check(_app.InputWarning != null && _app.Sm.State == LabState.Drafting, "empty input warns: " + _app.InputWarning);
            // 未対応の発明 → エラー画面と代替案
            _app.SetRequestText("時間を止める時計を作って");
            _app.SubmitRequest();
            yield return WaitState(LabState.Error);
            yield return Shot("S02_error_unsupported");
            yield return Shot("S02_error_unsupported_face", facePanel: "MainConsole");
            _app.UseOfflineSample();
            yield return new WaitForSeconds(0.4f);
            yield return Shot("S02_generating");
            yield return Shot("S02_generating_face", facePanel: "MainConsole");
            yield return WaitState(LabState.AwaitingApproval);
            Check(_app.Preview != null && _app.Preview.Category == "protection", "preview DNA valid");
            // 設計の確認の「指示に戻る」は設計を残し、指示の画面の「設計の確認に戻る」で戻れる。アプリが止まっても残るよう、ファイルにも置く（132）
            var pendingDna = _app.Preview;
            Check(File.Exists(PendingDesignStore.PathIn(_app.DataRoot)), "pending: the design waiting for approval is kept on disk");
            _app.BackToDraft();
            yield return null;
            Check(_app.Sm.State == LabState.Drafting && _app.HasPendingDesign && ReferenceEquals(_app.Preview, pendingDna), "pending: back to the request keeps the design");
            int backBtn = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Count(t => t.gameObject.activeInHierarchy && t.text == "設計の確認に戻る");
            Check(backBtn >= 1, $"pending: the request screen offers the way back ({backBtn} buttons)");
            yield return Shot("S01_pending_face", facePanel: "MainConsole");
            var restored = PendingDesignStore.Load(_app.DataRoot, out string restoredRequest);
            Check(restored != null && DnaJson.ToJson(restored.Dna) == DnaJson.ToJson(pendingDna) && restoredRequest == _app.RequestText,
                "pending: the saved design reads back the same (as after a restart)");
            _app.ResumePendingDesign();
            yield return WaitState(LabState.AwaitingApproval);
            yield return null;
            Check(ReferenceEquals(_app.Preview, pendingDna), "pending: resuming shows the same design");
            // 設計ができたら、まず製品の説明のページ（概要・しくみ・部品の役割）
            var exUi = FindFirstObjectByType<LabUI>();
            Check(exUi != null && exUi.ExplainPage, "explain page shown first after design");
            yield return Shot("S02_explain");
            yield return Shot("S02_explain_face", facePanel: "MainConsole");
            if (exUi != null)
            {
                exUi.SelectExplainPart(1);
                yield return null;
                Check(exUi.ExplainPart == 1, "explain: select part");
                Check(exUi.Product != null && exUi.Product.Focus == 1, "explain: product preview zooms to the selected part");
                yield return Shot("S02_explain_part_face", facePanel: "MainConsole");
                exUi.ShowExplain(false);
                yield return null;
            }
            yield return Shot("S02_preview");
            yield return Shot("S02_preview_face", facePanel: "MainConsole");
            // 組み立ての途中で例外が出ても「組み立て中」のまま止まらず、エラーの画面へ移る。設計は残り、もう一度組み立てられる（133）
            _app.FailNextBuildForVerify = true;
            _app.ApprovePreview();
            yield return WaitState(LabState.Error, 10f);
            Check(_app.Sm.State == LabState.Error && _app.ErrorInBuild && _app.HasPendingDesign && _app.View == null && _app.Current == null
                && _app.Stages[DesignStage.Assembly] == StageStatus.Failed && File.Exists(PendingDesignStore.PathIn(_app.DataRoot)),
                "build failure: leaves the building state for the error screen and keeps the design");
            yield return Shot("S02_build_error_face", facePanel: "MainConsole");
            int retryBtn = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Count(t => t.gameObject.activeInHierarchy && t.text == "もう一度");
            Check(retryBtn == 0, $"build failure: no paid retry button ({retryBtn})");
            _app.DismissError();
            yield return null;
            Check(_app.Sm.State == LabState.Drafting && _app.HasPendingDesign, "build failure: back to the request with the design kept");
            _app.ResumePendingDesign();
            yield return WaitState(LabState.AwaitingApproval);
            yield return null;
            Check(ReferenceEquals(_app.Preview, pendingDna) && _app.Stages[DesignStage.Assembly] == StageStatus.Waiting, "build failure: the same design can be approved again");
            if (exUi != null) { exUi.ShowExplain(false); yield return null; }
            _app.ApprovePreview();
            yield return new WaitForSeconds(0.6f);
            yield return Shot("S02_building");
            yield return Shot("S02_building_face", facePanel: "MainConsole");
            yield return WaitState(LabState.Editing);
            Check(!File.Exists(PendingDesignStore.PathIn(_app.DataRoot)) && !_app.HasPendingDesign, "pending: approving clears the pending design");
            yield return Shot("S03_edit");
            yield return Shot("S03_edit_face", facePanel: "MainConsole");
            // 輪の中は試作品の立体。部品を選ぶとその部品に寄り、「全体を見る」で戻る
            if (exUi != null)
            {
                Check(exUi.Product != null && exUi.Product.Shown && exUi.Product.Focus == -1, "edit: product preview shows the whole product");
                exUi.StepPartAndZoom(+1);
                yield return null;
                Check(exUi.ProductZoomed && exUi.Product.Focus == _app.SelectedPartIndex && _app.SelectedPartIndex == 1, "edit: selecting a part zooms to it");
                yield return Shot("S03_zoom_face", facePanel: "MainConsole");
                exUi.ShowWholeProduct();
                yield return null;
                Check(!exUi.ProductZoomed && exUi.Product.Focus == -1, "edit: back to the whole product");
                // 押したまま動かすと回り、そのあとは自動で回らない
                float yaw0 = exUi.Product.Yaw;
                exUi.Product.Orbit(new Vector2(40f, -20f));
                yield return null;
                Check(exUi.Product.Manual && Mathf.Abs(Mathf.DeltaAngle(exUi.Product.Yaw, yaw0 - 18f)) < 0.01f, "edit: dragging turns the product and stops the auto turn");
                yield return Shot("S03_turned_face", facePanel: "MainConsole");
                exUi.StepPartAndZoom(-1);
                yield return null;
                exUi.ShowWholeProduct();
                yield return null;
            }
            yield return Shot("S03_device_rain", device: true);
            yield return Shot("S03_product_rain", device: true, productView: true);
            yield return Shot("S03_device_rain_core", device: true, devicePart: "core");

            // 発明台の上で回す（右スティック・「向き ◀ ▶」）。試用を止めても回した向きに戻る
            _app.TurnDisplay(90f);
            float want = _app.DisplayPoint.eulerAngles.y + 90f;
            Check(Mathf.Abs(Mathf.DeltaAngle(_app.View.transform.eulerAngles.y, want)) < 0.5f, "display turns 90 degrees");
            yield return Shot("S03_device_turned", device: true);

            // 試用：起動して追従（Editorではカメラが頭）
            _app.ToggleDevice();
            Check(_app.DeviceRunning, "device activates");
            _app.ToggleDevice();
            Check(Mathf.Abs(Mathf.DeltaAngle(_app.View.transform.eulerAngles.y, want)) < 0.5f, "display keeps its turn after the trial");
            _app.TurnDisplay(-90f);

            // 実験 Rev.1（重さと電力を入れた計算。空想の条件は 2026-11-28 になくした）
            _app.TestConfig = new RainExperimentConfig { Mode = LabModes.Reality, RainIntensity = 30, WindSpeed = 4, WindDirectionDeg = 90, Seed = 2026, DurationSec = 10 };
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            yield return Shot("S04_test_setup");
            yield return Shot("S04_test_setup_face", facePanel: "MainConsole");
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return new WaitForSeconds(4f);
            yield return Shot("S05_running", rainLab: true);
            _rainRunningShot = _lastShot;
            yield return HumanInRainCheck();
            yield return Shot("S05_running_face", facePanel: "MainConsole");
            yield return WaitState(LabState.ReviewingResult);
            var r1 = _app.LastResult;
            Log($"RESULT rev{r1.Revision} {r1.Config.Mode} wetness={r1.WetnessScore:0.00} coverage={r1.CoverageRatio:0.000} hits={r1.DeviceHits}/{r1.BaselineHits}");
            yield return Shot("S05_result_rev1", rainLab: true);
            yield return Shot("S05_result_rev1_face", facePanel: "MainConsole");
            _rainResultShot = _lastShot; // サイトの見本の結果の写真（パネルを正面から）

            // 改良：風上に寄せる（雨の傾きの分だけ覆いを風上へ。2 回で目安の 80 % に届く）
            _app.ImproveAndRetest();
            yield return WaitState(LabState.Editing);
            _app.PickRevision("風上に寄せて");
            _app.RequestRevision();
            float t = 0; while (_app.PendingRevision == null && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            Check(_app.PendingRevision != null && _app.PendingRevision.Success, "revision proposal (wind)");
            yield return Shot("S03_revision_diff");
            yield return Shot("S03_revision_diff_face", facePanel: "MainConsole");
            _app.Save();
            Check(_app.Sm.State == LabState.Editing && _app.PendingRevision != null && _app.Toast != null && _app.Toast.Contains("未適用"),
                "save is blocked with a notice while a revision proposal is pending");
            _app.ApproveRevision();
            _app.PickRevision("風上に寄せて");
            _app.RequestRevision();
            t = 0; while (_app.PendingRevision == null && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            _app.ApproveRevision();
            Check(_app.Current.Current.Revision == 3, "revision count = 3");
            Check(Mathf.Approximately(_app.Current.Current.GetParameter("follow_head", "windLead", 0), 1f), "windward lead raised to 1");
            // 元に戻す → やり直し
            _app.Undo();
            Check(_app.Current.Current.Revision == 2, "undo returns to rev2");
            _app.PickRevision("風上に寄せて");
            _app.RequestRevision();
            t = 0; while (_app.PendingRevision == null && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            _app.ApproveRevision();
            yield return Shot("S03_after_revision");
            // 編集の画面の数字は、今の版（まだ実験していない）の値に見せず、どの版の実験かを書く
            yield return null;
            {
                int curRev = _app.Current.Current.Revision;
                bool labeled = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)
                    .Any(tx => tx.gameObject.activeInHierarchy && tx.text.Contains($"Rev.{curRev} は未実験"));
                Check(labeled, $"edit: the last result names its revision and says Rev.{curRev} is untested");
                yield return Shot("S03_after_revision_face", facePanel: "MainConsole");
            }
            // 承認したあとも、編集の画面から製品の説明を開ける（戻ると編集のまま）
            if (exUi != null)
            {
                exUi.OpenExplain();
                yield return null;
                Check(exUi.ExplainPage && _app.Sm.State == LabState.Editing, "explain opens from editing");
                yield return Shot("S03_explain_face", facePanel: "MainConsole");
                exUi.ShowExplain(false);
                yield return null;
                Check(!exUi.ExplainPage && _app.Sm.State == LabState.Editing, "explain closes back to editing");
            }

            // 同一条件で再実験
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            _app.StartExperiment();
            yield return WaitState(LabState.ReviewingResult, 40f);
            var r2 = _app.LastResult;
            Log($"RESULT rev{r2.Revision} {r2.Config.Mode} wetness={r2.WetnessScore:0.00} coverage={r2.CoverageRatio:0.000} hits={r2.DeviceHits}/{r2.BaselineHits}");
            Check(_app.BaselineResult != null && _app.BaselineResult.Revision == 1, "comparison baseline is rev1 under same conditions");
            Check(r2.WetnessScore < r1.WetnessScore, "improvement reduced wetness");
            Check(r2.CoverageRatio >= RainExperimentResult.SuccessCoverage, $"rev3 reaches the 80% target ({r2.CoverageRatio:0.000})");
            // 偶然で決まる所（雨粒の位置）を変えた計算し直し（2026-12-03）：1 フレームに 1 回ずつ計算し終えたら、結果の画面に出る
            // 画面と同じ結果（LastResult）で聞く：別の結果を聞くと、画面の計算し直しと互いにやり直しになる
            float sw = 0f; bool sweeping = true; SeedSweepResult sweep = null;
            while (sw < 15f) { sweep = _app.SweepFor(_app.LastResult, out sweeping); if (!sweeping) break; sw += Time.unscaledDeltaTime; yield return null; }
            yield return null;
            Check(!sweeping && sweep != null && sweep.Runs == SeedSweep.Runs && sweep.Min <= _app.LastResult.CoverageRatio && _app.LastResult.CoverageRatio <= sweep.Max,
                $"seed sweep: {sweep?.Passed}/{sweep?.Runs} passed, coverage {sweep?.Min:0.000}..{sweep?.Max:0.000}");
            Check(ShownOrPaged("回のうち"), "result screen shows the seed sweep line");
            yield return Shot("S05_result_compare", rainLab: true);
            yield return Shot("S05_result_compare_face", facePanel: "MainConsole");
            // 結果の画面からも開ける。開いたまま次の実験に移ると閉じる
            if (exUi != null)
            {
                exUi.OpenExplain();
                yield return null;
                Check(exUi.ExplainPage, "explain opens from result");
                yield return Shot("S05_explain_face", facePanel: "MainConsole");
            }

            // 同じ条件でもう一度（重さと電力を入れた計算なので、電力と電池の持ちが出る）
            _app.RerunSameConditions();
            yield return WaitState(LabState.ReviewingResult, 40f);
            Check(exUi == null || !exUi.ExplainPage, "explain closes when the screen changes");
            var r3 = _app.LastResult;
            Log($"RESULT rev{r3.Revision} {r3.Config.Mode} wetness={r3.WetnessScore:0.00} coverage={r3.CoverageRatio:0.000} energy={r3.EnergyWh:0.000}Wh drift={r3.DriftM:0.00}");
            Check(r3.Config.Mode == LabModes.Reality && r3.EnergyWh.HasValue, "reality result has energy");
            yield return Shot("S05_result_reality", rainLab: true);
            _rainRealityShot = _lastShot;
            yield return Shot("S05_result_reality_face", facePanel: "MainConsole");
            Check(r3.RuntimeMinutesMin.HasValue && r3.RuntimeMinutesMin <= r3.RuntimeMinutes && r3.RuntimeMinutes <= r3.RuntimeMinutesMax, "reality runtime range brackets nominal");

            // REALITY 前提係数と出典
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(_app.TestConfig.Mode == LabModes.Reality, "setup keeps reality mode");
            yield return Shot("S04_reality_setup", rainLab: true);
            yield return Shot("S04_reality_setup_face", facePanel: "MainConsole");
            _app.ShowCoefficients();
            Check(_app.CoefficientPage == 0 && _app.CoefficientPageCount >= 2, "coefficient table opens");
            yield return Shot("S04_coefficients_p1", rainLab: true);
            yield return Shot("S04_coefficients_p1_face", facePanel: "MainConsole");
            for (int p = 2; p <= _app.CoefficientPageCount; p++)
            {
                _app.StepCoefficientPage(+1);
                yield return Shot("S04_coefficients_p" + p, rainLab: true);
            }
            _app.HideCoefficients();
            Vector3 driftBefore = _app.View != null ? _app.View.ExtraOffset : Vector3.zero;
            _app.BackToEditing();
            yield return WaitState(LabState.Editing, 20f);
            // 実験場の流れによるずれと、判定用マネキンの頭について行く先を残したまま研究室へ戻らない（139）
            {
                var fh = _app.View != null ? _app.View.Get<FollowHeadBehavior>() : null;
                Check(!_app.InRainLab && _app.View != null && _app.View.ExtraOffset == Vector3.zero && (fh == null || fh.Target == null),
                    $"back from the rain lab: the drift and the head follow are cleared (before {driftBefore:F2}, after {(_app.View != null ? _app.View.ExtraOffset : Vector3.zero):F2})");
            }

            yield return VersionsFlow();

            // 保存 → ギャラリー
            _app.Save();
            yield return WaitState(LabState.Saved);
            // 依頼文と、版ごとに改良を頼んだ文が保存されている（元に戻して頼み直した Rev.3 は、頼み直した方）
            {
                var saved = _app.Repo.Load(_app.Current.Current.Id, out var loadErr);
                var n2 = saved?.NoteFor(2); var n3 = saved?.NoteFor(3);
                Check(saved != null && saved.RequestText == LabApp.DefaultRainRequest && saved.DesignSource == "offline", "saved: request text and design source " + loadErr);
                Check(n2 != null && n2.Request == "風上に寄せて" && n2.Source == "offline" && n2.Changes.Count > 0, "saved: rev2 note keeps the revision request");
                Check(n3 != null && n3.Request == "風上に寄せて" && saved.RevisionNotes.Count == 2, "saved: rev3 note after undo and redo");
            }
            ExportGlb("rain_rev" + _app.Current.Current.Revision, _app.Current.Current);
            // 発明ライブラリの見本：公開データ・3D・写真（発明台に置いた最後の版、実験の様子、研究所の結果の画面）
            yield return Shot("S06_product_final_rain", device: true, productView: true);
            {
                var saved = _app.Repo.Load(_app.Current.Current.Id, out _);
                int rev = saved.Current.Revision;
                WriteSample(saved, new[]
                {
                    // 一覧の写真は、利用者の公開と同じく真ん中の試作品を撮ったもの（研究室の画面の切り抜きを混ぜない。2026-12-08）
                    ("stage", $"IMPOSSIBLE LAB で組み立てた Rev.{rev} の試作品", rev, StagePhoto(saved.Current)),
                    ("experiment", "Rev.1 の実験。横風 4 m/s、雨量 30 mm/h の中で人型の頭が濡れた", 1, CropJpg(_rainRunningShot, 440, 0, 720, 400)),
                    ("experiment", $"Rev.{rev} の実験。雨の傾きに合わせて風上へ寄せ、合格の基準の 80 % に届いた", rev, CropJpg(_rainRealityShot, 440, 0, 720, 400)),
                    ("result", "Rev.1 の結果", 1, CropJpg(_rainResultShot, 40, 80, 1060, 670)),
                });
            }
            yield return Shot("S06_saved");
            yield return Shot("S06_saved_face", facePanel: "MainConsole");
            if (exUi != null)
            {
                exUi.OpenExplain();
                yield return null;
                Check(exUi.ExplainPage && _app.Sm.State == LabState.Saved, "explain opens from saved");
                yield return Shot("S06_explain_face", facePanel: "MainConsole");
                exUi.ShowExplain(false);
                yield return null;
            }
            // 発明ライブラリに公開する（PC の代わりに、送った中身を受け取って採用を1件返す）
            var library = new FakeLibrary { InventionId = _app.Current.Current.Id, Name = _app.Current.Current.Name };
            yield return PublishFlow(library);
            yield return RenameFlow();
            yield return LongTextFlow();

            _app.OpenGallery();
            yield return WaitState(LabState.Gallery);
            Check(_app.PendingDeleteId == null, "gallery opens without delete dialog");
            Check(_app.Sm.State == LabState.Gallery && _app.MineFor(library.InventionId) != null, "gallery knows the published invention");
            yield return Shot("S06_gallery");
            yield return Shot("S06_gallery_face", facePanel: "MainConsole");
            // 7件以上ならページ送り（新しい順に6件ずつ）
            var gui = FindFirstObjectByType<LabUI>();
            if (_app.GalleryEntries.Count > LabUI.GalleryPerPage)
            {
                gui.StepGalleryPage(+1);
                yield return null;
                Check(gui.GalleryPage == 1, $"gallery moves to page 2 ({_app.GalleryEntries.Count} entries)");
                yield return Shot("S06_gallery_p2");
                yield return Shot("S06_gallery_p2_face", facePanel: "MainConsole");
                gui.StepGalleryPage(-1);
                yield return null;
            }
            else Log($"gallery paging not exercised ({_app.GalleryEntries.Count} entries)");
            // タグで絞り込み：選んだタグの発明だけになり、「すべて」で戻る
            var tagCounts = GalleryFilter.Counts(_app.GalleryEntries);
            var pick = tagCounts.Where(x => x.count < _app.GalleryEntries.Count).Select(x => x.tag.Id).FirstOrDefault() ?? tagCounts.Select(x => x.tag.Id).FirstOrDefault();
            if (pick != null)
            {
                gui.SetGalleryTag(pick);
                yield return null;
                var shown = GalleryFilter.Apply(_app.GalleryEntries, gui.GalleryTag);
                Check(gui.GalleryTag == pick && shown.Count == tagCounts.First(x => x.tag.Id == pick).count && shown.All(e => e.Tags.Contains(pick)) && gui.GalleryPage == 0,
                    $"gallery filters by tag {pick} ({shown.Count}/{_app.GalleryEntries.Count})");
                yield return Shot("S06_gallery_tag");
                yield return Shot("S06_gallery_tag_face", facePanel: "MainConsole");
                gui.SetGalleryTag(null);
                yield return null;
                Check(gui.GalleryTag == null, "gallery tag filter clears");
            }
            else Log("gallery tag filter not exercised (no tags)");
            _app.AskDelete(_app.Current.Current.Id);
            yield return null; yield return null;
            yield return Shot("S06_delete_confirm");
            yield return Shot("S06_delete_confirm_face", facePanel: "MainConsole");
            _app.CancelDelete();

            // 再起動相当：新しいリポジトリから読み込み、同じDNAか
            var repo = new InventionRepository(_app.DataRoot);
            var loaded = repo.Load(_app.Current.Current.Id, out var err);
            Check(loaded != null && DnaJson.ToJson(loaded.Current) == DnaJson.ToJson(_app.Current.Current), "saved DNA restores identically " + err);
            Check(loaded != null && loaded.Experiments.Count >= 3, "experiment records persisted");
            string rainId = _app.Current.Current.Id;
            yield return LoadDiscarding(rainId);
            yield return WaitState(LabState.Editing);
            yield return Shot("S03_loaded_from_gallery");

            // 手元メニュー：表示・収まり・効果音の切り替え
            var hm = _app.GetComponent<HandMenu>();
            if (!LabApp.HandMenuEnabled) Check(hm == null, "hand menu disabled (not created)");
            else Check(hm != null && hm.Canvas != null, "hand menu created (Left Controller found)");
            if (hm != null && hm.Canvas != null)
            {
                var eye = new Vector3(0, 1.6f, -3.3f);
                var at = eye + new Vector3(0.12f, -0.25f, 0.45f);
                hm.PoseOverride = new Pose(at, Quaternion.LookRotation(at - eye));
                hm.ForceVisible = true;
                yield return null; yield return null;
                Check(hm.Shown, "hand menu shows");
                yield return Shot("hand_menu");
                CheckFits("hand_menu", hm.Canvas);
                bool soundBefore = _app.Fx.SoundOn;
                var soundBtn = hm.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.GetComponentInChildren<TMPro.TMP_Text>().text.Contains("効果音"));
                soundBtn?.onClick.Invoke();
                Check(soundBtn != null && _app.Fx.SoundOn != soundBefore, "hand menu toggles sound");
                _app.Fx.SoundOn = soundBefore;
                hm.ForceVisible = false; hm.PoseOverride = null;
                yield return null;
            }

            // 採用の知らせ：最初の指示の画面に一度だけ出て、読んだら消える
            yield return NewInventionDiscarding();
            yield return null; yield return null;
            Check(_app.AdoptionNotices.Count == 1 && _app.AdoptionNotices[0].adoption.Id == library.AdoptionId, "library: adoption notice waits on the request screen");
            yield return Shot("S01_adoption_notice_face", facePanel: "MainConsole");
            _app.DismissAdoptionNotices();
            yield return null;
            Check(_app.AdoptionNotices.Count == 0 && _app.Library.SeenAdoptions.Contains(library.AdoptionId), "library: notice dismissed and remembered");
            yield return TrashFlow(library, rainId);
            // 端末の記録から検証の分を消して、次の検証でも同じように出るようにする
            _app.Library.SeenAdoptions.Remove(library.AdoptionId);
            _app.Library.Published.Remove(library.InventionId);
            _app.Library.Save(_app.DataRoot);
            _app.Mine.Clear();
            _app.VerifyHoldsPc = false;
            _app.ProxyOnline = null;
            _app.Notify();

            // 運搬ロボット（障害物コース）・空飛ぶ靴（飛行デッキ）：生成 → 試用 → 実験 → 改良 → 再実験 → REALITY → 保存
            foreach (var (req, cat, fix, key) in new[] {
                ("自動でついてくる運搬ロボットを作って", "carrier", "障害物をよけて", "collisionCount"),
                ("空を飛べる靴を作って", "mobility", "風で揺れないようにして", "stabilityScore") })
            {
                yield return NewInventionDiscarding();
                _app.SetRequestText(req);
                float w0 = 0;
                while (_app.Sm.State == LabState.Drafting && w0 < 10f) { _app.SubmitRequest(); w0 += Time.unscaledDeltaTime; yield return null; }
                yield return WaitState(LabState.AwaitingApproval);
                Check(_app.Preview != null && _app.Preview.Category == cat, $"{cat}: offline design generated");
                // 読み上げ（2026-11-27）：設計ができたら読み上げる文を用意する（PC とつながっていないので声は出さない）
                Check(_app.SpeechOn && _app.SpeechWanted == SpeechLines.Design(_app.Preview), $"{cat}: design is announced ({_app.SpeechWanted})");
                yield return Shot($"S02_preview_{cat}");
                _app.ApprovePreview();
                yield return WaitState(LabState.Editing);
                yield return Shot($"S03_edit_{cat}");
                yield return Shot($"S03_device_{cat}", device: true);
                yield return Shot($"S03_product_{cat}", device: true, productView: true);
                if (cat == "carrier")
                {
                    int rev = _app.Current.Current.Revision;
                    _app.StepAppearance(+1);
                    yield return null;
                    Check(_app.Current.Current.Appearance == "safety_orange" && _app.Current.Current.Revision == rev, "appearance preset changes without a new revision");
                    yield return Shot("S03_appearance_carrier");
                    Check(FindFirstObjectByType<ProductPreview>()?.ShownAppearance == "safety_orange", "panel product is redrawn in the new appearance");
                    // 部品の形・素材の切り替え：改良の版が増え、総質量が変わり、元に戻せる
                    _app.StepSelectedPart(+1);
                    yield return null;
                    var part = _app.SelectedPart;
                    Check(part != null && _app.SelectedPartIndex == 1 && _app.PartHighlightVisible, "part selection moves and the part is framed");
                    float kg0 = MassModel.TotalKg(_app.Current.Current);
                    string mat0 = part.MaterialOrDefault, shape0 = part.ShapeOrDefault;
                    _app.StepPartMaterial(+1);
                    _app.StepPartShape(+1);
                    yield return null;
                    var edited = _app.Current.Current.FindPart(part.Id);
                    Check(_app.Current.Current.Revision == rev + 2 && edited.MaterialOrDefault != mat0 && edited.ShapeOrDefault != shape0, "part material and shape change as new revisions");
                    Check(!Mathf.Approximately(MassModel.TotalKg(_app.Current.Current), kg0), "total mass follows the material/shape change");
                    Check(_app.PartHighlightVisible, "frame follows the rebuilt part");
                    yield return Shot("S03_part_edit_carrier");
                    yield return Shot("S03_part_edit_face", facePanel: "MainConsole");
                    _app.Undo(); _app.Undo();
                    yield return null;
                    Check(_app.Current.Current.Revision == rev && _app.Current.Current.FindPart(part.Id).MaterialOrDefault == mat0, "undo restores part material");
                }
                _app.ToggleDevice();
                yield return new WaitForSeconds(1.5f);
                Check(_app.DeviceRunning, $"{cat}: device activates in workshop");
                yield return Shot($"S03_trial_{cat}");
                _app.ToggleDevice();
                _app.GoToTestSetup();
                yield return WaitState(LabState.ConfiguringTest);
                Check(_app.TestConfig.Environment == LabEnvironments.ForCategory(cat), $"{cat}: environment = {_app.TestConfig.Environment}");
                if (cat == "mobility")
                {
                    Check(Mathf.Approximately(_app.TestConfig.WindDirectionDeg, 0f) && Mathf.Approximately(_app.TestConfig.WindSpeed, 4f),
                        $"mobility: default wind is crosswind 4 m/s (dir={_app.TestConfig.WindDirectionDeg:0} speed={_app.TestConfig.WindSpeed:0.0})");
                    _app.TestConfig.WindDirectionDeg = 0f; _app.TestConfig.WindSpeed = 4f;
                }
                _app.Notify();
                yield return null;
                yield return Shot($"S04_setup_{cat}");
                _app.StartExperiment();
                yield return WaitState(LabState.RunningTest);
                yield return new WaitForSeconds(3f);
                yield return Shot($"S05_running_{cat}", rainLab: true);
                yield return WaitState(LabState.ReviewingResult, 60f);
                var c1 = _app.LastResult;
                Check(c1 != null && !c1.IsRain && c1.Metrics.Count > 0, $"{cat}: result has metrics");
                float before = c1?.Metric(key)?.Value ?? 0f;
                Log($"RESULT {cat} rev{c1?.Revision} {c1?.Config.Mode} passed={c1?.Passed} {string.Join(" ", c1?.Metrics.Select(m => m.Key + "=" + m.Display) ?? new string[0])}");
                yield return Shot($"S05_result_{cat}_rev1", rainLab: true);
                _app.ImproveAndRetest();
                yield return WaitState(LabState.Editing);
                _app.PickRevision(fix);
                _app.RequestRevision();
                float tw = 0; while (_app.PendingRevision == null && tw < 5f) { tw += Time.unscaledDeltaTime; yield return null; }
                Check(_app.PendingRevision != null && _app.PendingRevision.Success, $"{cat}: revision proposal ({fix})");
                _app.ApproveRevision();
                _app.GoToTestSetup();
                yield return WaitState(LabState.ConfiguringTest);
                _app.StartExperiment();
                yield return WaitState(LabState.ReviewingResult, 60f);
                var c2 = _app.LastResult;
                float after = c2?.Metric(key)?.Value ?? 0f;
                Log($"RESULT {cat} rev{c2?.Revision} {c2?.Config.Mode} passed={c2?.Passed} {string.Join(" ", c2?.Metrics.Select(m => m.Key + "=" + m.Display) ?? new string[0])}");
                Check(_app.BaselineResult != null, $"{cat}: compared with previous revision");
                Check(cat == "carrier" ? after < before : after > before, $"{cat}: {key} improved {before:0.##} -> {after:0.##}");
                yield return Shot($"S05_result_{cat}_compare", rainLab: true);
                Check(c2 != null && c2.Config.Mode == LabModes.Reality, $"{cat}: runs with weight and power");
                if (cat == "mobility") Check(c2 != null && c2.Limits.Any(l => l.Contains("電池切れ")), "mobility: shows the power limit");
                _app.Save();
                yield return WaitState(LabState.Saved, 20f);
                Check(!_app.InRainLab && _app.View != null && _app.View.ExtraOffset == Vector3.zero, $"{cat}: saving from the result screen leaves no drift (139)");
                var saved = _app.Repo.Load(_app.Current.Current.Id, out var serr);
                Check(saved != null && saved.Experiments.Count >= 2 && saved.Experiments.All(e => e.Environment == LabEnvironments.ForCategory(cat)), $"{cat}: saved with experiments {serr}");
            }

            // 動作プログラム（仕様 28、G-A2）：見本「自動で開くゴミ箱」を研究室で試用する
            yield return MotionBinFlow();

            // 2026-11-22 Quest で AI が設計したキャリーバッグ：薄い骨組み（持ち手）は枠で描き、実験場で車輪が床に埋まらない
            yield return CarryBagFlow();

            // 移動の実験のあとに雨具へ戻ると、風が雨の初期値（90°・3 m/s）に戻る（Quest 実機で 4 m/s が引き継がれた不具合）
            yield return LoadDiscarding(rainId);
            yield return WaitState(LabState.Editing);
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(_app.TestConfig.Environment == LabEnvironments.RainLab && Mathf.Approximately(_app.TestConfig.WindSpeed, 3f) && Mathf.Approximately(_app.TestConfig.WindDirectionDeg, 90f),
                $"rain after mobility: wind reset (speed={_app.TestConfig.WindSpeed:0.0} dir={_app.TestConfig.WindDirectionDeg:0})");
            _app.BackToEditing();
            yield return WaitState(LabState.Editing);

            // 記録したAI応答（部品5・機能5・パラメータ9）でも、全項目がパネル内に収まる
            string fixture = Path.Combine(Application.dataPath, "_ImpossibleLab/Tests/EditMode/Fixtures/ai_design_response.json");
            Check(File.Exists(fixture), "AI design fixture exists");
            if (File.Exists(fixture))
            {
                _app.SetDesignServiceForVerify(new FixtureDesignService(File.ReadAllText(fixture)));
                yield return NewInventionDiscarding();
                _app.SetRequestText("雨の日に両手が空く道具");
                // 画面移動の演出中は送信を受け付けないため、受け付けられるまで送り直す
                float wait = 0;
                while (_app.Sm.State == LabState.Drafting && wait < 10f) { _app.SubmitRequest(); wait += Time.unscaledDeltaTime; yield return null; }
                yield return WaitState(LabState.AwaitingApproval);
                yield return Shot("S02_preview_ai");
                yield return Shot("S02_preview_ai_face", facePanel: "MainConsole");
                _app.ApprovePreview();
                yield return WaitState(LabState.Editing);
                yield return Shot("S03_edit_ai_p1");
                var ui = FindFirstObjectByType<LabUI>();
                ui.StepParamPage(+1);
                yield return null;
                Check(ui.ParamPage == 1, "parameter list moves to page 2");
                yield return Shot("S03_edit_ai_p2");
                ui.StepParamPage(+1);
                yield return null;
                yield return Shot("S03_edit_ai_p3");
            }

            // 6週目 S02・S04：AI v2 の設計（記録した応答 r03：要望5件・実験計画3案）。機能対応表のページ送り → AI 案を選んで実行
            string fixtureV2 = Path.Combine(Application.dataPath, "_ImpossibleLab/Tests/EditMode/Fixtures/ai_design_v2_r03.json");
            Check(File.Exists(fixtureV2), "AI v2 design fixture exists");
            if (File.Exists(fixtureV2))
            {
                _app.SetDesignServiceForVerify(new FixtureDesignService(File.ReadAllText(fixtureV2)));
                yield return NewInventionDiscarding();
                _app.SetRequestText("暑い日の通学で日陰がほしい");
                float wait2 = 0;
                while (_app.Sm.State == LabState.Drafting && wait2 < 10f) { _app.SubmitRequest(); wait2 += Time.unscaledDeltaTime; yield return null; }
                yield return WaitState(LabState.AwaitingApproval);
                var mapRows = _app.FunctionRows(_app.Preview, out bool mapDerived);
                Check(mapRows.Count == 5 && !mapDerived && mapRows.Any(r => !r.Verifiable) && mapRows.Take(2).All(r => r.PlanTitle != null),
                    $"S02: AI function map ({mapRows.Count} rows, derived={mapDerived}, plans={string.Join(",", mapRows.Select(r => r.PlanTitle ?? "-"))})");
                // 設計ができると製品の説明のページが先に開くので、閉じて設計の確認（要望の確かめ方）を見る
                var ui2 = FindFirstObjectByType<LabUI>();
                ui2.ShowExplain(false);
                yield return null;
                Check(!ui2.ExplainPage, "S02: design check page (needs map) is shown");
                Check(!mapRows.Any(r => r.NoPlan) || OnScreen("実験の候補なし"), "S02: a need without an experiment says so");
                yield return Shot("S02_function_map_ai_p1");
                yield return Shot("S02_function_map_ai_p1_face", facePanel: "MainConsole");
                int LawRows() => FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Count(t => t.gameObject.activeInHierarchy && t.text == "確かめる法律");
                int lawRows = LawRows();
                ui2.StepNeedPage(+1);
                yield return null;
                Check(ui2.NeedPage == 1, "S02: function map moves to page 2");
                yield return Shot("S02_function_map_ai_p2");
                yield return Shot("S02_function_map_ai_p2_face", facePanel: "MainConsole");
                // 確かめるべき法律（2026-12-07。SERVICE_READINESS 114）：電池と飛ぶ部品があるので、要望の後ろに並ぶ。
                // 行の高さで頁を分けるので（2026-12-20）、全部の頁を送って数える
                for (int guard = 0; guard < 10; guard++)
                {
                    lawRows += LawRows();
                    int before = ui2.NeedPage;
                    ui2.StepNeedPage(+1);
                    yield return null;
                    if (ui2.NeedPage == before) break;
                }
                var laws = LegalChecklist.For(_app.Preview);
                Check(laws.Count > 0 && lawRows == laws.Count, $"S02: legal rows follow the needs ({lawRows} rows, {string.Join(",", laws.Select(l => l.Id))})");
                _app.ApprovePreview();
                yield return WaitState(LabState.Editing);
                _app.GoToTestSetup();
                yield return WaitState(LabState.ConfiguringTest);
                Check(_app.PlanOptions.Count(c => c.FromAi) == 3 && _app.SelectedPlan.FromAi, $"S04: AI plans listed first ({_app.PlanOptions.Count(c => c.FromAi)} AI / {_app.PlanOptions.Count})");
                yield return Shot("S04_plan_ai");
                yield return Shot("S04_plan_ai_face", facePanel: "MainConsole");
                _app.SelectPlan(1);
                yield return null;
                Check(_app.PlanIndex == 1 && _app.SelectedPlan.FromAi, "S04: second AI plan selected");
                float tw2 = 0; while (_app.Transitioning && tw2 < 10f) { tw2 += Time.unscaledDeltaTime; yield return null; }
                _app.StartExperiment();
                yield return WaitState(LabState.RunningTest);
                yield return WaitState(LabState.ReviewingResult, 60f);
                var ra = _app.LastResult;
                Check(ra != null && ra.IsScenarioLab && ra.Metrics.Count > 0, $"S05: AI plan ran ({ra?.Criteria})");
                Log($"RESULT plan-ai passed={ra?.Passed} {string.Join(" ", ra?.Metrics.Select(m => m.Key + "=" + m.Display) ?? new string[0])} | {ra?.Criteria}");
                yield return Shot("S05_result_plan_ai", rainLab: true);
                yield return Shot("S05_result_plan_ai_face", facePanel: "MainConsole");
                _app.BackToEditing();
                yield return WaitState(LabState.Editing);
            }

            // 6週目 S04：組み立て式の実験（機能ブロック）を実験計画で選び・編集して実行する
            yield return PlanLabFlow("light", @"{ ""schemaVersion"": 2, ""id"": ""verify-night-light"", ""name"": ""夜道の足元ライト"", ""purpose"": ""夜道で足元を照らし、周りに知らせる"", ""tags"": [""lighting""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0, 0], ""scale"": [0.12, 0.08, 0.04] }, { ""id"": ""lamp"", ""type"": ""light"", ""position"": [0, 0.06, 0.03], ""scale"": [0.04, 0.04, 0.04] } ],
  ""behaviors"": [ { ""type"": ""illuminate"", ""targetPart"": ""lamp"", ""parameters"": { ""lumens"": 150, ""beamAngleDeg"": 60, ""tiltDeg"": 50 } },
                   { ""type"": ""alert"", ""targetPart"": ""lamp"", ""parameters"": { ""loudnessDb"": 0, ""lightLumens"": 30, ""flashHz"": 2 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "footIlluminance", addModule: "sunlight", stepModule: "darkness", stepKey: "lux");
            yield return PlanLabFlow("heater", @"{ ""schemaVersion"": 2, ""id"": ""verify-heater"", ""name"": ""背中ヒーター"", ""purpose"": ""寒い場所で座って過ごすときに背中を温める"", ""tags"": [""thermal""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0, 0], ""scale"": [0.25, 0.3, 0.03] }, { ""id"": ""pad"", ""type"": ""heater"", ""position"": [0, 0, 0.02], ""scale"": [0.2, 0.25, 0.01] } ],
  ""behaviors"": [ { ""type"": ""heat"", ""targetPart"": ""pad"", ""parameters"": { ""powerW"": 10 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.SitStill, "timeToTarget", addModule: null, stepModule: "temperature", stepKey: "ambientC");
            yield return PlanLabFlow("lifter", @"{ ""schemaVersion"": 2, ""id"": ""verify-lifter"", ""name"": ""棚上げアシスト"", ""purpose"": ""重い荷物を棚の高さまで持ち上げる"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0, 0], ""scale"": [0.4, 0.2, 0.4] }, { ""id"": ""arm"", ""type"": ""arm"", ""position"": [0, 0.3, 0], ""scale"": [0.05, 0.6, 0.05] } ],
  ""behaviors"": [ { ""type"": ""lift_load"", ""targetPart"": ""arm"", ""parameters"": { ""maxLoadKg"": 10, ""liftHeightM"": 1.2, ""speed"": 0.3 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.LiftTask, "liftTime", addModule: null, stepModule: "shelf", stepKey: "heightM");
            yield return PlanLabFlow("cart", @"{ ""schemaVersion"": 2, ""id"": ""verify-ramp-cart"", ""name"": ""スロープ運搬カート"", ""purpose"": ""荷物を載せて車いす用スロープを上る"", ""tags"": [""carrier""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""container"", ""position"": [0, 0.25, 0], ""scale"": [0.5, 0.25, 0.4] }, { ""id"": ""w1"", ""type"": ""wheel"", ""position"": [0.2, 0.08, 0.2], ""scale"": [0.16, 0.05, 0.16] },
             { ""id"": ""w2"", ""type"": ""wheel"", ""position"": [-0.2, 0.08, 0.2], ""scale"": [0.16, 0.05, 0.16] }, { ""id"": ""m"", ""type"": ""motor"", ""position"": [0, 0.1, 0], ""scale"": [0.08, 0.08, 0.08] } ],
  ""behaviors"": [ { ""type"": ""drive"", ""targetPart"": ""m"", ""parameters"": { ""speedLimit"": 0.8, ""maxSlopeDeg"": 8 } },
                   { ""type"": ""carry_load"", ""targetPart"": ""body"", ""parameters"": { ""capacity"": 10 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.ClimbSlope, "climbedRatio", addModule: null, stepModule: "slope", stepKey: "angleDeg");
            yield return PlanLabFlow("cart4", @"{ ""schemaVersion"": 2, ""id"": ""verify-ramp-cart4"", ""name"": ""4輪のスロープ運搬カート"", ""purpose"": ""荷物を載せて車いす用スロープを上る"", ""tags"": [""carrier""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""container"", ""position"": [0, 0.25, 0], ""scale"": [0.5, 0.25, 0.4] }, { ""id"": ""w1"", ""type"": ""wheel"", ""position"": [0.2, 0.08, 0.15], ""scale"": [0.16, 0.05, 0.16] },
             { ""id"": ""w2"", ""type"": ""wheel"", ""position"": [-0.2, 0.08, 0.15], ""scale"": [0.16, 0.05, 0.16] }, { ""id"": ""w3"", ""type"": ""wheel"", ""position"": [0.2, 0.08, -0.15], ""scale"": [0.16, 0.05, 0.16] },
             { ""id"": ""w4"", ""type"": ""wheel"", ""position"": [-0.2, 0.08, -0.15], ""scale"": [0.16, 0.05, 0.16] }, { ""id"": ""m"", ""type"": ""motor"", ""position"": [0, 0.1, 0], ""scale"": [0.08, 0.08, 0.08] } ],
  ""behaviors"": [ { ""type"": ""drive"", ""targetPart"": ""m"", ""parameters"": { ""speedLimit"": 0.8, ""maxSlopeDeg"": 8 } },
                   { ""type"": ""carry_load"", ""targetPart"": ""body"", ""parameters"": { ""capacity"": 10 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.ClimbSlope, "climbedRatio", addModule: null, stepModule: "slope", stepKey: "angleDeg");
            // 2026-11-27：見本の運搬ロボットにも坂の実験（実機の確認で候補に無かった）
            yield return PlanLabFlow("carrier", Resources.Load<TextAsset>("ImpossibleLabSamples/carrier_robot").text.Replace("\"inv-follow-carrier\"", "\"verify-ramp-carrier\""),
                ExperimentCatalog.ClimbSlope, "climbedRatio", addModule: null, stepModule: "slope", stepKey: "angleDeg");
            // 2026-11-27：確かめる実験（体への負担・雨と寒さ・安全・温度を保つ・取り付けと風・夜道・音・段差）
            yield return CheckFlows();
            yield return EverydayFlows();
            yield return EverydayFlows2();
            yield return EverydayFlows3();
            yield return SampleRequestFlows();
            yield return TrialPlaceFlow();
            yield return FixFlow();
            yield return FixLimitFlow();
            yield return SampleExperimentFlows();
            // 2026-11-27：1日使う（品番の消費電力と電池の容量から、電池の持ちを見る）
            yield return PlanLabFlow("daily", @"{ ""schemaVersion"": 3, ""id"": ""verify-daily-lantern"", ""name"": ""背負うランタン"", ""purpose"": ""夜道で足元を照らし、1日もつ"", ""tags"": [""lighting""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0, 0], ""scale"": [0.12, 0.08, 0.05] },
             { ""id"": ""lamp"", ""type"": ""light"", ""model"": ""led-spot1w"", ""position"": [0, 0.05, 0.02], ""scale"": [0.02, 0.016, 0.02] },
             { ""id"": ""bat"", ""type"": ""battery"", ""model"": ""bat-18650x1"", ""position"": [0, 0, 0], ""scale"": [0.0185, 0.065, 0.0185] } ],
  ""behaviors"": [ { ""type"": ""illuminate"", ""targetPart"": ""lamp"", ""parameters"": { ""lumens"": 100, ""beamAngleDeg"": 60, ""tiltDeg"": 50 } } ],
  ""functionMap"": [ { ""need"": ""足元を照らす"", ""blocks"": [""illuminate""], ""status"": ""simulated"" },
                     { ""need"": ""1日もつ"", ""blocks"": [], ""metrics"": [""batteryHours"", ""chargeDays""], ""status"": ""simulated"" } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.DailyUse, "chargeDays", addModule: null, stepModule: "usage", stepKey: "hoursPerDay");

            // 6週目の完了条件：代表6件（評価セットの AI 設計：防護・照明・温度・検知・持ち上げ・落下）で、設計 → 実験 → 改良 → 再実験 → 比較 → 保存
            int repPassed = 0;
            foreach (var id in new[] { "r03", "r15", "r18", "r22", "r09", "r05" })
            {
                bool ok = false;
                yield return RepresentativeFlow(id, v => ok = v);
                if (ok) repPassed++;
            }
            Check(repPassed == 6, $"representative: {repPassed}/6 completed design -> test -> revise -> retest -> save");
            yield return WornHeadFlow();
            Time.timeScale = 1f;
        }

        /// <summary>
        /// 頭に付ける形（D-60）：AI が設計した、バンドと支柱で頭にかぶる傘（Quest で利用者が作った設計）を実験する。
        /// 本体が人型の頭に載り、流されず、飛ぶ電力を計算しないこと。画面は S05_running_worn・S05_result_worn_face。
        /// </summary>
        IEnumerator WornHeadFlow()
        {
            string path = Path.Combine(Application.dataPath, "_ImpossibleLab/Tests/EditMode/Fixtures/head_worn_umbrella.json");
            var body = new JObject { ["status"] = "ok", ["dna"] = JObject.Parse(File.ReadAllText(path)) };
            _app.SetDesignServiceForVerify(new FixtureDesignService(body.ToString()));
            if (_app.Sm.State == LabState.Saved) _app.ContinueEditing();
            yield return NewInventionDiscarding();
            _app.SetRequestText("頭にかぶる傘");
            float w = 0;
            while (_app.Sm.State == LabState.Drafting && w < 10f) { _app.SubmitRequest(); w += Time.unscaledDeltaTime; yield return null; }
            yield return WaitState(LabState.AwaitingApproval);
            if (_app.Preview == null) { Check(false, "worn: design"); yield break; }
            _app.ApprovePreview();
            yield return WaitState(LabState.Editing);
            Check(HeadForm.Worn(_app.Current.Current), "worn: the umbrella with a band and a pole is the worn form");
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return new WaitForSeconds(1.5f);
            var follow = _app.View != null ? _app.View.Get<FollowHeadBehavior>() : null;
            if (follow != null && _app.InRainLab)
            {
                // 本体の下端が人型の頭のてっぺんにある（浮いていない）
                float bandBottom = _app.View.transform.position.y + follow.ContactY;
                Check(follow.Worn && Mathf.Abs(bandBottom - _app.RainLab.MannequinHeadTop.position.y) < 0.08f,
                    $"worn: the band sits on the head ({bandBottom:0.00} vs {_app.RainLab.MannequinHeadTop.position.y:0.00})");
            }
            yield return Shot("S05_running_worn", rainLab: true, hidePanel: true);
            yield return WaitState(LabState.ReviewingResult, 90f);
            var r = _app.LastResult;
            Log($"RESULT worn rain={r?.IsRain} coverage={r?.CoverageRatio:0.000} drift={r?.DriftM:0.00} energy={r?.EnergyWh} mass={r?.MassKg}");
            if (r != null && r.IsRain) Check(r.DriftM < 1e-4f && !r.EnergyWh.HasValue, "worn: no drift and no flight power");
            yield return Shot("S05_result_worn_face", facePanel: "MainConsole");
        }

        /// <summary>
        /// 動作プログラムの試用：依頼文 → オフラインの見本（自動で開くゴミ箱）→ 起動 → 対象が近づくとフタが開き、離れると3秒後に閉じる。
        /// 対象はカメラの代わりの空の物体（ProgramRunner.TargetOverride）で動かす。
        /// </summary>
        IEnumerator CarryBagFlow()
        {
            string path = Path.Combine(Application.dataPath, "_ImpossibleLab/Tests/EditMode/Fixtures/ai_carry_bag.json");
            if (!File.Exists(path)) { Check(false, "carry bag: fixture exists"); yield break; }
            var prevDesign = _app.Design;
            _app.SetDesignServiceForVerify(new FixtureDesignService(File.ReadAllText(path)));
            if (_app.Sm.State == LabState.Saved) _app.ContinueEditing();
            yield return NewInventionDiscarding();
            _app.SetRequestText("自動で後ろからついてくるキャリーバッグ");
            float w0 = 0;
            while (_app.Sm.State == LabState.Drafting && w0 < 10f) { _app.SubmitRequest(); w0 += Time.unscaledDeltaTime; yield return null; }
            yield return WaitState(LabState.AwaitingApproval);
            _app.ApprovePreview();
            yield return WaitState(LabState.Editing);
            Transform handle = null;
            bool found = _app.View != null && _app.View.Parts.TryGetValue("handle", out handle);
            Check(found && handle.childCount == 4 && handle.GetComponent<Renderer>() == null, "carry bag: thin frame (handle) drawn as 4 bars");
            yield return Shot("S03_device_carry_bag", device: true);
            _app.TurnDisplay(150f); // 斜め後ろから持ち手を見る
            yield return null;
            yield return Shot("S03_device_carry_bag_back", device: true);
            _app.TurnDisplay(-150f);
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return new WaitForSeconds(1.5f);
            float minY = float.MaxValue;
            if (_app.View != null)
                foreach (var r in _app.View.GetComponentsInChildren<Renderer>()) if (r.enabled) minY = Mathf.Min(minY, r.bounds.min.y);
            float floorY = _app.Course != null ? _app.Course.transform.position.y : 0f;
            Check(minY >= floorY - 0.02f, $"carry bag: nothing sinks below the course floor (lowest {minY - floorY:0.000} m)");
            yield return Shot("S04_carry_bag_running", rainLab: true);
            if (_app.View != null)
            {
                var at = _app.View.transform.position;
                yield return Shot("S04_carry_bag_floor", eyeAt: at + new Vector3(0.9f, 0.5f, -0.9f), lookAt: at + Vector3.up * 0.15f);
            }
            yield return WaitState(LabState.ReviewingResult, 90f);
            _app.SetDesignServiceForVerify(prevDesign);
            _app.Save();
            yield return WaitState(LabState.Saved, 20f);
        }

        IEnumerator MotionBinFlow()
        {
            yield return NewInventionDiscarding();
            _app.SetRequestText("近づくと自動で開くゴミ箱が欲しい");
            float w0 = 0;
            while (_app.Sm.State == LabState.Drafting && w0 < 10f) { _app.SubmitRequest(); w0 += Time.unscaledDeltaTime; yield return null; }
            yield return WaitState(LabState.AwaitingApproval);
            Check(_app.Preview != null && _app.Preview.Program != null, "motion: offline design has a motion program");
            yield return Shot("S02_preview_motion_bin");
            yield return Shot("S02_preview_motion_bin_face", facePanel: "MainConsole");
            _app.ApprovePreview();
            yield return WaitState(LabState.Editing);
            // S03：動きの手順（オン・オフ、待つ時間の変更、元に戻す、動かしてみる）
            var gui = FindFirstObjectByType<LabUI>();
            gui.ProgramTab = true;
            yield return null;
            yield return Shot("S03_program_motion_bin");
            yield return Shot("S03_program_face", facePanel: "MainConsole");
            int rev0 = _app.Current.Current.Revision;
            _app.ToggleRule("open_lid");
            yield return null;
            Check(_app.Current.Current.Revision == rev0 + 1 && !_app.Current.Current.Program.Rules[0].Enabled, "motion: rule off is recorded as a revision");
            _app.Undo();
            _app.StepRule("open_lid", "seconds", 2, +1);
            yield return null;
            Check(Mathf.Approximately(_app.Current.Current.Program.Rules[0].Do[2].Seconds, 3.5f) && _app.Current.Current.Revision == rev0 + 1, "motion: wait time steps by 0.5 s as a revision");
            _app.Undo();
            yield return null;
            Check(_app.Current.Current.Revision == rev0 && _app.Current.Current.Program.Rules[0].Enabled, "motion: undo restores the rule");
            _app.PreviewRule("open_lid");
            yield return new WaitForSeconds(1.2f);
            Check(_app.View.Joints["lid"].Value > 80f, $"motion: preview moves the lid ({_app.View.Joints["lid"].Value:0} deg)");
            yield return Shot("S03_program_preview", device: true);
            yield return new WaitForSeconds(4.5f);
            gui.ProgramTab = false;
            var runner = _app.View != null ? _app.View.Get<ProgramRunner>() : null;
            Check(runner != null && _app.View.Joints.ContainsKey("lid"), "motion: lid joint and program runner are built");
            if (runner == null || !_app.View.Joints.ContainsKey("lid")) yield break;
            var target = new GameObject("VerifyTarget").transform;
            runner.TargetOverride = target;
            _app.ToggleDevice(); // 目の前に置かれる（D-115）。対象は、置かれた所を基準に動かす
            var p = _app.View.transform.position;
            target.position = p + new Vector3(0, 0, 2.5f);
            yield return new WaitForSeconds(0.5f);
            Check(_app.View.Joints["lid"].Value < 1f, "motion: lid stays closed while nobody is near");
            target.position = p + new Vector3(0, 0, 0.6f);
            yield return new WaitForSeconds(1.5f);
            float open = _app.View.Joints["lid"].Value;
            Check(open > 80f, $"motion: lid opens when approached ({open:0} deg)");
            Check(_app.Toast != null && _app.Toast.Contains("フタを開ける"), "motion: rule firing is shown as a notice");
            yield return Shot("S03_device_motion_bin_open", device: true);
            target.position = p + new Vector3(0, 0, 2.5f);
            yield return new WaitForSeconds(4.5f);
            float closed = _app.View.Joints["lid"].Value;
            Check(closed < 5f, $"motion: lid closes after the wait ({closed:0} deg)");
            _app.ToggleDevice();

            // 座ったまま試用：人型モデルを「近づける」ボタンで 1m 以内に寄せるとフタが開く（あなた＝対象は遠いまま）
            _app.ToggleDevice();
            target.position = _app.View.transform.position + new Vector3(0, 0, 3.5f);
            Check(_app.TrialHasProgram && Mathf.Abs(_app.TrialPersonDistance - LabApp.TrialPersonMax) < 1e-3f, "seated trial: a person model stands 3 m away");
            yield return new WaitForSeconds(0.5f);
            for (int k = 0; k < 5; k++) _app.StepTrialPerson(-1); // 3.0 → 0.5 m
            yield return new WaitForSeconds(2.5f);
            float openSeated = _app.View.Joints["lid"].Value;
            Check(openSeated > 80f, $"seated trial: lid opens when the person model is moved near ({openSeated:0} deg, {_app.TrialPersonDistance:0.0} m)");
            Check(_app.TrialStatus() != null && _app.TrialStatus().Contains("1m 以内"), $"seated trial: status shows the distance condition ({_app.TrialStatus()})");
            var dv = _app.View.transform.position;
            yield return Shot("S03_seated_trial", eyeAt: dv + new Vector3(1.6f, 0.9f, -1.6f), lookAt: dv + new Vector3(0f, 0.3f, 0f));
            _app.ToggleDevice();
            yield return null; // Destroy はフレームの終わりに反映される
            Check(_app.TrialPersonDistance < 0f && GameObject.Find("TrialPerson") == null, "seated trial: the person model is removed when the trial stops");
            Destroy(target.gameObject);

            // 実験：近づいて離れる（AT-13）
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(_app.EditPlan != null && _app.EditPlan.Scenario == ExperimentCatalog.ApproachDevice, $"motion: first plan is approach_device ({_app.EditPlan?.Scenario})");
            yield return Shot("S04_motion_bin");
            yield return Shot("S04_motion_bin_face", facePanel: "MainConsole");
            // 2026-11-27：実験の画面で期待の値を変える（時間の割合 70% → 75%）と、合格の基準も同じ割合になる
            _app.StepExpect("minRatio", +1);
            yield return null;
            var exPlan = _app.ActivePlan();
            var exCrit = exPlan != null ? PlanEditor.EffectiveCriteria(exPlan, _app.Current.Current).FirstOrDefault(c => c.Metric == "expectationRate") : null;
            var exUi = FindFirstObjectByType<LabUI>();
            exUi.SetEnvPage(1); // 期待の行は環境の欄の2ページ目（近づき方の5行のあと）
            yield return null;
            var exTexts = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text).ToList();
            Check(exPlan?.Expect != null && Mathf.Approximately(exPlan.Expect.MinRatio, 0.75f) && exCrit != null && Mathf.Approximately(exCrit.Value, 0.75f)
                  && exTexts.Contains("期待") && exTexts.Contains("75%"),
                $"motion: expectation edited on the experiment screen (minRatio={exPlan?.Expect?.MinRatio}, criterion={exCrit?.Value})");
            yield return Shot("S04_motion_bin_expect");
            exUi.SetEnvPage(0);
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return new WaitForSeconds(3.2f);
            yield return Shot("S05_running_motion_bin", rainLab: true);
            yield return Shot("S05_running_motion_bin_face", facePanel: "MainConsole");
            yield return WaitState(LabState.ReviewingResult, 90f);
            var res = _app.LastResult;
            Check(res != null && res.Metric("ruleFiredCount") != null && res.Metric("reactionTime") != null && res.Metric("expectationRate") != null,
                $"motion: experiment measured firing, reaction time and expectation ({res?.Criteria})");
            Check(res != null && res.Passed == true, $"motion: experiment passed ({string.Join(" / ", res?.Limits ?? new System.Collections.Generic.List<string>())})");
            Log($"RESULT motion-bin fired={res?.Metric("ruleFiredCount")?.Value} reaction={res?.Metric("reactionTime")?.Value:0.00} expectation={res?.Metric("expectationRate")?.Value:0.00}");
            yield return Shot("S05_result_motion_bin", rainLab: true);
            yield return Shot("S05_result_motion_bin_face", facePanel: "MainConsole");
            _app.Save();
            yield return WaitState(LabState.Saved, 20f); // 次の検証は保存完了の画面から新しい発明を始める
        }

        /// <summary>AI の評価セットの依頼の原文（無ければ null）。</summary>
        static string EvalRequest(string id)
        {
            try
            {
                var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "proxy", "eval", "requests.json"));
                var token = JToken.Parse(File.ReadAllText(path));
                var list = token is JArray a ? a : (JArray)token["requests"];
                return list.OfType<JObject>().FirstOrDefault(o => (string)o["id"] == id)?.Value<string>("request");
            }
            catch (Exception) { return null; }
        }

        /// <summary>画面写真（1600×900 の PNG）の一部を切り出し、幅 720 px までの JPEG にする。y は画像の上から。</summary>
        static byte[] CropJpg(string pngFile, int x, int yTop, int w, int h)
        {
            if (pngFile == null || !File.Exists(pngFile)) return null;
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(pngFile));
            x = Mathf.Clamp(x, 0, src.width - 1); w = Mathf.Min(w, src.width - x);
            int y = Mathf.Clamp(src.height - yTop - h, 0, src.height - 1); h = Mathf.Min(h, src.height - y);
            var crop = new Texture2D(w, h, TextureFormat.RGB24, false);
            crop.SetPixels(src.GetPixels(x, y, w, h));
            crop.Apply();
            Texture2D outTex = crop;
            if (w > 720)
            {
                int ow = 720, oh = Mathf.RoundToInt(h * 720f / w);
                var rt = RenderTexture.GetTemporary(ow, oh);
                Graphics.Blit(crop, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                outTex = new Texture2D(ow, oh, TextureFormat.RGB24, false);
                outTex.ReadPixels(new Rect(0, 0, ow, oh), 0, 0); outTex.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                Destroy(crop);
            }
            var jpg = outTex.EncodeToJPG(84);
            Destroy(outTex); Destroy(src);
            return jpg;
        }

        /// <summary>
        /// 発明ライブラリの見本を書き出す：OutputDir/library/&lt;発明 ID&gt;/ に公開データ（publication.json）・3D（model.glb）・写真（imageN.jpg と images.json）。
        /// PC 側の proxy/tools/load-samples.ts がこれをライブラリに入れる。
        /// </summary>
        // 保存していない発明があると、新しい発明・別の発明を開く前に確認が出る。検証では最初の1回だけ画面を撮り、保存せずに進む
        bool _leaveShot;
        /// <summary>
        /// 雨の実験の人（2026-12-01、白い人型の模型の置き換え）：判定の円筒の中に立ち、頭のてっぺんが円筒の上の端（1.75 m）の近く、
        /// 左手にスマホ・右手に紙袋を持つ。近くから撮る。
        /// </summary>
        IEnumerator HumanInRainCheck()
        {
            var h = _app.RainLab.Human;
            Check(h != null && h.gameObject.activeInHierarchy && h.Mode == LabHuman.Act.HandsBusy, "human: stands in the rain lab, hands busy");
            if (h == null) yield break;
            var an = h.GetComponent<Animator>();
            Transform B(HumanBodyBones b) => an.GetBoneTransform(b);
            var phone = h.transform.Find("PROP_Phone"); var bag = h.transform.Find("PROP_Bag");
            float floorY = _app.RainLab.transform.position.y;
            var head = B(HumanBodyBones.Head).position;
            float top = _app.RainLab.MannequinHeadTop.position.y;
            var basePos = h.transform.position;
            float off = new Vector2(head.x - basePos.x, head.z - basePos.z).magnitude;
            Check(head.y > top - 0.3f && head.y < top && off < 0.22f, $"human: head inside the judgement cylinder (head bone y={head.y - floorY:0.00} off={off:0.00})");
            Check(phone != null && phone.gameObject.activeSelf && Vector3.Distance(phone.position, B(HumanBodyBones.LeftHand).position) < 0.16f,
                $"human: holds the phone in the left hand ({(phone != null ? Vector3.Distance(phone.position, B(HumanBodyBones.LeftHand).position) : -1f):0.00} m)");
            Check(bag != null && bag.gameObject.activeSelf && Vector3.Distance(bag.position, B(HumanBodyBones.RightHand).position) < 0.16f,
                $"human: holds the bag in the right hand ({(bag != null ? Vector3.Distance(bag.position, B(HumanBodyBones.RightHand).position) : -1f):0.00} m)");
            var eye = basePos + h.transform.forward * 2.2f + Vector3.up * 1.55f - h.transform.right * 0.6f;
            yield return Shot("S05_running_human", eyeAt: eye, lookAt: basePos + Vector3.up * 1.25f);
            var eyeHigh = basePos + h.transform.forward * 2.6f + Vector3.up * 2.4f;
            yield return Shot("S05_running_human_device", eyeAt: eyeHigh, lookAt: basePos + Vector3.up * 1.7f);
        }

        IEnumerator NewInventionDiscarding()
        {
            _app.NewInvention();
            yield return AnswerLeave();
        }

        IEnumerator LoadDiscarding(string id)
        {
            _app.LoadFromGallery(id);
            yield return AnswerLeave();
        }

        IEnumerator AnswerLeave()
        {
            if (_app.LeavePrompt == null) yield break;
            if (!_leaveShot)
            {
                _leaveShot = true;
                var before = _app.Sm.State;
                yield return null; yield return null;
                Check(_app.Sm.State == before && _app.Current != null, "leave: an unsaved invention is kept until the user answers");
                yield return Shot("S03_leave_confirm_face", facePanel: "MainConsole");
            }
            _app.LeaveDiscardAndGo();
        }

        /// <summary>見本の一覧の写真：アプリの公開と同じ撮り方（真ん中の試作品・同じ向き・同じ地の色）。撮れなければ研究室の画面の切り抜き。</summary>
        byte[] StagePhoto(InventionDna dna)
        {
            byte[] jpg = null;
            try { jpg = _app.CaptureProduct?.Invoke(dna); } catch (Exception e) { Log("stage photo: " + e.Message); }
            Check(jpg != null, $"sample-{dna?.Id}: stage photo is the product shot used by publishing");
            return jpg ?? CropJpg(_lastShot, 300, 60, 1000, 700);
        }

        void WriteSample(SavedInvention inv, (string kind, string caption, int revision, byte[] jpg)[] images)
        {
            var pub = PublicationBuilder.Build(inv, new PublishOptions { Anonymous = true, AgreedAt = LabClock.NowIso() });
            var glb = ProductExport.Export(inv.Current, _app.Assets);
            string dir = Path.Combine(OutputDir, "library", inv.Current.Id);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "publication.json"), pub.ToString(), new UTF8Encoding(false));
            if (glb.Glb != null) File.WriteAllBytes(Path.Combine(dir, "model.glb"), glb.Glb);
            var meta = new JArray();
            foreach (var im in images.Where(i => i.jpg != null))
            {
                string file = $"image{meta.Count}.jpg";
                File.WriteAllBytes(Path.Combine(dir, file), im.jpg);
                meta.Add(new JObject { ["file"] = file, ["kind"] = im.kind, ["caption"] = im.caption, ["revision"] = im.revision });
            }
            File.WriteAllText(Path.Combine(dir, "images.json"), meta.ToString(), new UTF8Encoding(false));
            var invj = pub["invention"];
            Log($"SAMPLE {inv.Current.Id} rev={invj["revision"]} experiments={((JArray)invj["experiments"]).Count} revisions={((JArray)invj["revisions"]).Count} images={meta.Count} glb={glb.Glb?.Length ?? 0}");
            Check(glb.Glb != null && meta.Count == images.Length && !string.IsNullOrEmpty((string)invj["request"]) && ((JArray)invj["experiments"]).Count > 0,
                $"sample-{inv.Current.Id}: publication, 3D and {meta.Count} photo(s) written");
        }

        /// <summary>
        /// 公開用の 3D（GLB）を書き出し、形が正しいこと・部品がすべてノードにあること・大きさの目安に収まることを確かめる。
        /// 書き出したファイルは OutputDir/glb/ に残す（ブラウザ・Blender で開いて見た目を確かめる）。
        /// </summary>
        void ExportGlb(string name, InventionDna dna)
        {
            var r = ProductExport.Export(dna, _app.Assets);
            var s = r.Glb != null ? GlbWriter.Inspect(r.Glb, out var err) : null;
            if (s == null) { Check(false, $"glb-{name}: readable ({r.Warnings.FirstOrDefault()})"); return; }
            string dir = Path.Combine(OutputDir, "glb");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".glb"), r.Glb);
            var missing = dna.Parts.Where(p => !s.NodeNames.Contains(p.Id)).Select(p => p.Id).ToList();
            Log($"GLB {name} bytes={r.Glb.Length} parts={r.Parts} placed={r.Instances} meshes={s.Meshes} prims={r.Primitives} verts={r.Vertices} tris={r.Triangles} mats={r.Materials} compact={r.Compact} warnings={r.Warnings.Count}");
            Check(missing.Count == 0 && r.Warnings.Count == 0 && r.Triangles > 0, $"glb-{name}: every part is a node ({string.Join(",", missing)}{r.Warnings.FirstOrDefault()})");
            int glbLimit = r.Compact ? ProductExport.CompactTargetBytes : ProductExport.TargetBytes;
            Check(r.Glb.Length <= glbLimit, $"glb-{name}: {r.Glb.Length / 1024} KB <= {glbLimit / 1024} KB");
        }

        /// <summary>見比べ用：記録した AI の応答を1件ずつ設計させ、製品の説明のページと試作品を撮る（通しの検証はしない）。</summary>
        IEnumerator Showcase(string dir)
        {
            yield return new WaitForSeconds(1f);
            var ui = FindFirstObjectByType<LabUI>();
            foreach (var path in Directory.GetFiles(dir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                _app.SetDesignServiceForVerify(new FixtureDesignService(File.ReadAllText(path)));
                if (_app.Sm.State == LabState.Saved) _app.ContinueEditing();
                yield return NewInventionDiscarding();
                _app.SetRequestText("見比べ " + id);
                float w = 0;
                while (_app.Sm.State == LabState.Drafting && w < 10f) { _app.SubmitRequest(); w += Time.unscaledDeltaTime; yield return null; }
                yield return WaitState(LabState.AwaitingApproval);
                if (_app.Preview == null) { Check(false, $"showcase-{id}: design ({_app.LastOutcome?.Message})"); continue; }
                Log($"SHOWCASE {id} {_app.LastOutcome?.Message}");
                yield return Shot($"{id}_explain", facePanel: "MainConsole");
                if (ui != null && _app.Preview.Parts.Count > 1) { ui.SelectExplainPart(1); yield return null; yield return Shot($"{id}_explain_part2", facePanel: "MainConsole"); }
                _app.ApprovePreview();
                yield return WaitState(LabState.Editing);
                yield return Shot($"{id}_product", device: true, productView: true);
                yield return Shot($"{id}_device", device: true);
            }
        }

        /// <summary>
        /// 代表1件：記録した AI 設計 → 承認 → S04（AI 案の1つ目）→ 実験 → 改善案の依頼文で改良（オフライン改良ルール）→ 再実験
        /// → 前の版と比較（判定に使った計測項目が良くなる。合格済みなら悪くならない）→ 保存して読み直す。
        /// </summary>
        IEnumerator RepresentativeFlow(string id, System.Action<bool> done)
        {
            string path = Path.Combine(Application.dataPath, $"_ImpossibleLab/Tests/EditMode/Fixtures/representative/ai_{id}.json");
            if (!File.Exists(path)) { Check(false, $"rep-{id}: fixture exists"); done(false); yield break; }
            _app.SetDesignServiceForVerify(new FixtureDesignService(File.ReadAllText(path)));
            if (_app.Sm.State == LabState.Saved) _app.ContinueEditing();
            yield return NewInventionDiscarding();
            // 見本として公開するので、AI の評価で実際に使った依頼の原文を入れる（proxy/eval/requests.json）
            _app.SetRequestText(EvalRequest(id) ?? "代表 " + id);
            float w = 0;
            while (_app.Sm.State == LabState.Drafting && w < 10f) { _app.SubmitRequest(); w += Time.unscaledDeltaTime; yield return null; }
            yield return WaitState(LabState.AwaitingApproval);
            if (_app.Preview == null) { Check(false, $"rep-{id}: design"); done(false); yield break; }
            yield return Shot($"S02_explain_rep_{id}_face", facePanel: "MainConsole");
            // 見本は元の ID で書き出す。前の流れで同じ設計を保存していると、組み立てで ID に -2 が付き、サイトの見本が重なる
            string sampleId = _app.Preview.Id;
            if (_app.Repo.Exists(sampleId)) _app.Repo.Delete(sampleId);
            // ごみ箱の ID も使い直さない決まり（2026-12-03）なので、検証の中で作った前の保存は、ごみ箱からも消す（検証専用のフォルダの中だけ）
            string trash = Path.Combine(_app.Repo.DirectoryPath, "trash");
            if (Directory.Exists(trash)) foreach (var f in Directory.GetFiles(trash, sampleId + ".*.json")) File.Delete(f);
            _app.ApprovePreview();
            yield return WaitState(LabState.Editing);
            var dna = _app.Current.Current;
            Check(dna.Id == sampleId, $"rep-{id}: keeps the sample id {sampleId} ({dna.Id})");
            ExportGlb("rep_" + id, dna);
            yield return Shot($"S03_device_rep_{id}", device: true);
            yield return Shot($"S03_product_rep_{id}", device: true, productView: true);
            _app.TestConfig.Mode = LabModes.Reality;
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(_app.SelectedPlan != null && _app.SelectedPlan.FromAi, $"rep-{id}: AI plan selected ({_app.SelectedPlan?.Title})");
            string planTitle = _app.SelectedPlan?.Title;
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return WaitState(LabState.ReviewingResult, 90f);
            var r1 = _app.LastResult;
            var checks1 = ResultCriteria.Evaluate(r1);
            // 依頼文がある計測項目のうち、未達のものを優先
            var target = checks1.Where(c => c.Measured).OrderBy(c => c.Passed ? 1 : 0).FirstOrDefault(c => OfflineRevisionRules.RequestForMetric(dna, c.Metric) != null);
            string req = target != null ? OfflineRevisionRules.RequestForMetric(dna, target.Metric) : null;
            req = req ?? OfflineRevisionRules.SuggestedRequestsFor(dna).First();
            yield return Shot($"S05_rep_{id}_rev1", rainLab: true);
            // サイトの見本の写真：改良前の実験（パネルを隠す）と、結果の画面（パネルを正面から）
            yield return Shot($"S05_rep_{id}_rev1_photo", rainLab: true, hidePanel: true);
            string rev1Shot = _lastShot;
            yield return Shot($"S05_rep_{id}_rev1_face", facePanel: "MainConsole");
            string rev1ResultShot = _lastShot;
            _app.ImproveAndRetest();
            yield return WaitState(LabState.Editing);
            _app.PickRevision(req);
            _app.RequestRevision();
            float tr = 0; while (_app.PendingRevision == null && _app.RevisionBusy && tr < 5f) { tr += Time.unscaledDeltaTime; yield return null; }
            tr = 0; while (_app.PendingRevision == null && tr < 2f) { tr += Time.unscaledDeltaTime; yield return null; }
            bool revised = _app.PendingRevision != null && _app.PendingRevision.Success;
            Check(revised, $"rep-{id}: revision proposal for 「{req}」 ({_app.RevisionMessage})");
            if (!revised) { done(false); yield break; }
            _app.ApproveRevision();
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(_app.SelectedPlan?.Title == planTitle, $"rep-{id}: same plan after revision ({_app.SelectedPlan?.Title})");
            tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return WaitState(LabState.ReviewingResult, 90f);
            var r2 = _app.LastResult;
            Check(_app.BaselineResult == r1, $"rep-{id}: compared with Rev.{r1?.Revision}");
            bool better = false;
            string change = "-";
            if (target != null && r1 != null && r2 != null && r1.Metric(target.Metric) != null && r2.Metric(target.Metric) != null)
            {
                var info = ExperimentCatalog.Metric(target.Metric);
                float a = r1.Metric(target.Metric).Value, b = r2.Metric(target.Metric).Value;
                bool improved = info.LowerIsBetter ? b < a - 1e-4f : b > a + 1e-4f;
                bool worse = info.LowerIsBetter ? b > a + 1e-4f : b < a - 1e-4f;
                better = target.Passed ? !worse : improved;
                change = $"{info.LabelJa} {a:0.###} -> {b:0.###}";
            }
            Check(better, $"rep-{id}: {change} after 「{req}」");
            Log($"RESULT rep-{id} plan={planTitle} rev1 passed={r1?.Passed} rev2 passed={r2?.Passed} | {change} | request={req}");
            yield return Shot($"S05_rep_{id}_rev2", rainLab: true);
            yield return Shot($"S05_rep_{id}_photo", rainLab: true, hidePanel: true);
            string experimentShot = _lastShot;
            _app.Save();
            yield return WaitState(LabState.Saved, 20f);
            var saved = _app.Repo.Load(dna.Id, out var err);
            bool savedOk = saved != null && saved.Experiments.Count(e => e.IsScenarioLab) >= 2 && saved.Current.Revision == r2?.Revision;
            Check(savedOk, $"rep-{id}: saved Rev.{saved?.Current.Revision} with {saved?.Experiments.Count} experiments {err}");
            var note = saved?.NoteFor(saved.Current.Revision);
            Check(saved != null && saved.RequestText == (EvalRequest(id) ?? "代表 " + id) && saved.DesignSource == "ai" && note != null && note.Request == req && note.Changes.Count > 0,
                $"rep-{id}: saved the design request and the revision request");
            if (saved != null)
            {
                yield return Shot($"S06_product_final_rep_{id}", device: true, productView: true);
                int rev = saved.Current.Revision;
                WriteSample(saved, new[]
                {
                    ("stage", $"IMPOSSIBLE LAB で組み立てた Rev.{rev} の試作品", rev, StagePhoto(saved.Current)),
                    ("experiment", $"Rev.{r1.Revision} の実験。{planTitle}", r1.Revision, CropJpg(rev1Shot, 300, 120, 1000, 560)),
                    ("experiment", $"Rev.{rev} の実験。依頼：{req}", rev, CropJpg(experimentShot, 300, 120, 1000, 560)),
                    ("result", $"Rev.{r1.Revision} の結果", r1.Revision, CropJpg(rev1ResultShot, 40, 80, 1060, 670)),
                });
            }
            _app.ContinueEditing();
            yield return WaitState(LabState.Editing);
            done(revised && better && savedOk);
        }

        /// <summary>
        /// 組み立て式の実験の通し：保存した発明を読み込み → S04 で標準の計画が選ばれる → 条件の追加・値の変更 → 実行 → 結果（ScenarioLab）
        /// → REALITY で比較 → 保存して読み直す（計画も復元される）。
        /// </summary>
        /// <summary>確かめる実験（2026-11-27）を、見本と検証用の発明で 1 つずつ通す（候補に出る・値を変える・実験・結果・REALITY・保存）。</summary>
        IEnumerator CheckFlows()
        {
            string Sample(string file, string id) => Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text.Replace(JsonId(file), $"\"{id}\"");
            yield return PlanLabFlow("wear", @"{ ""schemaVersion"": 3, ""id"": ""verify-head-visor"", ""name"": ""ひさし付きヘッドライト"", ""purpose"": ""頭に付けて前を照らす"", ""tags"": [""lighting""], ""mount"": ""head"",
  ""parts"": [ { ""id"": ""band"", ""type"": ""strap"", ""position"": [0, -0.06, 0], ""scale"": [0.19, 0.03, 0.22], ""shape"": ""ring"" },
             { ""id"": ""lamp"", ""type"": ""light"", ""position"": [0, -0.06, 0.115], ""scale"": [0.05, 0.03, 0.03] },
             { ""id"": ""cell"", ""type"": ""battery"", ""position"": [0, -0.06, -0.12], ""scale"": [0.06, 0.03, 0.02] } ],
  ""behaviors"": [ { ""type"": ""illuminate"", ""targetPart"": ""lamp"", ""parameters"": { ""lumens"": 150, ""beamAngleDeg"": 60, ""tiltDeg"": 30 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.WearWalk, "neckMomentNm", addModule: null, stepModule: null, stepKey: null);
            yield return PlanLabFlow("weather", @"{ ""schemaVersion"": 3, ""id"": ""verify-back-lamp"", ""name"": ""背中の見守りランプ"", ""purpose"": ""夜道で後ろから見えるように光る"", ""tags"": [""lighting""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""pack"", ""type"": ""body"", ""position"": [0, 0, -0.05], ""scale"": [0.25, 0.3, 0.1] },
             { ""id"": ""lamp"", ""type"": ""light"", ""position"": [0, 0.1, -0.11], ""scale"": [0.06, 0.06, 0.02] },
             { ""id"": ""cell"", ""type"": ""battery"", ""position"": [0, -0.05, -0.05], ""scale"": [0.1, 0.05, 0.05] },
             { ""id"": ""ref"", ""type"": ""reflector"", ""position"": [0, -0.1, -0.1005], ""scale"": [0.2, 0.04, 0.003] } ],
  ""behaviors"": [ { ""type"": ""alert"", ""targetPart"": ""lamp"", ""parameters"": { ""loudnessDb"": 0, ""lightLumens"": 30, ""flashHz"": 2 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.OutdoorWeather, "wetPartCount", addModule: null, stepModule: "outdoor", stepKey: "puddleM");
            yield return PlanLabFlow("night", @"{ ""schemaVersion"": 3, ""id"": ""verify-back-lamp2"", ""name"": ""背中の見守りランプ（夜道）"", ""purpose"": ""夜道で後ろから見えるように光る"", ""tags"": [""lighting""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""pack"", ""type"": ""body"", ""position"": [0, 0, -0.05], ""scale"": [0.25, 0.3, 0.1] },
             { ""id"": ""ref"", ""type"": ""reflector"", ""position"": [0, -0.1, -0.1005], ""scale"": [0.2, 0.04, 0.003] } ],
  ""behaviors"": [ ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.NightRoad, "visibleMarginM", addModule: null, stepModule: "car", stepKey: "speedKmh");
            // 靴の部品（2026-12-25）：両足にはく靴（歩くと靴が足に付いていく）と、片足だけの靴
            yield return PlanLabFlow("shoes", @"{ ""schemaVersion"": 3, ""id"": ""verify-light-shoes"", ""name"": ""足元を照らすスニーカー"", ""purpose"": ""夜道で足元を照らし、車からも見えるようにする"", ""tags"": [""lighting""], ""mount"": ""foot"",
  ""parts"": [ { ""id"": ""left"", ""type"": ""shoe"", ""model"": ""shoe-sneaker"", ""position"": [-0.09, 0.055, 0], ""scale"": [0.1, 0.11, 0.285] },
             { ""id"": ""right"", ""type"": ""shoe"", ""model"": ""shoe-sneaker"", ""position"": [0.09, 0.055, 0], ""scale"": [0.1, 0.11, 0.285] },
             { ""id"": ""lamp_l"", ""type"": ""light"", ""position"": [-0.09, 0.05, 0.15], ""scale"": [0.03, 0.02, 0.02] },
             { ""id"": ""lamp_r"", ""type"": ""light"", ""position"": [0.09, 0.05, 0.15], ""scale"": [0.03, 0.02, 0.02] },
             { ""id"": ""ref_l"", ""type"": ""reflector"", ""position"": [-0.09, 0.07, -0.143], ""scale"": [0.04, 0.02, 0.003] },
             { ""id"": ""ref_r"", ""type"": ""reflector"", ""position"": [0.09, 0.07, -0.143], ""scale"": [0.04, 0.02, 0.003] } ],
  ""behaviors"": [ { ""type"": ""illuminate"", ""targetPart"": ""lamp_l"", ""parameters"": { ""lumens"": 60, ""beamAngleDeg"": 70, ""tiltDeg"": 10 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.NightRoad, "visibleMarginM", addModule: null, stepModule: "car", stepKey: "speedKmh",
                motionAt: new[] { 1.2f, 1.6f, 2.0f }, eye: new Vector3(1.5f, 0.75f, -1.3f), look: new Vector3(0f, 0.3f, 0f));
            yield return PlanLabFlow("boot", @"{ ""schemaVersion"": 3, ""id"": ""verify-one-boot"", ""name"": ""片足の長ぐつ"", ""purpose"": ""ぬかるみで片足を守る"", ""tags"": [""protection""], ""mount"": ""foot"",
  ""parts"": [ { ""id"": ""boot"", ""type"": ""shoe"", ""model"": ""shoe-boots"", ""position"": [0, 0.15, 0], ""scale"": [0.105, 0.3, 0.29] } ],
  ""behaviors"": [ ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.WearWalk, "mountLoadRatio", addModule: null, stepModule: null, stepKey: null,
                motionAt: new[] { 1.2f, 2.0f }, eye: new Vector3(1.5f, 0.75f, -1.3f), look: new Vector3(0f, 0.3f, 0f));
            yield return PlanLabFlow("safety", Sample("auto_bin", "verify-safety-bin"), ExperimentCatalog.SafetyCheck, "pinchForceN", addModule: null, stepModule: null, stepKey: null);
            yield return PlanLabFlow("keep", @"{ ""schemaVersion"": 3, ""id"": ""verify-lunch-box"", ""name"": ""保温ランチボックス"", ""purpose"": ""お昼まで温かいまま運ぶ"", ""tags"": [""daily""], ""mount"": ""hand"",
  ""parts"": [ { ""id"": ""box"", ""type"": ""container"", ""position"": [0, 0, 0], ""scale"": [0.2, 0.1, 0.15] },
             { ""id"": ""wrap"", ""type"": ""insulation"", ""position"": [0, 0.06, 0], ""scale"": [0.2, 0.02, 0.15] },
             { ""id"": ""seal"", ""type"": ""gasket"", ""position"": [0, 0.051, 0], ""scale"": [0.2, 0.003, 0.15] },
             { ""id"": ""grip"", ""type"": ""handle"", ""position"": [0, 0.085, 0], ""scale"": [0.1, 0.03, 0.02] } ],
  ""behaviors"": [ ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.KeepTemp, "keepRatio", addModule: null, stepModule: "keep", stepKey: "hours");
            yield return PlanLabFlow("strength", @"{ ""schemaVersion"": 3, ""id"": ""verify-magnet-sign"", ""name"": ""磁石で付ける案内板"", ""purpose"": ""金属の柱に付けて道を案内する"", ""tags"": [""daily""], ""mount"": ""fixed"",
  ""parts"": [ { ""id"": ""board"", ""type"": ""panel"", ""position"": [0, 0, 0], ""scale"": [0.3, 0.4, 0.01] },
             { ""id"": ""mag1"", ""type"": ""magnet"", ""position"": [0.1, 0.15, -0.01], ""scale"": [0.03, 0.03, 0.01] },
             { ""id"": ""mag2"", ""type"": ""magnet"", ""position"": [-0.1, 0.15, -0.01], ""scale"": [0.03, 0.03, 0.01] } ],
  ""behaviors"": [ ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.StrengthCheck, "holdRatio", addModule: null, stepModule: "wind", stepKey: "speed");
            yield return PlanLabFlow("noise", @"{ ""schemaVersion"": 3, ""id"": ""verify-desk-fan"", ""name"": ""首振り卓上ファン"", ""purpose"": ""机の上で風を送る"", ""tags"": [""thermal""], ""mount"": ""fixed"",
  ""parts"": [ { ""id"": ""base"", ""type"": ""body"", ""position"": [0, 0, 0], ""scale"": [0.15, 0.05, 0.15] },
             { ""id"": ""fan"", ""type"": ""fan"", ""shape"": ""cylinder"", ""position"": [0, 0.1, 0], ""scale"": [0.12, 0.15, 0.12] } ],
  ""behaviors"": [ ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.NoiseCheck, "operatingNoiseDb", addModule: null, stepModule: "noise", stepKey: "ambientDb");
            yield return PlanLabFlow("step", Sample("carrier_robot", "verify-step-carrier"), ExperimentCatalog.StepOver, "stepCleared", addModule: null, stepModule: "step", stepKey: "heightM");
        }

        /// <summary>機能 第1弾の追加（2026-12-01、D-66）：水を出す・風を送る・画面に出す・スマホに知らせる・道案内を、標準の候補で通す（環境の見た目・結果・保存）。</summary>
        IEnumerator EverydayFlows()
        {
            yield return PlanLabFlow("spray", @"{ ""schemaVersion"": 3, ""id"": ""verify-garden-sprinkler"", ""name"": ""花壇の水まき機"", ""purpose"": ""花壇に水をまく"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""tank"", ""type"": ""tank"", ""position"": [0, 0.11, -0.05], ""scale"": [0.12, 0.22, 0.12] },
             { ""id"": ""pump"", ""type"": ""pump"", ""shape"": ""box"", ""position"": [0, 0.03, 0.06], ""scale"": [0.04, 0.035, 0.09] },
             { ""id"": ""noz"", ""type"": ""nozzle"", ""position"": [0, 0.07, 0.11], ""scale"": [0.02, 0.025, 0.02] } ],
  ""behaviors"": [ { ""type"": ""spray_water"", ""targetPart"": ""noz"", ""parameters"": { ""flowLpm"": 2, ""pressureKPa"": 150, ""sprayDeg"": 30, ""aimDeg"": 20 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "gardenCoverRatio", addModule: null, stepModule: "garden", stepKey: "distanceM",
                motionAt: new[] { 2.5f, 6f }, eye: new Vector3(1.6f, 1.3f, -1.4f), look: new Vector3(0.3f, 0.2f, 1.6f));
            yield return PlanLabFlow("breeze", @"{ ""schemaVersion"": 3, ""id"": ""verify-desk-breeze"", ""name"": ""卓上の送風機"", ""purpose"": ""机から人に風を当てる"", ""tags"": [""thermal""], ""mount"": ""fixed"",
  ""parts"": [ { ""id"": ""base"", ""type"": ""body"", ""position"": [0, 0.025, 0], ""scale"": [0.15, 0.05, 0.15] },
             { ""id"": ""fan"", ""type"": ""fan"", ""model"": ""fan-120"", ""position"": [0, 0.13, 0], ""scale"": [0.12, 0.12, 0.04] } ],
  ""behaviors"": [ { ""type"": ""blow_air"", ""targetPart"": ""fan"", ""parameters"": { ""airSpeed"": 2.7 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "breezeAtTargetMs", addModule: null, stepModule: "breeze", stepKey: "distanceM",
                motionAt: new[] { 2.5f, 6f }, eye: new Vector3(-1.3f, 0.9f, -0.8f), look: new Vector3(-0.1f, 0.5f, 1.0f));
            yield return PlanLabFlow("screen", @"{ ""schemaVersion"": 3, ""id"": ""verify-door-sign"", ""name"": ""玄関の案内画面"", ""purpose"": ""玄関で来た人に文字で案内する"", ""tags"": [""daily""], ""mount"": ""fixed"",
  ""parts"": [ { ""id"": ""case"", ""type"": ""body"", ""position"": [0, 1.4, 0], ""scale"": [0.2, 0.14, 0.03] },
             { ""id"": ""disp"", ""type"": ""display"", ""position"": [0, 1.4, 0.016], ""scale"": [0.17, 0.11, 0.006] } ],
  ""behaviors"": [ { ""type"": ""show_display"", ""targetPart"": ""disp"", ""parameters"": { ""charHeightMm"": 30, ""brightnessNits"": 600 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "readMarginM", addModule: null, stepModule: "viewer", stepKey: "distanceM");
            yield return PlanLabFlow("phone", @"{ ""schemaVersion"": 3, ""id"": ""verify-mail-notifier"", ""name"": ""郵便受けの知らせ"", ""purpose"": ""郵便が届いたらスマホに知らせる"", ""tags"": [""daily""], ""mount"": ""fixed"",
  ""parts"": [ { ""id"": ""case"", ""type"": ""body"", ""position"": [0, 1.0, 0], ""scale"": [0.08, 0.05, 0.03] },
             { ""id"": ""rf"", ""type"": ""radio"", ""position"": [0, 1.0, 0.017], ""scale"": [0.018, 0.003, 0.025] },
             { ""id"": ""cell"", ""type"": ""battery"", ""position"": [0, 0.97, 0], ""scale"": [0.05, 0.015, 0.02] } ],
  ""behaviors"": [ { ""type"": ""notify_phone"", ""targetPart"": ""rf"", ""parameters"": { ""txPowerDbm"": 0, ""sendPerHour"": 2 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "phoneMarginDb", addModule: null, stepModule: "phone", stepKey: "walls");
            yield return PlanLabFlow("guide", @"{ ""schemaVersion"": 3, ""id"": ""verify-guide-band"", ""name"": ""振動で道案内するバンド"", ""purpose"": ""曲がり角を振動で知らせる"", ""tags"": [""daily""], ""mount"": ""wrist"",
  ""parts"": [ { ""id"": ""band"", ""type"": ""strap"", ""position"": [0, 0, 0], ""scale"": [0.07, 0.02, 0.07], ""shape"": ""ring"" },
             { ""id"": ""case"", ""type"": ""body"", ""position"": [0, 0.018, 0], ""scale"": [0.04, 0.012, 0.035] },
             { ""id"": ""vib"", ""type"": ""vibrator"", ""position"": [0, 0.018, 0], ""scale"": [0.01, 0.003, 0.01] },
             { ""id"": ""rf"", ""type"": ""radio"", ""position"": [0.01, 0.018, 0], ""scale"": [0.018, 0.003, 0.025] } ],
  ""behaviors"": [ { ""type"": ""navigate"", ""targetPart"": ""vib"", ""parameters"": { ""vibrationG"": 1, ""noticeM"": 10 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.GuidedWalk, "turnRate", addModule: null, stepModule: "route", stepKey: "turns");
        }

        /// <summary>
        /// 機能 第2弾（2026-12-01）：吸い込む・拭く・空気をきれいにする・加湿・決まった量を出す（その場に立つ ＋ 床・部屋・出す回数）、
        /// もむ（座って過ごす）、体を支える（安全を確かめる）。標準の候補で実験し、結果に計測が出ることを見る。
        /// </summary>
        IEnumerator EverydayFlows2()
        {
            yield return PlanLabFlow("vacuum", @"{ ""schemaVersion"": 3, ""id"": ""verify-floor-vacuum"", ""name"": ""床のゴミを吸う掃除機"", ""purpose"": ""床のゴミを吸い込む"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""body"", ""type"": ""body"", ""position"": [0, 0.08, 0], ""scale"": [0.3, 0.08, 0.3] },
             { ""id"": ""inlet"", ""type"": ""suction_inlet"", ""model"": ""inlet-robot"", ""position"": [0, 0.015, 0.16], ""scale"": [0.17, 0.03, 0.05] },
             { ""id"": ""brush"", ""type"": ""brush"", ""model"": ""brs-rotary"", ""position"": [0, 0.025, 0.08], ""scale"": [0.2, 0.05, 0.05] },
             { ""id"": ""fan"", ""type"": ""fan"", ""model"": ""fan-80"", ""position"": [0, 0.08, -0.05], ""scale"": [0.08, 0.025, 0.08] } ],
  ""behaviors"": [ { ""type"": ""vacuum"", ""targetPart"": ""inlet"", ""parameters"": { ""airflowM3h"": 40, ""sweepSpeed"": 0.3 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "pickedRatio", addModule: null, stepModule: "floor", stepKey: "minutes",
                motionAt: new[] { 2f, 5f, 8.5f }, eye: new Vector3(1.6f, 1.5f, -1.2f), look: new Vector3(0f, 0f, 0.3f));
            yield return PlanLabFlow("scrub", @"{ ""schemaVersion"": 3, ""id"": ""verify-floor-mop"", ""name"": ""床を拭くモップ"", ""purpose"": ""床の汚れを拭き取る"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""mop"", ""type"": ""wiper"", ""model"": ""wip-mop"", ""position"": [0, 0.015, 0], ""scale"": [0.3, 0.03, 0.12] },
             { ""id"": ""pole"", ""type"": ""telescopic"", ""position"": [0, 0.55, -0.02], ""scale"": [0.025, 1.0, 0.025] } ],
  ""behaviors"": [ { ""type"": ""scrub"", ""targetPart"": ""mop"", ""parameters"": { ""pressN"": 10, ""sweepSpeed"": 0.3 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "stainLeft", addModule: null, stepModule: "floor", stepKey: "stainLevel",
                motionAt: new[] { 3f, 8.5f }, eye: new Vector3(1.6f, 1.5f, -1.2f), look: new Vector3(0f, 0f, 0.3f));
            yield return PlanLabFlow("purify", @"{ ""schemaVersion"": 3, ""id"": ""verify-air-purifier"", ""name"": ""部屋の空気清浄機"", ""purpose"": ""部屋の空気のほこりを取る"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""case"", ""type"": ""body"", ""position"": [0, 0.25, 0], ""scale"": [0.3, 0.5, 0.2] },
             { ""id"": ""flt"", ""type"": ""filter"", ""model"": ""flt-hepa"", ""position"": [0, 0.25, 0.12], ""scale"": [0.25, 0.25, 0.04] },
             { ""id"": ""fan"", ""type"": ""fan"", ""model"": ""fan-120"", ""position"": [0, 0.45, 0], ""scale"": [0.12, 0.04, 0.12] } ],
  ""behaviors"": [ { ""type"": ""purify_air"", ""targetPart"": ""flt"", ""parameters"": { ""airflowM3h"": 110 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "airChangesH", addModule: null, stepModule: "room", stepKey: "areaM2",
                motionAt: new[] { 1.5f, 6f }, eye: new Vector3(-1.4f, 1.7f, -1.6f), look: new Vector3(-0.2f, 0.9f, 1.4f));
            yield return PlanLabFlow("humidify", @"{ ""schemaVersion"": 3, ""id"": ""verify-humidifier"", ""name"": ""卓上の加湿器"", ""purpose"": ""部屋を加湿する"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""tank"", ""type"": ""tank"", ""position"": [0, 0.1, 0], ""scale"": [0.16, 0.2, 0.16] },
             { ""id"": ""mist"", ""type"": ""atomizer"", ""model"": ""mist-unit"", ""position"": [0, 0.23, 0], ""scale"": [0.08, 0.06, 0.08] } ],
  ""behaviors"": [ { ""type"": ""humidify"", ""targetPart"": ""mist"", ""parameters"": { ""mistMlH"": 300 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "humidityPct", addModule: null, stepModule: "room", stepKey: "startRH",
                motionAt: new[] { 3f }, eye: new Vector3(0.7f, 0.8f, -0.9f), look: new Vector3(0f, 0.4f, 0f));
            yield return PlanLabFlow("dispense", @"{ ""schemaVersion"": 3, ""id"": ""verify-pet-feeder"", ""name"": ""決まった量のえさやり機"", ""purpose"": ""決まった量のえさを出す"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""dsp"", ""type"": ""dispenser"", ""model"": ""dsp-auger"", ""position"": [0, 0.05, 0], ""scale"": [0.08, 0.1, 0.18] },
             { ""id"": ""hop"", ""type"": ""hopper"", ""model"": ""hop-3l"", ""position"": [0, 0.2, -0.02], ""scale"": [0.18, 0.2, 0.18] } ],
  ""behaviors"": [ { ""type"": ""dispense"", ""targetPart"": ""dsp"", ""parameters"": { ""portionG"": 20, ""timesPerDay"": 2 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "doseCvPct", addModule: null, stepModule: "dispense", stepKey: "count",
                motionAt: new[] { 0.75f, 8.5f }, eye: new Vector3(-0.6f, 0.5f, -0.5f), look: new Vector3(0f, 0.08f, 0.1f));
            yield return PlanLabFlow("massage", @"{ ""schemaVersion"": 3, ""id"": ""verify-shoulder-massager"", ""name"": ""肩をもむ背当て"", ""purpose"": ""座ったまま肩をもむ"", ""tags"": [""assist""], ""mount"": ""back"",
  ""parts"": [ { ""id"": ""pad"", ""type"": ""cushion"", ""position"": [0, 0, 0], ""scale"": [0.3, 0.3, 0.05] },
             { ""id"": ""ball"", ""type"": ""massage_ball"", ""model"": ""msg-ball40"", ""position"": [0.06, 0.1, 0.04], ""scale"": [0.04, 0.04, 0.04] } ],
  ""behaviors"": [ { ""type"": ""massage"", ""targetPart"": ""ball"", ""parameters"": { ""pressN"": 30, ""minutes"": 15 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.SitStill, "massageKPa", addModule: null, stepModule: "temperature", stepKey: "ambientC",
                motionAt: new[] { 2f }, eye: new Vector3(0.7f, 0.3f, -0.9f), look: new Vector3(0f, 0f, 0f));
            yield return PlanLabFlow("seat", @"{ ""schemaVersion"": 3, ""id"": ""verify-stool-chair"", ""name"": ""背もたれ付きのスツール"", ""purpose"": ""座って体を支える"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""leg1"", ""type"": ""leg"", ""position"": [0.17, 0.215, 0.17], ""scale"": [0.03, 0.43, 0.03] },
             { ""id"": ""leg2"", ""type"": ""leg"", ""position"": [-0.17, 0.215, 0.17], ""scale"": [0.03, 0.43, 0.03] },
             { ""id"": ""leg3"", ""type"": ""leg"", ""position"": [0.17, 0.215, -0.17], ""scale"": [0.03, 0.43, 0.03] },
             { ""id"": ""leg4"", ""type"": ""leg"", ""position"": [-0.17, 0.215, -0.17], ""scale"": [0.03, 0.43, 0.03] },
             { ""id"": ""seat"", ""type"": ""seat"", ""model"": ""seat-cushion"", ""position"": [0, 0.46, 0], ""scale"": [0.4, 0.06, 0.4] },
             { ""id"": ""back"", ""type"": ""backrest"", ""model"": ""back-cushion"", ""position"": [0, 0.68, -0.19], ""scale"": [0.4, 0.35, 0.06] } ],
  ""behaviors"": [ { ""type"": ""support_body"", ""targetPart"": ""seat"", ""parameters"": { ""userKg"": 70 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.SafetyCheck, "seatLoadRatio", addModule: null, stepModule: null, stepKey: null,
                motionAt: new[] { 0.6f, 2f }, eye: new Vector3(1.0f, 1.2f, -1.2f), look: new Vector3(0f, 0.4f, 0f));
        }

        /// <summary>
        /// 機能 第3弾（2026-12-01）：巻き上げる（持ち上げて置く）・ベルトで運ぶ・台を回す・折りたたむ（その場に立つ）・ふくらませる（落とす）・
        /// 発電する（1日使う）・止める（坂）。標準の候補で実験し、結果に計測が出ること、動きの途中の写真を撮る。
        /// </summary>
        IEnumerator EverydayFlows3()
        {
            yield return PlanLabFlow("hoist", @"{ ""schemaVersion"": 3, ""id"": ""verify-hoist"", ""name"": ""荷物を吊り上げるウインチ"", ""purpose"": ""ロープで荷物を吊り上げる"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""base"", ""type"": ""body"", ""shape"": ""box"", ""position"": [0, 0.015, 0], ""scale"": [0.3, 0.03, 0.22] },
             { ""id"": ""winch"", ""type"": ""winch"", ""model"": ""winch-mini"", ""position"": [0, 0.075, 0], ""scale"": [0.16, 0.09, 0.08] } ],
  ""behaviors"": [ { ""type"": ""hoist"", ""targetPart"": ""winch"", ""parameters"": { ""maxLoadKg"": 20, ""speed"": 0.1 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.LiftTask, "ropeSafetyRatio", addModule: null, stepModule: "shelf", stepKey: "heightM",
                motionAt: new[] { 2f, 9f }, eye: new Vector3(0.5f, 1.3f, -2.8f), look: new Vector3(0.5f, 0.8f, 0f));
            yield return PlanLabFlow("hoist_ceiling", Resources.Load<TextAsset>("ImpossibleLabSamples/ceiling_bike_hoist").text.Replace(JsonId("ceiling_bike_hoist"), "\"verify-hoist-ceiling\""), ExperimentCatalog.LiftTask, "ropeSafetyRatio", addModule: null, stepModule: null, stepKey: null,
                motionAt: new[] { 2f, 14f }, eye: new Vector3(1.2f, -0.6f, -3.6f), look: new Vector3(0.3f, -1.4f, 0f));
            yield return PlanLabFlow("convey", @"{ ""schemaVersion"": 3, ""id"": ""verify-conveyor"", ""name"": ""食器を流すコンベア"", ""purpose"": ""物をベルトで運ぶ"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""belt"", ""type"": ""conveyor"", ""model"": ""cnv-mini"", ""position"": [0, 0.05, 0], ""scale"": [0.15, 0.1, 0.6] } ],
  ""behaviors"": [ { ""type"": ""convey"", ""targetPart"": ""belt"", ""parameters"": { ""beltSpeed"": 0.2, ""inclineDeg"": 0 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "conveyRatio", addModule: null, stepModule: "items", stepKey: "perMin",
                motionAt: new[] { 2.5f, 6f }, eye: new Vector3(-0.9f, 0.8f, -0.9f), look: new Vector3(0f, 0.05f, 0.1f));
            yield return PlanLabFlow("spin", @"{ ""schemaVersion"": 3, ""id"": ""verify-turntable"", ""name"": ""商品を回す台"", ""purpose"": ""載せた物を回して見せる"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""tt"", ""type"": ""turntable"", ""model"": ""tt-photo"", ""position"": [0, 0.025, 0], ""scale"": [0.4, 0.05, 0.4] } ],
  ""behaviors"": [ { ""type"": ""rotate_table"", ""targetPart"": ""tt"", ""parameters"": { ""rpm"": 8 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "slideMargin", addModule: null, stepModule: "payload", stepKey: "kg",
                motionAt: new[] { 2f, 5f }, eye: new Vector3(-0.6f, 0.6f, -0.6f), look: new Vector3(0f, 0.05f, 0f));
            yield return PlanLabFlow("fold", @"{ ""schemaVersion"": 3, ""id"": ""verify-fold-shade"", ""name"": ""折りたたみの日よけ"", ""purpose"": ""頭の上の日よけをたたんでかばんに入れる"", ""tags"": [""daily""], ""mount"": ""head"",
  ""parts"": [ { ""id"": ""band"", ""type"": ""body"", ""shape"": ""cylinder"", ""position"": [0, 0.025, 0], ""scale"": [0.2, 0.05, 0.2] },
             { ""id"": ""pole"", ""type"": ""connector"", ""shape"": ""cylinder"", ""position"": [0, 0.11, 0], ""scale"": [0.025, 0.12, 0.025] },
             { ""id"": ""frame"", ""type"": ""umbrella_frame"", ""model"": ""umb-fold3a"", ""position"": [0, 0.24, 0], ""scale"": [0.8, 0.14, 0.8] },
             { ""id"": ""canopy"", ""type"": ""canopy"", ""shape"": ""dome"", ""material"": ""fabric"", ""position"": [0, 0.25, 0], ""scale"": [0.82, 0.15, 0.82] } ],
  ""behaviors"": [ { ""type"": ""fold"", ""targetPart"": ""frame"", ""parameters"": { ""sections"": 3, ""openSec"": 1 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.Stand, "bagFitRatio", addModule: null, stepModule: "bag", stepKey: "lengthM",
                motionAt: new[] { 0.3f, 1.1f, 4f, 9.5f }, eye: new Vector3(1.6f, 0.4f, -1.8f), look: new Vector3(0f, 0f, 0.2f));
            yield return PlanLabFlow("inflate", @"{ ""schemaVersion"": 3, ""id"": ""verify-airbag-case"", ""name"": ""ふくらむスマホケース"", ""purpose"": ""落ちたときにふくらんで守る"", ""tags"": [""safety""], ""mount"": ""hand"",
  ""parts"": [ { ""id"": ""case"", ""type"": ""body"", ""shape"": ""box"", ""position"": [0, 0.09, 0], ""scale"": [0.08, 0.16, 0.012] },
             { ""id"": ""bag"", ""type"": ""airbag"", ""model"": ""bag-gas"", ""position"": [0, -0.05, 0], ""scale"": [0.2, 0.1, 0.2] } ],
  ""behaviors"": [ { ""type"": ""inflate"", ""targetPart"": ""bag"", ""parameters"": { ""pressureKPa"": 2, ""inflateSec"": 0.06 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.DropTest, "inflateMarginSec", addModule: null, stepModule: "drop", stepKey: "heightM",
                motionAt: new[] { 0.06f, 0.3f, 0.62f }, eye: new Vector3(0.5f, 0.1f, -0.6f), look: new Vector3(0f, 0f, 0f));
            yield return PlanLabFlow("generate", @"{ ""schemaVersion"": 3, ""id"": ""verify-crank-light"", ""name"": ""手回しで充電するライト"", ""purpose"": ""停電のとき手で回して電気を作る"", ""tags"": [""lighting""], ""mount"": ""hand"",
  ""parts"": [ { ""id"": ""case"", ""type"": ""body"", ""shape"": ""box"", ""position"": [0, 0, 0], ""scale"": [0.06, 0.06, 0.14] },
             { ""id"": ""gen"", ""type"": ""hand_generator"", ""model"": ""gen-crank5"", ""position"": [0.06, 0, -0.02], ""scale"": [0.06, 0.05, 0.05] },
             { ""id"": ""bat"", ""type"": ""battery"", ""position"": [0, 0, -0.03], ""scale"": [0.04, 0.02, 0.05] },
             { ""id"": ""lamp"", ""type"": ""light"", ""position"": [0, 0, 0.075], ""scale"": [0.04, 0.04, 0.02] } ],
  ""behaviors"": [ { ""type"": ""illuminate"", ""targetPart"": ""lamp"", ""parameters"": { ""lumens"": 60, ""beamAngleDeg"": 40, ""tiltDeg"": 30 } },
                   { ""type"": ""generate_power"", ""targetPart"": ""gen"", ""parameters"": { ""useMinutes"": 15 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.DailyUse, "selfPowerRatio", addModule: null, stepModule: "usage", stepKey: "hoursPerDay",
                motionAt: new[] { 2.95f }, eye: new Vector3(0.35f, 0.15f, 0.45f), look: new Vector3(0f, 0f, 0f));
            yield return PlanLabFlow("brake", @"{ ""schemaVersion"": 3, ""id"": ""verify-brake-cart"", ""name"": ""ブレーキ付きの買い物カート"", ""purpose"": ""坂で手を離しても止まる"", ""tags"": [""daily""], ""mount"": ""ground"",
  ""parts"": [ { ""id"": ""basket"", ""type"": ""container"", ""position"": [0, 0.4, 0], ""scale"": [0.4, 0.3, 0.5] },
             { ""id"": ""c1"", ""type"": ""caster"", ""position"": [0.17, 0.05, 0.22], ""scale"": [0.075, 0.1, 0.075] },
             { ""id"": ""c2"", ""type"": ""caster"", ""position"": [-0.17, 0.05, 0.22], ""scale"": [0.075, 0.1, 0.075] },
             { ""id"": ""c3"", ""type"": ""caster"", ""position"": [0.17, 0.05, -0.22], ""scale"": [0.075, 0.1, 0.075] },
             { ""id"": ""c4"", ""type"": ""caster"", ""position"": [-0.17, 0.05, -0.22], ""scale"": [0.075, 0.1, 0.075] },
             { ""id"": ""frame"", ""type"": ""frame"", ""position"": [0, 0.17, 0], ""scale"": [0.38, 0.14, 0.48] },
             { ""id"": ""brk"", ""type"": ""brake"", ""model"": ""brk-caster"", ""position"": [0.17, 0.12, -0.22], ""scale"": [0.03, 0.04, 0.05] } ],
  ""behaviors"": [ { ""type"": ""brake_stop"", ""targetPart"": ""brk"", ""parameters"": { ""brakeForceN"": 150 } } ], ""revision"": 1, ""parentRevision"": null }",
                ExperimentCatalog.ClimbSlope, "slopeHoldRatio", addModule: null, stepModule: "slope", stepKey: "angleDeg");
        }

        /// <summary>
        /// 機能 第1弾の見本（2026-12-01）：見本の一覧に無い依頼を書くと、AI なしでも見本の設計図が選ばれ、作業台に出る。
        /// </summary>
        IEnumerator SampleRequestFlows()
        {
            // 前の流れが AI の応答の再生に差し替えていることがあるので、この間だけ見本の設計図にする
            var prevDesign = _app.Design;
            _app.SetDesignServiceForVerify(_app.OfflineDesign);
            foreach (var (req, file, behavior) in new[] {
                ("花壇に毎朝自動で水をまく、庭に置きっぱなしにできるじょうろ", "garden_sprinkler", "spray_water"),
                ("机の上に置いて、座っている自分に風を当てる小さな扇風機", "desk_fan", "blow_air"),
                ("玄関で、出かける前に天気と予定を大きな文字で見せてくれる板", "door_board", "show_display"),
                ("冷蔵庫の扉にくっつけて、メモとペンをまとめて置けるホルダー", "fridge_holder", "attach"),
                ("台所で料理しながら、手順を声で読み上げてくれるスタンド", "recipe_speaker", "play_audio"),
                ("郵便受けに手紙が届いたら、家の中のスマホに知らせてくれる箱", "mail_notifier", "notify_phone"),
                ("スマホを見ずに、手首の振動だけで曲がる角を教えてくれる道案内バンド", "nav_band", "navigate"),
                // 機能 第2弾の見本（D-68）
                ("机の上の消しゴムのかすを吸い取ってくれる小さな掃除機", "desk_vacuum", "vacuum"),
                ("床の汚れを自動で拭いてくれるモップのロボット", "mop_robot", "scrub"),
                ("寝室の花粉やほこりを取ってくれる空気清浄機", "air_purifier", "purify_air"),
                ("冬の乾燥した部屋を加湿して、香りも出せる卓上の道具", "aroma_humidifier", "humidify"),
                ("留守の間も、決まった時間に決まった量のえさを出すペットの給餌機", "pet_feeder", "dispense"),
                ("仕事の合間にいすに付けて、肩をもんでくれる背当て", "shoulder_massager", "massage"),
                ("台所で料理しながら座れる、背もたれ付きの軽いスツール", "kitchen_stool", "support_body"),
                ("暗い寝室の天井に、時刻を大きく映してくれる時計", "ceiling_clock", "show_display"),
                // 機能 第3弾の見本（D-69）
                ("ガレージの天井から、自転車をロープで吊り上げてしまっておける道具", "ceiling_bike_hoist", "hoist"),
                ("台所のカウンターの端から端へ、食器を流して運ぶ小さなベルトコンベア", "kitchen_conveyor", "convey"),
                ("撮影のときに、置いた商品をゆっくり回して見せる回転台", "photo_turntable", "rotate_table"),
                ("スマホを落としたときに、床に当たる前にふくらんで守るケース", "airbag_phone_case", "inflate"),
                ("停電のときに、手で回して電気を作れるライト", "crank_lantern", "generate_power"),
                ("かばんに入る大きさに折りたためる、頭の上の日よけ", "folding_head_shade", "fold"),
                ("坂道で手を離しても転がっていかない、ブレーキ付きの買い物カート", "brake_cart", "brake_stop"),
                // 分野の部品の見本（2026-12-25）
                ("電池を使わず、ぜんまいを巻くと音が鳴って、ふたがゆっくり閉まる箱", "windup_box", "spring_drive"),
                ("荷物を持ち上げるときに、腰の負担を軽くしてくれるベルト", "back_assist", "assist_motion"),
                ("池に浮かべて、カメラで水面の様子を見られる小さなボート", "pond_boat", "float_on_water"),
                ("災害のときに、にごった水を通してきれいにできるスタンド", "water_cleaner", "purify_water"),
                ("高い所から荷物をそっと降ろせるパラシュート", "cargo_chute", "glide_down"),
                ("キャンプで、風車を回して電気をためて、夜に明かりをともす道具", "camp_windmill", "generate_power"),
                ("目を離しても焦げつかない、自動でかき混ぜるおかゆの鍋", "porridge_pot", "heat_cook"),
                ("手元を明るくして、小さな文字を大きく見せる拡大鏡のスタンド", "reading_lens", "magnify"),
                ("電気の工作で、ショートしてもすぐに止まるモーターの台", "safe_motor_bench", "protect_circuit"),
                ("飲む時間になると知らせて、曜日ごとに分けてしまえる薬の箱", "pill_box", "store_sort"),
                ("お風呂で立ち上がるときにつかまれる、足元もすべりにくい手すり", "bath_rail", "support_lean"),
                ("うるさい場所が苦手な子の耳をやさしくおおう、軽いイヤーマフ", "quiet_ears", "block_sound"),
                ("旅先で少ない水で服を洗濯して、風を当てて乾かせる道具", "camp_laundry", "wash"),
                ("留守にしても枯れないように、水をためて野菜を育てる水耕のプランター", "veranda_garden", "grow"),
                ("指が動かしにくい人でも弾ける、大きな鍵盤の楽器", "big_key_piano", "play_tone") })
            {
                if (!NameWanted(file)) continue;
                yield return NewInventionDiscarding();
                _app.SetRequestText(req);
                float w = 0;
                while (_app.Sm.State == LabState.Drafting && w < 10f) { _app.SubmitRequest(); w += Time.unscaledDeltaTime; yield return null; }
                yield return WaitState(LabState.AwaitingApproval);
                string id = JsonId(file).Trim('"');
                Check(_app.Preview != null && _app.Preview.Id == id && _app.Preview.FindBehavior(behavior) != null,
                    $"sample-{file}: offline design picks the sample ({_app.Preview?.Id})");
                yield return Shot($"S02_preview_sample_{file}");
                _app.ApprovePreview();
                yield return WaitState(LabState.Editing);
                if (file == "desk_fan") // ファンの前の覆いは丸いガード（2026-12-07、part_kit_hq8.py）
                    Check(_app.View != null && _app.View.Parts.TryGetValue("guard", out var guard) && guard.GetComponentsInChildren<Transform>().Any(t => t.name == "BADGE"),
                        "sample-desk_fan: the cover in front of the fan is a round fan guard");
                yield return Shot($"S03_device_sample_{file}", device: true);
                yield return TrialInFront(file);
            }
            if (_app.Sm.State != LabState.Editing && NamesOnly != null) { _app.SetDesignServiceForVerify(prevDesign); yield break; }
            // 編集の画面の「指示に戻る」：保存していなければ確認が出て、保存せずに進むと指示の画面へ（2026-12-01 実機の要望）
            Check(_app.Sm.State == LabState.Editing && _app.HasUnsavedChanges, "back-to-request: an unsaved sample is open in editing");
            yield return Shot("S03_back_to_request_face", facePanel: "MainConsole");
            _app.BackToRequest();
            yield return null;
            Check(_app.LeavePrompt == "指示に戻る" && _app.Sm.State == LabState.Editing && _app.Current != null, "back-to-request: asks before discarding");
            yield return Shot("S03_back_to_request_confirm_face", facePanel: "MainConsole");
            _app.LeaveDiscardAndGo();
            yield return WaitState(LabState.Drafting);
            Check(_app.Sm.State == LabState.Drafting && _app.Current == null && _app.View == null, "back-to-request: discards it and shows the request screen");
            _app.SetDesignServiceForVerify(prevDesign);
        }

        /// <summary>
        /// 試用（D-115）：どの発明も、あなたの前に実物の大きさで出る（動きの手順がある・頭上へ追う・ついてくる発明も）。
        /// 床に置く発明はいちばん下が床、止めると発明台に戻る。頭上へ追う・ついてくる発明はボタンで動きを始め、動きの手順がある発明は人型モデルを近づけると動く。
        /// </summary>
        IEnumerator TrialInFront(string file)
        {
            var v = _app.View;
            if (v == null) yield break;
            var eye = _app.Origin.Camera.transform.position;
            float floorY = _app.WorkshopPlayerSpot.position.y;
            _app.ToggleDevice();
            yield return null;
            var b = SeenBounds(v);
            float dist = new Vector2(b.center.x - eye.x, b.center.z - eye.z).magnitude;
            float bench = new Vector2(_app.DisplayPoint.position.x - eye.x, _app.DisplayPoint.position.z - eye.z).magnitude;
            string m = v.Dna.Mount;
            var follow = v.Get<FollowHeadBehavior>(); var user = v.Get<FollowUserBehavior>(); var program = v.Get<ProgramRunner>();
            bool floats = follow != null && !follow.Worn;
            bool low = LabApp.TrialLowOnDesk(v.Dna, b.size); // 背の低い発明は、床でなく机の上
            bool floor = !low && (m == "ground" || m == "foot") || user != null || string.IsNullOrEmpty(m) && v.Get<HoverBehavior>() != null && follow == null;
            bool hang = !floats && LabApp.TrialHangsFromCeiling(v.Dna);
            bool desk = !low && !floats && !floor && (m == "fixed" || string.IsNullOrEmpty(m)) && !hang && !CourseLabController.PartsAtRealHeight(v.Dna);
            bool carried = low || !floats && !floor && m != "air" && m != "fixed" && !string.IsNullOrEmpty(m); // 手に持つ・体に付ける発明も机の上（2026-12-07）
            Check(_app.DeviceRunning && !_app.TrialMoving && dist < bench - 0.8f && dist < 2.2f && b.min.y >= floorY - 0.02f && (!floor || v.Get<HoverBehavior>() != null || b.min.y <= floorY + 0.02f)
                    && (!(desk || carried) || Mathf.Abs(b.min.y - floorY - LabApp.TrialDeskHeight) < 0.02f) && (!hang || Mathf.Abs(b.max.y - floorY - 2.4f) < 0.02f)
                    && (!floats || b.center.y > floorY + 0.8f && b.center.y < floorY + 1.8f) && b.min.y < floorY + 1.6f,
                $"sample-{file}: trial puts it in front of you (mount={m} dist={dist:0.00} bench={bench:0.00} bottom={b.min.y - floorY:0.00} top={b.max.y - floorY:0.00})");
            // 使う場所の小物（2026-12-07）：机に置く発明と手に持つ発明は机の上、吊る発明は天井の板の下、くっつける発明は壁の板の前。床に置く・浮かぶ発明には出さない
            var stand = _app.TrialStand;
            string kind = _app.TrialStandKind;
            bool attach = v.Dna.FindBehavior("attach") != null;
            var srs = stand != null ? stand.GetComponentsInChildren<Renderer>() : new Renderer[0];
            var sb = srs.Length > 0 ? srs[0].bounds : new Bounds(v.transform.position, Vector3.zero);
            foreach (var r in srs) sb.Encapsulate(r.bounds);
            bool standOk = hang ? kind == "frame" && Mathf.Abs(sb.max.y - b.max.y - 0.04f) < 0.01f && sb.min.y <= floorY + 0.01f
                : carried || desk && !attach ? kind == "desk" && Mathf.Abs(sb.max.y - b.min.y) < (v.Get<HoverBehavior>() != null ? 0.05f : 0.01f) && /* 浮く発明は、もう浮き始めている */ sb.min.y <= floorY + 0.01f
                    && b.center.x > sb.min.x && b.center.x < sb.max.x && b.center.z > sb.min.z && b.center.z < sb.max.z
                : attach && m == "fixed" ? (kind == "wall" || kind == "desk") && sb.min.y <= floorY + 0.01f
                : stand == null && kind == null;
            Check(standOk, $"sample-{file}: trial shows where it is used (stand={kind ?? "none"} top={sb.max.y - floorY:0.00})");
            yield return Shot($"S03_trial_{file}", eyeAt: eye, lookAt: b.center);
            if (hang) yield return Shot($"S03_trial_{file}_view", eyeAt: eye, lookAt: new Vector3(b.center.x, eye.y - 0.4f, b.center.z), showPanel: true); // 柱がパネルを隠さないか
            if (program != null)
            {
                // 人型モデルは床に立ち、目の前の発明と一緒に見える所にいる。パネルも写して、ボタンと重ならないかを見る
                var person = GameObject.Find("TrialPerson");
                float off = person != null ? Vector3.Angle(Vector3.ProjectOnPlane(person.transform.position - eye, Vector3.up), Vector3.ProjectOnPlane(b.center - eye, Vector3.up)) : 180f;
                Check(person != null && Mathf.Abs(person.transform.position.y - floorY) < 0.01f && off < 60f && Mathf.Abs(_app.TrialPersonDistance - LabApp.TrialPersonMax) < 1e-3f,
                    $"sample-{file}: the person model stands on the floor within sight ({off:0} deg off, {_app.TrialPersonDistance:0.0} m)");
                bool Fired() => _app.Toast != null && _app.Toast.Contains("動きの手順");
                bool near = v.Dna.Program.Rules.Any(r => r.Enabled && r.When.Any(w => w.Sensor == "target_distance" && w.Op == "<"));
                yield return new WaitForSeconds(1f);
                bool early = Fired();
                yield return Shot($"S03_trial_{file}_view", eyeAt: eye, lookAt: b.center, showPanel: true);
                yield return Shot($"S03_trial_{file}_face", facePanel: "MainConsole");
                for (int k = 0; k < 5; k++) _app.StepTrialPerson(-1); // 3.0 → 0.5 m
                yield return new WaitForSeconds(1.5f);
                if (near) Check(Fired(), $"sample-{file}: it reacts when the person model comes near (before={early} status={_app.TrialStatus()})");
                yield return Shot($"S03_trial_{file}_near", eyeAt: eye, lookAt: b.center, showPanel: true);
            }
            if (_app.TrialCanMove)
            {
                yield return Shot($"S03_trial_{file}_view", eyeAt: eye, lookAt: b.center, showPanel: true);
                yield return Shot($"S03_trial_{file}_face", facePanel: "MainConsole");
                _app.ToggleTrialMove();
                yield return new WaitForSeconds(2f);
                var at = v.transform.position; eye = _app.Origin.Camera.transform.position;
                float flat = new Vector2(at.x - eye.x, at.z - eye.z).magnitude;
                Check(_app.TrialMoving && _app.TrialStand == null && (follow != null ? flat < 0.25f && at.y > eye.y - 0.1f : SeenBounds(v).min.y < floorY + 0.03f),
                    $"sample-{file}: the button starts the follow ({flat:0.00} m away, {at.y - eye.y:0.00} m above the eyes)");
                _app.ToggleTrialMove();
                yield return null;
                var b2 = SeenBounds(v);
                Check(!_app.TrialMoving && (b2.center - b.center).magnitude < 0.25f, $"sample-{file}: the button puts it back in front of you ({(b2.center - b.center).magnitude:0.00} m off)");
            }
            _app.ToggleDevice();
            yield return null;
            Check(!_app.DeviceRunning && !_app.TrialMoving && (v.transform.position - _app.DisplayPoint.position).sqrMagnitude < 1e-4f && _app.TrialStand == null && GameObject.Find("TrialPerson") == null,
                $"sample-{file}: stopping puts it back on the bench and clears the stand");
        }

        static Bounds SeenBounds(Component v)
        {
            var rs = v.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(v.transform.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// 試用で必ず目の前に出るか（D-115）：動きの手順がある・頭上へ追う・ついてくる・浮かぶ見本と、利用者が作った仕切りの出るテーブル（ai_divider_table.json。発明台に残っていた）。
        /// テーブルは、立つ所と向きを変えても（発明台のすぐ前・後ろ向き・壁ぎわ・発明台の横）目の前に出るかも確かめる。
        /// </summary>
        IEnumerator TrialPlaceFlow()
        {
            string fixture = Path.Combine(Application.dataPath, "_ImpossibleLab/Tests/EditMode/Fixtures/ai_divider_table.json");
            var list = new System.Collections.Generic.List<(string file, string json)>();
            if (File.Exists(fixture)) list.Add(("divider_table", File.ReadAllText(fixture)));
            foreach (var f in new[] { "auto_bin", "door_board", "motion_light", "ceiling_clock", "carrier_robot", "flying_shoes", "handsfree_rain", "sun_canopy", "folding_head_shade" })
                list.Add((f, Resources.Load<TextAsset>("ImpossibleLabSamples/" + f).text.Replace(JsonId(f), $"\"verify-trial-{f.Replace('_', '-')}\"")));
            foreach (var (file, json) in list)
            {
                if (!NameWanted(file)) continue;
                var rep = DnaJson.Parse(json);
                Check(rep.IsValid, $"trial-{file}: verify DNA is valid {rep.Summary}");
                if (!rep.IsValid) continue;
                _app.Repo.Save(new SavedInvention { Current = rep.Dna });
                _app.OpenGallery();
                yield return WaitState(LabState.Gallery);
                yield return LoadDiscarding(rep.Dna.Id);
                yield return WaitState(LabState.Editing);
                yield return null;
                yield return TrialInFront(file);
                if (file == "divider_table") yield return TrialFromAnywhere(file);
            }
        }

        /// <summary>立つ所と向きを変えて試用する。どこでも、見ている方の近くに、発明台・壁に重ならずに出る。</summary>
        IEnumerator TrialFromAnywhere(string file)
        {
            var rig = _app.Origin.transform; var cam = _app.Origin.Camera.transform;
            Vector3 p0 = rig.position; var r0 = rig.rotation;
            float floorY = _app.WorkshopPlayerSpot.position.y;
            var bench = _app.DisplayPoint.position;
            foreach (var (tag, at, yaw) in new[] {
                ("bench_front", new Vector3(0f, 0f, -1.9f), 0f), ("turned_back", new Vector3(0f, 0f, -3.3f), 180f), ("bench_side", new Vector3(3.0f, 0f, -1.2f), -68f),
                ("left_wall", new Vector3(-7.5f, 0f, -4.5f), -120f), ("far_corner", new Vector3(5.5f, 0f, -7.0f), 45f) })
            {
                rig.rotation = Quaternion.Euler(0f, rig.eulerAngles.y + Mathf.DeltaAngle(cam.eulerAngles.y, yaw), 0f);
                rig.position += new Vector3(at.x - cam.position.x, 0f, at.z - cam.position.z);
                yield return null;
                _app.ToggleDevice();
                yield return null;
                var b = SeenBounds(_app.View); var eye = cam.position;
                float dist = new Vector2(b.center.x - eye.x, b.center.z - eye.z).magnitude, clear = new Vector2(b.center.x - bench.x, b.center.z - bench.z).magnitude;
                float off = Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), Vector3.ProjectOnPlane(b.center - eye, Vector3.up));
                float hall = new Vector2(b.center.x, b.center.z).magnitude;
                // 発明台に触れるほど近くに立つと正面は空いていないので、横に出して、どちらに出したかを知らせる
                bool told = off < 81f || _app.Toast != null && (_app.Toast.Contains("左側") || _app.Toast.Contains("右側"));
                Check(_app.DeviceRunning && dist > 0.7f && dist < 1.8f && clear > 1.9f && off < 101f && told && hall < 10.6f && Mathf.Abs(b.min.y - floorY) < 0.02f,
                    $"trial-{file}: appears near you from {tag} (dist={dist:0.00} off={off:0} deg bench={clear:0.00} m toast={_app.Toast})");
                yield return Shot($"S03_trial_{file}_{tag}", eyeAt: eye, lookAt: b.center, showPanel: true);
                _app.ToggleDevice();
                yield return null;
            }
            rig.SetPositionAndRotation(p0, r0);
        }

        /// <summary>
        /// 見本の設計図ごとに、実験の候補（先頭から 3 つまで）を実際に動かす（2026-12-02）。
        /// 実験に出る人の動き（スイッチを押す・使う・座る・押すなど）を HumanWatch が撮る。人がいる実験では、人が発明の近くにいることを確かめる。
        /// </summary>
        IEnumerator SampleExperimentFlows()
        {
            var prevDesign = _app.Design;
            _app.SetDesignServiceForVerify(_app.OfflineDesign);
            var samples = Resources.LoadAll<TextAsset>("ImpossibleLabSamples").OrderBy(t => t.name).ToList();
            foreach (var ta in samples)
            {
                if (!NameWanted(ta.name)) continue;
                var rep = DnaJson.Parse(ta.text);
                if (!rep.IsValid) { Check(false, $"sample-run-{ta.name}: DNA is valid {rep.Summary}"); continue; }
                rep.Dna.Id = "verify-run-" + ta.name.Replace('_', '-');
                _app.Repo.Save(new SavedInvention { Current = rep.Dna });
                _app.OpenGallery();
                yield return WaitState(LabState.Gallery);
                yield return LoadDiscarding(rep.Dna.Id);
                yield return WaitState(LabState.Editing);
                _app.TestConfig.Mode = LabModes.Reality;
                _app.GoToTestSetup();
                yield return WaitState(LabState.ConfiguringTest);
                int n = Mathf.Min(3, _app.PlanOptions.Count);
                for (int i = 0; i < n; i++)
                {
                    if (_app.Sm.State != LabState.ConfiguringTest)
                    {
                        _app.GoToTestSetup();
                        yield return WaitState(LabState.ConfiguringTest);
                    }
                    _app.SelectPlan(i);
                    yield return null;
                    string sc = _app.ActivePlan()?.Scenario ?? "?";
                    float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
                    _app.StartExperiment();
                    yield return WaitState(LabState.RunningTest);
                    // 人がいる実験（組み立て式の実験場）：始めの 1 秒ほどのうちに、人が発明から 4 m 以内にいる
                    yield return new WaitForSeconds(1.2f);
                    var course = _app.Course;
                    if (course != null && course.Run != null && course.Actor != null && course.DeviceView != null)
                    {
                        float d = Vector3.Distance(course.Actor.transform.position, course.DeviceView.position);
                        Check(d < 4.5f, $"sample-run-{ta.name}-{sc}: the person is near the invention ({d:0.00} m)");
                    }
                    yield return WaitState(LabState.ReviewingResult, 90f);
                    Check(_app.Sm.State == LabState.ReviewingResult, $"sample-run-{ta.name}-{sc}: experiment finished");
                    _app.BackToEditing();
                    yield return WaitState(LabState.Editing, 20f);
                    if (i + 1 < n)
                    {
                        _app.GoToTestSetup();
                        yield return WaitState(LabState.ConfiguringTest);
                    }
                }
            }
            _app.SetDesignServiceForVerify(prevDesign);
        }

        /// <summary>
        /// 失敗したときの改良の案（D-53）：運搬ロボットが 5 cm の段差を越えられない → 結果の画面に案が出る → 「改良して再実験」で新しい版になり、同じ実験で合格する。
        /// </summary>
        IEnumerator FixFlow()
        {
            var rep = DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/carrier_robot").text.Replace(JsonId("carrier_robot"), "\"verify-fix-carrier\""));
            Check(rep.IsValid, "fix: verify DNA is valid " + rep.Summary);
            if (!rep.IsValid) yield break;
            _app.Repo.Save(new SavedInvention { Current = rep.Dna });
            _app.OpenGallery();
            yield return WaitState(LabState.Gallery);
            yield return LoadDiscarding(rep.Dna.Id);
            yield return WaitState(LabState.Editing);
            _app.TestConfig.Mode = LabModes.Reality;
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            int want = _app.PlanOptions.FindIndex(c => c.Plan.Scenario == ExperimentCatalog.StepOver);
            if (want > 0) { _app.SelectPlan(want); yield return null; }
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return WaitState(LabState.ReviewingResult, 60f);
            yield return WaitFixes();
            var fixes = _app.FixesFor(_app.LastResult);
            Check(_app.LastResult?.Passed == false && fixes.Count > 0 && fixes[0].PassesAll, $"fix: the failed step experiment offers a fix ({fixes.FirstOrDefault()?.Title} / {fixes.FirstOrDefault()?.Detail})");
            yield return null;
            int buttons = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Count(t => t.gameObject.activeInHierarchy && t.text == "この案で再実験");
            Check(buttons >= 1, $"fix: the result screen shows the fix button ({buttons} buttons)");
            yield return Shot("S05_result_fix");
            yield return Shot("S05_result_fix_face", facePanel: "MainConsole");
            int rev = _app.Current.Current.Revision;
            // 研究室へ戻る暗転の途中は、結果の画面のボタンを受け付けない（138）。前は「この案で再実験」が改良だけして実験を始めず、
            // 「編集して改良する」をもう一度押すと移動が 2 回走った
            _app.ImproveAndRetest();
            bool fading = _app.Transitioning;
            _app.ApplyFixAndRetest(0);
            _app.ImproveAndRetest();
            Check(fading && _app.Current.Current.Revision == rev, $"fade: result buttons are ignored while moving back (transitioning={fading}, Rev.{_app.Current.Current.Revision})");
            yield return WaitState(LabState.Editing, 20f);
            tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            Check(_app.Sm.State == LabState.Editing && !_app.InRainLab && _app.Current.Current.Revision == rev, "fade: one move back to the lab, no revision");
            yield return Shot("S03_edit_fix_face", facePanel: "MainConsole");
            // 同じ実験をもう一度して、結果の画面から改良する
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            want = _app.PlanOptions.FindIndex(c => c.Plan.Scenario == ExperimentCatalog.StepOver);
            if (want > 0) { _app.SelectPlan(want); yield return null; }
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest);
            yield return WaitState(LabState.ReviewingResult, 60f);
            yield return WaitFixes();
            _app.ApplyFixAndRetest(0);
            yield return WaitState(LabState.RunningTest);
            yield return WaitState(LabState.ReviewingResult, 60f);
            Check(_app.Current.Current.Revision == rev + 1 && _app.LastResult != null && _app.LastResult.Revision == rev + 1 && _app.LastResult.Passed == true,
                $"fix: Rev.{rev + 1} passes the same experiment ({_app.LastResult?.Criteria}, passed={_app.LastResult?.Passed})");
            Check(_app.BaselineResult != null && _app.BaselineResult.Revision == rev, "fix: the result is compared with the previous revision");
            yield return Shot("S05_result_fix_after");
            yield return Shot("S05_result_fix_after_face", facePanel: "MainConsole");
            _app.Save();
            yield return WaitState(LabState.Saved, 20f);
            tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            yield return Shot("S06_saved_fix_face", facePanel: "MainConsole");
        }

        /// <summary>改良の案の計算が終わるまで待つ（画面では少しずつ計算する。D-120）。</summary>
        IEnumerator WaitFixes(float max = 30f)
        {
            float t = 0f; bool busy = true;
            while (t < max)
            {
                _app.FixesFor(_app.LastResult, out busy, out _);
                if (!busy) break;
                t += Time.unscaledDeltaTime; yield return null;
            }
            Check(!busy, $"fix: the search finishes ({t:0.0} s)");
            yield return null; yield return null;
        }

        static bool OnScreen(string text) =>
            FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.gameObject.activeInHierarchy && t.text.Contains(text));

        /// <summary>
        /// 合否の 3 通りと、合格に届かない実験（2026-12-27、D-120）：合格の基準が無い実験は「合否なし」、
        /// 変更をいくつも重ねる案は 1 回で合格する、どう変えても届かない実験は理由と別の仕組みを出し、別の仕組みで設計を頼む画面へ進める。
        /// -ilabVerifyDesign <file> で、AI の設計（proxy/eval の 1 行）も見本と同じように確かめる（長い案の収まりを見るため）。
        /// </summary>
        IEnumerator FixLimitFlow()
        {
            IEnumerator Open(InventionDna dna, List<ProposedPlan> plans, string tag, string scenario, string title = null)
            {
                if (_app.Sm.State == LabState.ReviewingResult) { _app.BackToEditing(); yield return WaitState(LabState.Editing, 20f); }
                dna.Id = "verify-" + tag.Replace('_', '-');
                _app.Repo.Save(new SavedInvention { Current = dna, AiPlans = plans ?? new List<ProposedPlan>() });
                _app.OpenGallery();
                yield return WaitState(LabState.Gallery);
                yield return LoadDiscarding(dna.Id);
                yield return WaitState(LabState.Editing);
                _app.TestConfig.Mode = LabModes.Reality;
                _app.GoToTestSetup();
                yield return WaitState(LabState.ConfiguringTest);
                int want = _app.PlanOptions.FindIndex(c => c.Plan.Scenario == scenario && (title == null || c.Title == title));
                Check(want >= 0, $"{tag}: {scenario} is offered");
                if (want > 0) { _app.SelectPlan(want); yield return null; }
                yield return Wait();
                _app.StartExperiment();
                yield return WaitState(LabState.RunningTest);
                yield return WaitState(LabState.ReviewingResult, 90f);
                _app.FixesFor(_app.LastResult, out bool busy, out _);
                if (busy) Check(OnScreen("改良の案を計算しています"), $"{tag}: the screen says that the fixes are being searched");
                yield return WaitFixes();
                yield return Shot("S05_result_" + tag + "_face", facePanel: "MainConsole");
            }
            IEnumerator Wait() { float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; } }
            InventionDna Sample(string file) => DnaJson.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text).Dna;

            // 合格の基準が無い実験
            yield return Open(Sample("handsfree_rain"), null, "nocriteria", ExperimentCatalog.SafetyCheck);
            Check(_app.LastResult != null && _app.LastResult.Verdict == null, $"nocriteria: no verdict without criteria ({_app.LastResult?.Verdict})");
            Check(OnScreen("合否なし") && !OnScreen("不合格"), "nocriteria: the screen says 合否なし");

            // 変更を重ねる案
            yield return Open(Sample("flying_shoes"), null, "stackedfix", ExperimentCatalog.WearWalk);
            var fixes = _app.FixesFor(_app.LastResult);
            Check(fixes.Count > 0 && fixes[0].Steps.Count > 1, $"stackedfix: a fix with several changes ({fixes.FirstOrDefault()?.Title} / {fixes.FirstOrDefault()?.Detail})");
            if (fixes.Count > 0)
            {
                _app.ApplyFixAndRetest(0);
                yield return WaitState(LabState.RunningTest);
                yield return WaitState(LabState.ReviewingResult, 90f);
                Check(_app.LastResult?.Verdict == true, $"stackedfix: Rev.{_app.LastResult?.Revision} passes ({_app.LastResult?.Criteria})");
                yield return Shot("S05_result_stackedfix_after_face", facePanel: "MainConsole");
            }

            // AI の設計の長い案（指定したときだけ）
            var args = Environment.GetCommandLineArgs();
            int di = Array.IndexOf(args, "-ilabVerifyDesign");
            if (di >= 0 && di + 1 < args.Length && System.IO.File.Exists(args[di + 1]))
            {
                var rec = AiEvalRecord.FromJsonLine(System.IO.File.ReadAllLines(args[di + 1]).First(l => l.Trim().Length > 0));
                var o = ProxyProtocol.ParseDesign(rec.HttpStatus, rec.Body, null);
                int ti = Array.IndexOf(args, "-ilabVerifyPlan");
                yield return Open(o.Dna, null, "longfix", ExperimentCatalog.Stand, ti >= 0 && ti + 1 < args.Length ? args[ti + 1] : null);
                Log("longfix: " + string.Join(" / ", _app.FixesFor(_app.LastResult).Select(f => f.Title + "（" + f.Detail + "）")));
            }

            // どう変えても合格に届かない実験
            yield return Open(Sample("folding_head_shade"), null, "fixlimit", ExperimentCatalog.Stand);
            var none = _app.FixesFor(_app.LastResult, out _, out var limit);
            Check(none.Count == 0 && limit != null, $"fixlimit: no fix, with a reason ({limit?.Reason} / {limit?.Alternative})");
            Check(OnScreen("この仕組みでは合格に届きません") && OnScreen("この案で設計"), "fixlimit: the screen shows the reason and the other way");
            if (limit == null) yield break;
            string id = _app.Current.Current.Id;
            _app.DesignAnotherWay(limit.Request);
            yield return WaitState(LabState.Drafting, 20f);
            yield return Wait();
            Check(!_app.InRainLab && _app.Current == null && _app.RequestText == limit.Request, $"fixlimit: the request for another design is filled in ({_app.RequestText})");
            Check(_app.Repo.Load(id, out _)?.Experiments.Count > 0, "fixlimit: the invention and its result are saved first");
            yield return Shot("S01_another_way_face", facePanel: "MainConsole");
            _app.SetRequestText("");
        }

        const string LiveRequest = "机の上で使う、首振りする小さな扇風機";
        const string LiveRevise1 = "風を少し強くして";
        const string LiveRevise2 = "もう少し軽くして";

        IEnumerator WaitWhile(Func<bool> busy, float timeout)
        {
            float t = 0;
            while (busy() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
        }

        int ButtonsWith(string label) => FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Count(t => t.gameObject.activeInHierarchy && t.text == label);

        /// <summary>
        /// -ilabVerifyOnly ai（-ilabLiveAi と一緒に）：AI に頼まないと確かめられない流れを、本物の AI で通す（2026-12-09。AI の利用料がかかる）。
        /// 承認待ちの設計と、あとから届く実験の案が残ること（132・135）、AI の案の保存と頼み直し（135）、改良に送る結果（136）。
        /// </summary>
        IEnumerator LiveAiFlow()
        {
            if (LabApp.LiveAiUrl == null) { Check(false, "live: -ilabLiveAi <url> is required"); yield break; }
            // つながりの確認と読み上げは止め、つながっている扱いにする（読み上げで PC が話さないように）
            _app.VerifyHoldsPc = true;
            _app.ProxyOnline = true;
            _app.Notify();

            // 1. AI の設計：承認待ちの設計がファイルに残り、あとから届いた実験の案も入る（132・135）
            _app.SetRequestText(LiveRequest);
            _app.SubmitRequest();
            yield return WaitState(LabState.AwaitingApproval, 150f);
            var first = _app.LastOutcome;
            Check(_app.Sm.State == LabState.AwaitingApproval && first != null && first.Source == "ai" && _app.Preview != null,
                $"live: AI designed ({first?.Status} {first?.Message} parts={_app.Preview?.Parts.Count})");
            if (_app.Preview == null) yield break;
            yield return WaitWhile(() => _app.AiPlansPending, 150f);
            Log($"live: plans {first.Plans.Count} ok [{string.Join(" / ", first.Plans.Select(p => p.Title))}], rejected {first.PlanErrors.Count} [{string.Join(" / ", first.PlanErrors)}]");
            Check(!_app.AiPlansPending && first.Plans.Count > 0, $"live: AI experiment plans arrived ({first.Plans.Count})");
            var saved = PendingDesignStore.Load(_app.DataRoot, out string savedRequest);
            Check(saved != null && saved.Source == "ai" && saved.Plans.Count == first.Plans.Count && !saved.PlansLater && savedRequest == LiveRequest
                && DnaJson.ToJson(saved.Dna) == DnaJson.ToJson(first.Dna), $"live: the pending design on disk has the late plans ({saved?.Plans.Count})");

            // 2. 起動し直したのと同じ：ファイルから読み直して、設計の確認に戻る
            _app.BackToDraft();
            yield return null;
            _app.RestorePendingDesign();
            Check(_app.HasPendingDesign && !ReferenceEquals(_app.LastOutcome, first) && _app.LastOutcome.Plans.Count == first.Plans.Count,
                "live: the pending design reads back from the file with its plans");
            _app.ResumePendingDesign();
            yield return WaitState(LabState.AwaitingApproval);
            yield return null;
            Check(!_app.AiPlansPending, "live: plans already saved are not asked again");
            yield return Shot("live_S02_restored_face", facePanel: "MainConsole");
            _app.ApprovePreview();
            yield return WaitState(LabState.Editing, 60f);
            var inv = _app.Current;
            Check(inv != null && inv.AiPlans.Count == first.Plans.Count && inv.DesignSource == "ai", $"live: the approved invention carries the AI plans ({inv?.AiPlans.Count})");
            if (inv == null) yield break;

            // 3. AI の案で実験する（Rev.1 の結果。実験の終わりの保存で、案も書かれる）
            _app.TestConfig.Mode = LabModes.Reality;
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            int aiIdx = _app.PlanOptions.FindIndex(c => c.FromAi);
            Check(aiIdx >= 0, $"live: AI plans are offered ({_app.PlanOptions.Count(c => c.FromAi)} of {_app.PlanOptions.Count}; rejected: {string.Join(" / ", _app.PlanRejected)})");
            if (aiIdx >= 0) { _app.SelectPlan(aiIdx); yield return null; }
            yield return Shot("live_S04_ai_plans_face", facePanel: "MainConsole");
            yield return WaitWhile(() => _app.Transitioning, 10f);
            _app.StartExperiment();
            yield return WaitState(LabState.RunningTest, 20f);
            yield return WaitState(LabState.ReviewingResult, 90f);
            var r1 = _app.LastResult;
            Check(r1 != null && r1.Revision == inv.Current.Revision, $"live: ran an experiment on Rev.{inv.Current.Revision} ({r1?.Scenario} passed={r1?.Passed})");
            var reread = _app.Repo.Load(inv.Current.Id, out var err);
            Check(reread != null && reread.AiPlans.Count == inv.AiPlans.Count, $"live: the saved invention keeps the AI plans ({reread?.AiPlans.Count}, {err})");

            // 4. 開き直しても AI の案を選べる（135）
            _app.BackToEditing();
            yield return WaitState(LabState.Editing, 20f);
            yield return WaitWhile(() => _app.Transitioning, 10f);
            _app.OpenGallery();
            yield return WaitState(LabState.Gallery);
            yield return LoadDiscarding(inv.Current.Id);
            yield return WaitState(LabState.Editing);
            var reopened = _app.Current;
            Check(reopened != null && reopened != inv && reopened.AiPlans.Count == inv.AiPlans.Count, $"live: the reopened invention has the AI plans ({reopened?.AiPlans.Count})");
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(_app.PlanOptions.Any(c => c.FromAi), "live: the reopened invention offers the AI plans");
            _app.BackToEditing();
            yield return WaitState(LabState.Editing, 20f);

            // 5. 改良に送る結果（136）：Rev.1 は Rev.1 で測った結果を送る。AI の改良を承認した Rev.2 は、まだ測っていないので結果を送らない
            var rev1 = reopened.Current;
            var sent1 = reopened.ResultForRevision(rev1, _app.LastResult);
            Check(sent1 != null && sent1.Revision == rev1.Revision && ProxyProtocol.ReviseRequestJson(rev1, sent1, LiveRevise1).Contains("\"lastResult\""),
                $"live: Rev.{rev1.Revision} sends its own result (Rev.{sent1?.Revision})");
            _app.PickRevision(LiveRevise1);
            _app.RequestRevision();
            yield return null;
            yield return WaitWhile(() => _app.RevisionBusy, 150f);
            Check(_app.PendingRevision != null && _app.PendingRevision.Success, $"live: AI revises Rev.{rev1.Revision} with its result ({_app.PendingProposal?.Summary} / {_app.RevisionMessage})");
            if (_app.PendingRevision == null) yield break;
            _app.ApproveRevision();
            yield return null;
            var rev2 = reopened.Current;
            var sent2 = reopened.ResultForRevision(rev2, _app.LastResult);
            Check(rev2.Revision == rev1.Revision + 1 && sent2 == null && !ProxyProtocol.ReviseRequestJson(rev2, sent2, LiveRevise2).Contains("lastResult"),
                $"live: Rev.{rev2.Revision} sends no result (the last result is Rev.{_app.LastResult?.Revision})");
            _app.PickRevision(LiveRevise2);
            _app.RequestRevision();
            yield return null;
            yield return WaitWhile(() => _app.RevisionBusy, 150f);
            Check(_app.PendingRevision != null && _app.PendingRevision.Success, $"live: AI revises Rev.{rev2.Revision} without a result ({_app.PendingProposal?.Summary} / {_app.RevisionMessage})");
            yield return Shot("live_S03_revised_face", facePanel: "MainConsole");
            _app.RejectRevision();
            yield return null;

            // 6. AI の案が無い発明（この修正より前の保存）は、実験の設定の画面から頼み直せる（135）
            reopened.AiPlans.Clear();
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            yield return null;
            Check(_app.CanAskAiPlans && !_app.PlanOptions.Any(c => c.FromAi) && ButtonsWith("AI に案を頼む") >= 1, "live: without AI plans, the setup screen offers to ask again");
            yield return Shot("live_S04_ask_face", facePanel: "MainConsole");
            _app.AskAiPlans();
            yield return null;
            Check(_app.AiPlansComing && ButtonsWith("AI の案を作成中") >= 1, "live: asking shows that the plans are coming");
            yield return Shot("live_S04_asking_face", facePanel: "MainConsole");
            yield return WaitWhile(() => _app.AiPlansComing, 150f);
            yield return null;
            Check(reopened.AiPlans.Count > 0 && _app.PlanOptions.Any(c => c.FromAi), $"live: the plans asked again arrive ({reopened.AiPlans.Count}; toast: {_app.Toast})");
            yield return Shot("live_S04_asked_face", facePanel: "MainConsole");
            var reread2 = _app.Repo.Load(reopened.Current.Id, out err);
            Check(reread2 != null && reread2.AiPlans.Count == reopened.AiPlans.Count, $"live: the plans asked again are saved ({reread2?.AiPlans.Count}, unsaved={_app.HasUnsavedChanges})");
        }

        /// <summary>見本の JSON の "id" の値（"..."）。</summary>
        static string JsonId(string file)
        {
            var o = JObject.Parse(Resources.Load<TextAsset>("ImpossibleLabSamples/" + file).text);
            return $"\"{(string)o["id"]}\"";
        }

        /// <summary>実験の経過時間が at 秒になるまで待つ（終わったら待たない）。</summary>
        IEnumerator WaitCourse(float at)
        {
            var course = FindFirstObjectByType<CourseLabController>();
            float guard = 0f;
            while (course != null && course.Running && course.Elapsed < at && guard < 30f) { guard += Time.unscaledDeltaTime; yield return null; }
        }

        /// <summary>動きの確認の写真（実験中、発明の位置からの向きで撮る。2026-12-01）。eye・look は発明からのずれ（m）。</summary>
        IEnumerator MotionShots(string tag, float[] at, Vector3 eye, Vector3 look)
        {
            var course = FindFirstObjectByType<CourseLabController>();
            for (int i = 0; i < at.Length; i++)
            {
                yield return WaitCourse(at[i]);
                var dv = course != null ? course.DeviceView : null;
                if (dv == null) yield break;
                var c = course.transform;
                var basePos = c.InverseTransformPoint(dv.position);
                yield return Shot($"S05_motion_{tag}_{i + 1}", eyeAt: c.TransformPoint(basePos + eye), lookAt: c.TransformPoint(basePos + look));
                float gap = course.ShoeGap;
                if (gap >= 0f) Check(gap < 0.1f, $"motion-{tag}: shoes stay on the feet ({gap * 100f:0.0} cm)");
            }
        }

        IEnumerator PlanLabFlow(string tag, string dnaJson, string scenario, string metric, string addModule, string stepModule, string stepKey,
            float[] motionAt = null, Vector3? eye = null, Vector3? look = null)
        {
            var rep = DnaJson.Parse(dnaJson);
            Check(rep.IsValid, $"plan-{tag}: verify DNA is valid {rep.Summary}");
            if (!rep.IsValid) yield break;
            _app.Repo.Save(new SavedInvention { Current = rep.Dna });
            _app.OpenGallery();
            yield return WaitState(LabState.Gallery);
            yield return LoadDiscarding(rep.Dna.Id);
            yield return WaitState(LabState.Editing);
            _app.TestConfig.Mode = LabModes.Reality;
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            // 先頭が別の候補（例：運搬の分類なら障害物コース）のときは、目的のシナリオの候補を選ぶ
            int want = _app.PlanOptions.FindIndex(c => c.Plan.Scenario == scenario);
            if (want > 0) { _app.SelectPlan(want); yield return null; }
            Check(_app.PlanOptions.Count > 0 && !_app.PlanIsLegacy && _app.ActivePlan()?.Scenario == scenario,
                $"plan-{tag}: standard plan selected ({_app.PlanOptions.Count} options, scenario={_app.ActivePlan()?.Scenario})");
            yield return Shot($"S04_plan_{tag}");
            if (addModule != null)
            {
                _app.AddPlanModule(addModule);
                yield return null;
                Check(_app.EditPlan.Has(addModule), $"plan-{tag}: module {addModule} added");
            }
            if (stepModule != null) // 条件のない実験（身に付けて歩く・安全）は値を変えない
            {
                float v0 = _app.EditPlan.Get(stepModule, stepKey);
                _app.StepPlanParam(stepModule, stepKey, +1);
                yield return null;
                float v1 = _app.EditPlan.Get(stepModule, stepKey);
                Check(v1 > v0, $"plan-{tag}: {stepModule}.{stepKey} {v0} -> {v1}");
                yield return Shot($"S04_plan_{tag}_edited");
            }
            string key = PlanCandidates.ConditionKey(_app.ActivePlan());
            // 前の流れの画面移動（フェード）が終わるまで待つ（その間の「実験開始」は受け付けない仕様）
            float tw = 0; while (_app.Transitioning && tw < 10f) { tw += Time.unscaledDeltaTime; yield return null; }
            _app.StartExperiment();
            if (motionAt != null)
            {
                // 動きの写真は実験場の経過時間に合わせる（落とす実験は 2 秒ほどで終わるので、画面の切り替えを待たない）
                var course = FindFirstObjectByType<CourseLabController>();
                float cw = 0f;
                while ((course == null || !course.Running) && cw < 15f) { cw += Time.unscaledDeltaTime; yield return null; course = FindFirstObjectByType<CourseLabController>(); }
                yield return MotionShots(tag, motionAt, eye ?? new Vector3(1.2f, 1.0f, -1.4f), look ?? new Vector3(0f, 0.2f, 0.4f));
                if (_app.Sm.State != LabState.ReviewingResult) yield return WaitState(LabState.RunningTest);
            }
            else
            {
                yield return WaitState(LabState.RunningTest);
                yield return new WaitForSeconds(2f);
            }
            Check(!FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.text.StartsWith("実験中 — RainLab", StringComparison.Ordinal) || t.text.Contains("キャノピーで遮った") && t.text.Contains("経過")),
                $"plan-{tag}: running screen shows the plan, not the rain lab");
            if (_app.Sm.State == LabState.RunningTest) yield return Shot($"S05_running_plan_{tag}", rainLab: true);
            if (tag == "wear")
            {
                // 頭に付ける発明は、実験に出る人の頭のてっぺんを原点に置く（部品は原点から下 6 cm の帯）。前はあごの高さに出ていた（2026-12-07）
                var course = FindFirstObjectByType<CourseLabController>();
                var dv = course != null ? course.DeviceView : null;
                var actor = course != null ? course.Actor : null;
                if (dv != null && actor != null)
                {
                    var rs = dv.GetComponentsInChildren<Renderer>().Where(x => x.enabled && x.gameObject.activeInHierarchy).ToList();
                    if (rs.Count > 0)
                    {
                        var db = rs[0].bounds; foreach (var x in rs) db.Encapsulate(x.bounds);
                        float top = actor.HeadTopY;
                        Log($"WEAR device center={db.center} origin={dv.position} headTop={top:0.000} heightScale={actor.HeightScale:0.000}");
                        Check(Mathf.Abs(top - BodyGeometry.Height) < 0.03f, $"plan-{tag}: the person is {top:0.00} m tall, same as the calculation ({BodyGeometry.Height:0.00} m)");
                        Check(Mathf.Abs(db.center.y - (top - 0.06f)) < 0.04f, $"plan-{tag}: head device sits on the head (device {db.center.y:0.00} m, head top {top:0.00} m)");
                    }
                }
            }
            if (scenario == ExperimentCatalog.ClimbSlope)
            {
                // 坂を上る向き：前（+Z）が坂の上（+x）を向き、坂に合わせて上を向いている
                var course = FindFirstObjectByType<CourseLabController>();
                var dv = course != null ? course.DeviceView : null;
                var fwd = dv != null ? course.transform.InverseTransformDirection(dv.forward) : Vector3.zero;
                // 前の車輪だけの台車（cart）は重心が後ろの接地より後ろにあるので後ろに倒れ、4輪の台車（cart4）は上る
                var fr = course != null ? course.CurrentFrame : null;
                bool tipped = fr.HasValue && fr.Value.TipDeg > 1f;
                Check(tipped == (tag == "cart"), $"plan-{tag}: tipped={tipped} as the center of mass says");
                if (tipped) Check(fwd.y > 0.3f && Mathf.Abs(fwd.z) < 0.05f, $"plan-{tag}: device tips back on the slope (forward={fwd})");
                else Check(fwd.x > 0.9f && fwd.y > 0.03f && Mathf.Abs(fwd.z) < 0.05f, $"plan-{tag}: device faces up the slope (forward={fwd})");
                if (dv != null)
                    yield return Shot($"S05_running_plan_{tag}_side", eyeAt: course.transform.TransformPoint(new Vector3(-0.6f, 0.9f, ClimbSlopeScenario.LaneZ - 2.4f)), lookAt: dv.position);
            }
            yield return WaitState(LabState.ReviewingResult, 60f);
            var r = _app.LastResult;
            Check(r != null && r.IsScenarioLab && r.Scenario == scenario && r.Metric(metric) != null && r.Passed.HasValue,
                $"plan-{tag}: result has {metric} (passed={r?.Passed})");
            Check(r != null && PlanCandidates.ConditionKey(r.Plan) == key, $"plan-{tag}: result keeps the edited plan");
            Log($"RESULT plan-{tag} {r?.Plan?.Mode} passed={r?.Passed} {string.Join(" ", r?.Metrics.Select(m => m.Key + "=" + m.Display) ?? new string[0])} | {r?.Criteria}");
            // 係数の幅の計算し直し（2026-12-07。SERVICE_READINESS 47）：終わってから撮る。合格なら幅の行が出る
            {
                float cw = 0f; bool cbusy = true, sbusy = true; CoefficientRangeResult cr = null;
                while (cw < 15f) { _app.SweepFor(r, out sbusy); cr = _app.CoefRangeFor(r, out cbusy); if (!sbusy && !cbusy) break; cw += Time.unscaledDeltaTime; yield return null; }
                yield return null;
                Check(!cbusy && cr != null, $"plan-{tag}: coefficient range finished ({cr?.Level})");
                if (cr != null && cr.Level != "fail")
                    Check(ShownOrPaged("係数を悪い側に"), $"plan-{tag}: result screen shows the coefficient range line");
            }
            yield return Shot($"S05_result_plan_{tag}", rainLab: true);
            // 判定は左の板、要望の確認は右の板の2つ目の切り替えにある
            var texts = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Select(t => t.text).ToList();
            bool verdicts = texts.Any(t => t == "✓ 達成" || t == "× 未達");
            var resultUi = FindFirstObjectByType<LabUI>();
            resultUi.SetConsoleTabs(0, 1);
            yield return null;
            // 要望は、確かめた・別の実験・候補なし・確かめられないのうち、あるものだけを出す（0 件の行は出さない。D-116）
            var shown = FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Select(t => t.text).ToList();
            var needs = _app.RequestRows(_app.Current.Current, r?.Plan, out _);
            bool Line(string head, bool any) => shown.Any(t => t.StartsWith(head, StringComparison.Ordinal)) == any;
            bool coverage = Line("この実験で確かめた：", needs.Any(v => v.CoveredHere))
                && Line("別の実験で確かめる：", needs.Any(v => v.Verifiable && !v.CoveredHere && v.PlanTitle != null))
                && Line("実験の候補なし：", needs.Any(v => v.Verifiable && !v.CoveredHere && v.PlanTitle == null))
                && Line("確かめられない：", needs.Any(v => !v.Verifiable));
            CheckFits($"S05_result_plan_{tag}_requests");
            resultUi.SetConsoleTabs(1, 0);
            yield return null;
            CheckFits($"S05_result_plan_{tag}_method");
            resultUi.SetConsoleTabs(0, 0);
            yield return null;
            Check(verdicts && coverage, $"plan-{tag}: S05 shows per-criterion verdicts and request coverage");
            Check(r != null && r.Plan != null && r.Plan.Mode == LabModes.Reality, $"plan-{tag}: runs with weight and power");
            _app.Save();
            yield return WaitState(LabState.Saved, 20f);
            var saved = _app.Repo.Load(rep.Dna.Id, out var err);
            Check(saved != null && saved.Experiments.Count == 1 && saved.Experiments.All(e => e.IsScenarioLab && e.Plan != null && PlanCandidates.ConditionKey(e.Plan) == key),
                $"plan-{tag}: saved with plans {err}");
            // 同じ発明へ戻ったときは、選んだ計画と編集した値が残る
            _app.ContinueEditing();
            yield return WaitState(LabState.Editing);
            _app.GoToTestSetup();
            yield return WaitState(LabState.ConfiguringTest);
            Check(PlanCandidates.ConditionKey(_app.ActivePlan()) == key, $"plan-{tag}: edits kept when returning to S04");
            _app.BackToEditing();
            yield return WaitState(LabState.Editing);
        }

        /// <summary>記録したプロキシ応答をそのまま返す設計元（通信しない）。</summary>
        sealed class FixtureDesignService : IInventionDesignService
        {
            readonly string _json;
            public FixtureDesignService(string json) { _json = json; }
            public string DisplayName => "AI（記録した応答・検証用）";
            public System.Threading.Tasks.Task<DesignOutcome> GenerateAsync(string requestText, IProgress<DesignStage> progress, System.Threading.CancellationToken ct)
            {
                progress?.Report(DesignStage.IntentAnalysis);
                progress?.Report(DesignStage.FeatureSelection);
                progress?.Report(DesignStage.PartDesign);
                var o = ProxyProtocol.ParseDesign(200, _json, null);
                if (o.Status == DesignStatus.Success) progress?.Report(DesignStage.Assembly);
                return System.Threading.Tasks.Task.FromResult(o);
            }
            /// <summary>改良はオフラインの改良ルールで返す（記録した設計応答には改良が含まれないため。AI は呼ばない）。</summary>
            public System.Threading.Tasks.Task<RevisionOutcome> ReviseAsync(InventionDna current, RainExperimentResult lastExperiment, string requestText, System.Threading.CancellationToken ct)
            {
                var proposal = OfflineRevisionRules.Propose(current, requestText ?? "");
                return System.Threading.Tasks.Task.FromResult(proposal.Operations.Count == 0
                    ? new RevisionOutcome { Status = DesignStatus.Unsupported, Proposal = proposal, Message = "オフライン改良ルールでは対応できません" }
                    : new RevisionOutcome { Status = DesignStatus.Success, Proposal = proposal, Message = proposal.Summary });
            }
        }
    }
}
