using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ImpossibleLab.Core
{
    public sealed class SavedInvention
    {
        public InventionDna Current;
        public List<InventionDna> History = new List<InventionDna>();
        public List<RainExperimentResult> Experiments = new List<RainExperimentResult>();
        public string UpdatedAt = "";
        /// <summary>設計を作った依頼の文（原文のまま）。依頼文を保存する前の発明では空（公開ページでは「記録なし」）。</summary>
        public string RequestText = "";
        /// <summary>最初の設計を作ったところ（ai / offline）。空は記録なし。</summary>
        public string DesignSource = "";
        /// <summary>版ごとの改良の記録（Rev.2 以降。何を頼み、何を変えたか）。</summary>
        public List<RevisionNote> RevisionNotes = new List<RevisionNote>();
        /// <summary>
        /// AI が提案した実験の案（2026-12-09、SERVICE_READINESS 135）。設計と一緒に届いた案と、あとから頼んだ案。
        /// アプリを起動し直しても選べるように、発明と一緒に保存する。案を作った版と今の版が違うことがあるので、
        /// 候補にするときに今の設計で検証し直す（PlanCandidates.Build）。
        /// </summary>
        public List<ProposedPlan> AiPlans = new List<ProposedPlan>();
        public bool Tested => Experiments.Count > 0;

        /// <summary>
        /// 名前を変える（2026-12-09）。部品も値も変わらないので、版の番号は上げず、実験の記録もそのまま使う。
        /// 名前は発明全体のものとして、前の版にも同じ名前を入れる（「元に戻す」で古い名前に戻らないように）。ID は変えない。
        /// </summary>
        public void Rename(string name)
        {
            if (Current == null || string.IsNullOrEmpty(name)) return;
            Current.Name = name;
            foreach (var h in History) if (h != null) h.Name = name;
        }

        /// <summary>
        /// 改良を頼むときに AI へ渡す「直近の結果」（2026-12-09、SERVICE_READINESS 136）：直す版 dna そのもので測った、重さと電力を入れた計算の結果だけ。
        /// 版を戻した・手で値を変えた・開き直したあとに、別の版の古い結果を今の設計の結果として送らない。
        /// 版の番号は、捨てた版に実験が無いときだけ使い直す（Renumber）ので、番号が同じなら同じ設計の結果。無ければ null（結果なしで頼む）。
        /// </summary>
        public RainExperimentResult ResultForRevision(InventionDna dna, RainExperimentResult last)
        {
            if (dna == null) return null;
            if (last != null && last.IsReality && last.Revision == dna.Revision) return last;
            return Experiments.LastOrDefault(e => e != null && e.IsReality && e.Revision == dna.Revision);
        }

        /// <summary>
        /// 記録に残っている版の番号の最大（今の版・履歴・実験・改良の記録）。元に戻して捨てた版の実験も数える。
        /// 元に戻したあとに同じ番号を使い直すと、捨てた版の実験が今の版の実験として扱われていた（2026-12-09）。
        /// </summary>
        public int UsedMaxRevision
        {
            get
            {
                int max = Current?.Revision ?? 0;
                foreach (var h in History) max = Math.Max(max, h.Revision);
                foreach (var e in Experiments) max = Math.Max(max, e.Revision);
                foreach (var n in RevisionNotes) max = Math.Max(max, n.Revision);
                return max;
            }
        }

        /// <summary>
        /// 新しい版 dna に、記録に残っている番号より大きい番号を付ける。親の版の番号はそのまま。
        /// 捨てた版の実験が残っていれば番号が飛ぶ。何も残っていなければ（実験する前に元に戻した）同じ番号を使う。
        /// </summary>
        public void Renumber(InventionDna dna)
        {
            if (dna == null) return;
            int used = UsedMaxRevision;
            if (dna.Revision <= used) dna.Revision = used + 1;
        }

        /// <summary>
        /// 今の版に至る版か（今の版・履歴にある版・履歴より古い版）。元に戻して捨てた版は false。
        /// 捨てた版の実験は、前の版との比べと公開に使わない。
        /// </summary>
        public bool InLineage(int revision)
        {
            if (Current != null && revision == Current.Revision) return true;
            if (History.Count == 0) return Current == null || revision < Current.Revision;
            if (History.Any(h => h.Revision == revision)) return true;
            return revision < History.Min(h => h.Revision);
        }

        public RevisionNote NoteFor(int revision) => RevisionNotes.Find(n => n.Revision == revision);

        /// <summary>
        /// res.NewDna の版を作った改良を記録する。request は利用者が頼んだ文（手動の調整では空）。
        /// 元に戻してから作り直した同じ番号の版は、前の記録を置き換える。
        /// </summary>
        public void RecordRevision(RevisionResult res, RevisionProposal proposal, string request, string at)
        {
            if (res?.NewDna == null) return;
            int rev = res.NewDna.Revision;
            RevisionNotes.RemoveAll(n => n.Revision >= rev);
            var note = new RevisionNote
            {
                Revision = rev,
                ParentRevision = res.NewDna.ParentRevision ?? rev - 1,
                Source = RevisionNote.NormalizeSource(proposal?.Source),
                Request = RevisionNote.Trunc((request ?? "").Trim(), RevisionNote.MaxRequestLength),
                Summary = RevisionNote.Trunc(proposal?.Summary, RevisionNote.MaxSummaryLength),
                At = at ?? "",
            };
            foreach (var c in res.Changes.Take(RevisionNote.MaxChanges))
                note.Changes.Add(new ChangeLine
                {
                    Label = RevisionNote.Trunc(c.Label, RevisionNote.MaxChangeText),
                    Before = RevisionNote.Trunc(c.Before, RevisionNote.MaxChangeText),
                    After = RevisionNote.Trunc(c.After, RevisionNote.MaxChangeText),
                });
            RevisionNotes.Add(note);
        }

        /// <summary>元に戻した版（とそれより後）の記録を消す。</summary>
        public void ForgetRevision(int revision) => RevisionNotes.RemoveAll(n => n.Revision >= revision);

        /// <summary>
        /// 版の一覧の「この版に戻す」（2026-12-14、SERVICE_READINESS 137）：選んだ版の中身で、今の版の次の版を作る。
        /// 今の版より後ろに足すだけなので、選んだ版より後の版も実験の記録も消えない（「元に戻す」で戻ることもできる）。
        /// 名前と外観は今のまま（名前は全部の版で同じ。外観は版を増やさずに変えるので、前の版の外観は記録ではない）。
        /// 今の決まりで検証し直し、通らなければ戻さない。戻せないときは null と理由を返す。版の番号は呼ぶ側が Renumber で付け直す。
        /// </summary>
        public RevisionResult BuildRestore(int revision, out string error)
        {
            error = null;
            if (Current == null) { error = "発明がありません"; return null; }
            if (revision == Current.Revision) { error = "今の版です"; return null; }
            var src = History.LastOrDefault(h => h != null && h.Revision == revision);
            if (src == null) { error = $"Rev.{revision} は残っていません"; return null; }
            var next = src.Clone();
            next.Id = Current.Id;
            next.Name = Current.Name;
            next.Appearance = Current.Appearance;
            next.Revision = Current.Revision + 1;
            next.ParentRevision = Current.Revision;
            var report = DnaJson.Parse(DnaJson.ToJson(next));
            if (!report.IsValid) { error = $"Rev.{revision} は今の決まりに合わないので戻せません：" + report.Errors.FirstOrDefault(); return null; }
            if (VersionCompare.SameDesign(Current, report.Dna)) { error = $"Rev.{revision} は今の版と同じ中身です"; return null; }
            var res = new RevisionResult { NewDna = report.Dna };
            res.Changes.AddRange(VersionCompare.Changes(Current, report.Dna));
            res.Warnings.AddRange(report.Warnings);
            return res;
        }
    }

    /// <summary>1つの版を作った改良の記録（公開ページの改良の履歴に使う）。音声そのものは残さない。</summary>
    public sealed class RevisionNote
    {
        public const int MaxRequestLength = 400, MaxSummaryLength = 120, MaxChanges = 12, MaxChangeText = 80;
        public static readonly string[] Sources = { "ai", "offline", "manual" };

        public int Revision;
        public int ParentRevision;
        /// <summary>ai（AI の改良案）/ offline（AI につながらないときの見本の改良）/ manual（画面で値・形・素材・手順を変えた）。</summary>
        public string Source = "manual";
        /// <summary>改良を頼んだ文。手動の調整では空。</summary>
        public string Request = "";
        public string Summary = "";
        public List<ChangeLine> Changes = new List<ChangeLine>();
        public string At = "";

        public static string NormalizeSource(string s) => Array.IndexOf(Sources, s) >= 0 ? s : "manual";
        public static string Trunc(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length > max ? s.Substring(0, max) : s;
    }

    public sealed class GalleryEntry
    {
        public string Id, Name, Category, UpdatedAt;
        /// <summary>分類タグの日本語（例：防護・安全）。</summary>
        public string TagsJa = "";
        /// <summary>分類タグの ID（S06 の絞り込み用）。</summary>
        public List<string> Tags = new List<string>();
        /// <summary>動作プログラムを持つか（S06 の印）。</summary>
        public bool HasProgram;
        public int Revision;
        public bool Tested;
    }

    /// <summary>ごみ箱の発明 1 件（保存した発明の一覧の「ごみ箱」に出す。2026-12-14、SERVICE_READINESS 131）。</summary>
    public sealed class TrashEntry
    {
        public string Id, Name, TagsJa = "";
        public int Revision;
        public DateTime DeletedAtUtc;
        /// <summary>ごみ箱に残る期限（削除から TrashDays 日。実際に消すのは、そのあとにアプリを開いたとき）。</summary>
        public DateTime KeepUntilUtc => DeletedAtUtc.AddDays(InventionRepository.TrashDays);
        /// <summary>残りの日数（切り上げ。削除したときは TrashDays）。</summary>
        public int DaysLeft(DateTime nowUtc) => Math.Max(0, (int)Math.Ceiling((KeepUntilUtc - nowUtc).TotalDays));
        /// <summary>真ん中に立体を出すための設計。</summary>
        public InventionDna Dna;
        /// <summary>ごみ箱のファイル（Restore が戻すもの）。</summary>
        public string TrashFile;
    }

    /// <summary>S06 ギャラリーのタグ絞り込み。</summary>
    public static class GalleryFilter
    {
        /// <summary>tag が null なら全件。並び（新しい順）は変えない。</summary>
        public static List<GalleryEntry> Apply(IEnumerable<GalleryEntry> entries, string tag) =>
            string.IsNullOrEmpty(tag) ? entries.ToList() : entries.Where(e => e.Tags.Contains(tag)).ToList();

        /// <summary>一覧に出てくるタグと件数（カタログの順。0件のタグは出さない）。</summary>
        public static List<(NamedOption tag, int count)> Counts(IEnumerable<GalleryEntry> entries)
        {
            var list = entries.ToList();
            return LabCatalog.Tags.Select(t => (t, list.Count(e => e.Tags.Contains(t.Id)))).Where(x => x.Item2 > 0).ToList();
        }
    }

    public interface IInventionRepository
    {
        void Save(SavedInvention invention);
        SavedInvention Load(string id, out string error);
        List<GalleryEntry> List();
        bool Delete(string id);
    }

    /// <summary>
    /// ローカルJSON保存（仕様24.2）。ファイル名は検証済み id のみから作り、任意パスを受け付けない。
    /// 1発明 = 1ファイル（現在版・履歴・実験記録）。
    /// </summary>
    public sealed class InventionRepository : IInventionRepository
    {
        public const int FileFormatVersion = 1;
        public const int MaxHistory = 30;
        public const int MaxExperiments = 50;
        readonly string _dir;

        // 一覧の読み込み結果を、ファイルの更新時刻と大きさごとに覚えておく。
        // 一覧を開くたびに全ファイル（履歴・実験記録つき）を読み直すと、Quest では 0.15 秒ほど止まるため。
        sealed class Cached { public DateTime Time; public long Size; public GalleryEntry Entry; public string Error; }
        readonly Dictionary<string, Cached> _listCache = new Dictionary<string, Cached>();

        public InventionRepository(string rootDirectory)
        {
            _dir = Path.Combine(rootDirectory, "inventions");
            Directory.CreateDirectory(_dir);
            Recover();
        }

        /// <summary>
        /// 書き込みの途中で止まった保存を直す（SafeFile.Recover）。読める .tmp は書き終えたいちばん新しい保存なので、それを本体にする。
        /// 無ければ本体を残し、本体も無ければ読める .bak を戻す（2026-12-03：前は .bak を先に戻して新しい .tmp を捨てていた）。
        /// </summary>
        void Recover()
        {
            var paths = Directory.GetFiles(_dir, "*.json.bak").Concat(Directory.GetFiles(_dir, "*.json.tmp"))
                .Select(f => f.Substring(0, f.Length - 4)).Distinct().ToList();
            foreach (var path in paths)
            {
                if (!DnaJson.IsSafeId(Path.GetFileNameWithoutExtension(path))) continue;
                try { SafeFile.Recover(path, Readable); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            try { PurgeTrash(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        static bool Readable(string file)
        {
            try { return JObject.Parse(File.ReadAllText(file)).Value<int?>("format") == FileFormatVersion; }
            catch (Exception e) when (e is JsonException || e is IOException) { return false; }
        }

        public string DirectoryPath => _dir;

        string PathFor(string id)
        {
            if (!DnaJson.IsSafeId(id)) throw new ArgumentException("不正な発明IDです: " + id);
            return Path.Combine(_dir, id + ".json");
        }

        public void Save(SavedInvention inv)
        {
            if (inv?.Current == null) throw new ArgumentNullException(nameof(inv));
            inv.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            var hist = new JArray();
            foreach (var h in inv.History.Skip(Math.Max(0, inv.History.Count - MaxHistory))) hist.Add(DnaJson.ToJObject(h));
            var exps = new JArray();
            foreach (var e in inv.Experiments.Skip(Math.Max(0, inv.Experiments.Count - MaxExperiments))) exps.Add(ResultToJson(e));
            var root = new JObject
            {
                ["format"] = FileFormatVersion,
                ["updatedAt"] = inv.UpdatedAt,
                ["current"] = DnaJson.ToJObject(inv.Current),
                ["history"] = hist,
                ["experiments"] = exps,
                ["requestText"] = RevisionNote.Trunc(inv.RequestText, RevisionNote.MaxRequestLength),
                ["designSource"] = inv.DesignSource ?? "",
                ["revisionNotes"] = new JArray(inv.RevisionNotes.Skip(Math.Max(0, inv.RevisionNotes.Count - MaxRevisionNotes)).Select(NoteToJson)),
                ["aiPlans"] = ProposedPlanJson.ToJson(inv.AiPlans),
            };
            // 途中で止まっても、元のファイルか新しいファイルのどちらかが必ず残る順で置き換える（起動時に Recover が戻す）
            SafeFile.Write(PathFor(inv.Current.Id), root.ToString(Formatting.Indented));
            _listCache.Remove(inv.Current.Id);
        }

        /// <summary>この ID の保存があるか。</summary>
        public bool Exists(string id) => DnaJson.IsSafeId(id) && File.Exists(Path.Combine(_dir, id + ".json"));

        /// <summary>
        /// この ID を新しい発明に使えないか：保存がある・ごみ箱にある（戻すことがある）・reserved が使用中と答える（公開に使った ID など）。
        /// 削除した発明の ID を使い直すと、同じ ID の公開ページが別の発明で上書きされるため（2026-12-03）。
        /// </summary>
        bool Taken(string id, Func<string, bool> reserved) => Exists(id) || InTrash(id) || (reserved?.Invoke(id) ?? false);

        /// <summary>ごみ箱に、この ID の発明があるか（ファイル名は「ID.削除した時刻.json」）。</summary>
        public bool InTrash(string id)
        {
            string trash = Path.Combine(_dir, "trash");
            return DnaJson.IsSafeId(id) && Directory.Exists(trash) && Directory.GetFiles(trash, id + ".*.json").Any(f => TrashId(f) == id);
        }

        /// <summary>ごみ箱のファイル名から発明 ID を取る（ID に「.」は入らない）。</summary>
        static string TrashId(string file)
        {
            string name = Path.GetFileName(file);
            int dot = name.IndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : "";
        }

        /// <summary>
        /// 新しく作った発明に、保存・ごみ箱・reserved（公開に使った ID）と重ならない ID を付ける
        /// （見本の設計図は ID が固定なので、2回目からは -2, -3 … を付ける）。どれとも重ならなければ、そのままの ID を返す。
        /// </summary>
        public string UniqueIdFor(string baseId, Func<string, bool> reserved = null)
        {
            if (!Taken(baseId, reserved)) return baseId;
            string stem = baseId.Length > 38 ? baseId.Substring(0, 38) : baseId;
            for (int i = 2; i < 10000; i++)
            {
                string id = $"{stem}-{i}";
                if (!Taken(id, reserved)) return id;
            }
            return stem + "-" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture).Substring(10);
        }

        public SavedInvention Load(string id, out string error)
        {
            error = null;
            string path;
            try { path = PathFor(id); } catch (ArgumentException e) { error = e.Message; return null; }
            if (!File.Exists(path)) { error = "保存データが見つかりません"; return null; }
            return LoadFile(path, out error);
        }

        /// <summary>保存のファイル 1 つを読む（ごみ箱のファイルも同じ形。2026-12-14）。</summary>
        SavedInvention LoadFile(string path, out string error)
        {
            error = null;
            JObject root;
            // 日時の文字列（実験の開始・改良の時刻）を日付に変えず、書いたままの文字列で読む
            try
            {
                using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(path))) { DateParseHandling = DateParseHandling.None })
                    root = JObject.Load(reader);
            }
            catch (Exception e) when (e is JsonException || e is IOException) { error = "保存データを読み込めません"; return null; }
            if (root.Value<int?>("format") != FileFormatVersion) { error = "保存データの形式が非対応です"; return null; }
            var cur = DnaJson.Parse(root["current"]?.ToString() ?? "");
            if (!cur.IsValid) { error = "保存データの検証に失敗: " + cur.Summary; return null; }
            var inv = new SavedInvention { Current = cur.Dna, UpdatedAt = root.Value<string>("updatedAt") ?? "" };
            // 依頼文と改良の記録は後から足した欄（無い・壊れている記録は空のまま読む。発明そのものは読める）
            inv.RequestText = RevisionNote.Trunc(StringOrEmpty(root["requestText"]), RevisionNote.MaxRequestLength);
            string src = StringOrEmpty(root["designSource"]);
            inv.DesignSource = src == "ai" || src == "offline" ? src : "";
            if (root["revisionNotes"] is JArray notes)
                foreach (var n in notes.OfType<JObject>().Take(MaxRevisionNotes))
                {
                    var note = NoteFromJson(n);
                    if (note != null && note.Revision <= inv.Current.Revision && inv.NoteFor(note.Revision) == null) inv.RevisionNotes.Add(note);
                }
            // AI の実験の案も後から足した欄（無い・読めない案は外す。発明そのものは読める）
            inv.AiPlans.AddRange(ProposedPlanJson.FromJson(root["aiPlans"]));
            if (root["history"] is JArray hist)
                foreach (var h in hist)
                {
                    var rep = DnaJson.Parse(h.ToString());
                    if (rep.IsValid) inv.History.Add(rep.Dna);
                }
            if (root["experiments"] is JArray exps)
                foreach (var e in exps.OfType<JObject>())
                {
                    var r = ResultFromJson(e);
                    if (r != null) inv.Experiments.Add(r);
                }
            return inv;
        }

        public List<GalleryEntry> List() => List(null);

        /// <summary>一覧。読み込めない記録（壊れた・検証を通らない DNA や動作プログラム）は出さず、skipped に「id：理由」を入れる。</summary>
        public List<GalleryEntry> List(List<string> skipped)
        {
            var list = new List<GalleryEntry>();
            var seen = new HashSet<string>();
            foreach (var file in Directory.GetFiles(_dir, "*.json"))
            {
                var id = Path.GetFileNameWithoutExtension(file);
                if (!DnaJson.IsSafeId(id)) continue;
                seen.Add(id);
                var info = new FileInfo(file);
                if (!_listCache.TryGetValue(id, out var c) || c.Time != info.LastWriteTimeUtc || c.Size != info.Length)
                {
                    c = new Cached { Time = info.LastWriteTimeUtc, Size = info.Length };
                    var inv = Load(id, out var err);
                    if (inv == null) c.Error = err;
                    else c.Entry = new GalleryEntry
                    {
                        Id = inv.Current.Id, Name = inv.Current.Name, Category = inv.Current.Category, TagsJa = LabCatalog.TagsJa(inv.Current.Tags), Tags = new List<string>(inv.Current.Tags), HasProgram = inv.Current.Program != null,
                        Revision = inv.Current.Revision, UpdatedAt = inv.UpdatedAt, Tested = inv.Tested,
                    };
                    _listCache[id] = c;
                }
                if (c.Entry == null) { skipped?.Add($"{id}：{c.Error}"); continue; }
                list.Add(Copy(c.Entry));
            }
            foreach (var gone in _listCache.Keys.Where(k => !seen.Contains(k)).ToList()) _listCache.Remove(gone);
            return list.OrderByDescending(e => e.UpdatedAt, StringComparer.Ordinal).ToList();
        }

        // 呼び出し側が一覧の項目を書き換えても、覚えている結果が変わらないように写しを渡す
        static GalleryEntry Copy(GalleryEntry e) => new GalleryEntry
        {
            Id = e.Id, Name = e.Name, Category = e.Category, UpdatedAt = e.UpdatedAt, TagsJa = e.TagsJa, Tags = new List<string>(e.Tags),
            HasProgram = e.HasProgram, Revision = e.Revision, Tested = e.Tested,
        };

        public bool Delete(string id)
        {
            _listCache.Remove(id ?? "");
            string path;
            try { path = PathFor(id); } catch (ArgumentException) { return false; }
            if (!File.Exists(path)) return false;
            // すぐには消さず、ごみ箱へ移す（TrashDays 日たったものを起動時に消す）
            try
            {
                string trash = Path.Combine(_dir, "trash");
                Directory.CreateDirectory(trash);
                File.Move(path, Path.Combine(trash, $"{id}.{DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture)}.json"));
            }
            catch (IOException) { File.Delete(path); }
            return true;
        }

        public const int TrashDays = 30;

        /// <summary>ごみ箱の中で TrashDays 日たったものを消す。日数は削除した時刻（ファイル名）から数える。</summary>
        void PurgeTrash()
        {
            string trash = Path.Combine(_dir, "trash");
            if (!Directory.Exists(trash)) return;
            var now = DateTime.UtcNow;
            foreach (var f in Directory.GetFiles(trash))
                if (now - DeletedAtUtc(f) > TimeSpan.FromDays(TrashDays)) File.Delete(f);
        }

        /// <summary>
        /// 削除した時刻（UTC）。ごみ箱のファイル名「ID.時刻.json」の時刻を使う（2026-12-03：前はファイルの更新日時、
        /// つまり最後に保存した日から数えていて、しばらく保存していない発明は削除した次の起動で消えていた）。
        /// 名前から読めないファイルだけ、更新日時を使う。
        /// </summary>
        public static DateTime DeletedAtUtc(string trashFile)
        {
            var parts = Path.GetFileName(trashFile).Split('.');
            if (parts.Length == 3 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks)
                && ticks > 0 && ticks <= DateTime.MaxValue.Ticks)
                return new DateTime(ticks, DateTimeKind.Utc);
            return File.GetLastWriteTimeUtc(trashFile);
        }

        /// <summary>
        /// ごみ箱の発明（新しく削除した順。2026-12-14、SERVICE_READINESS 131：前は戻す手段が無かった）。
        /// 同じ ID が何度も入っていれば、いちばん新しく削除したものだけを出す。読めないファイル、TrashDays 日を過ぎたもの（次の起動で消える）、
        /// 同じ ID の保存が今あるもの（戻したあとに残った、前に削除した分）は出さない。
        /// </summary>
        public List<TrashEntry> ListTrash()
        {
            var list = new List<TrashEntry>();
            string trash = Path.Combine(_dir, "trash");
            if (!Directory.Exists(trash)) return list;
            var now = DateTime.UtcNow;
            foreach (var f in Directory.GetFiles(trash, "*.json"))
            {
                string id = TrashId(f);
                if (!DnaJson.IsSafeId(id) || Exists(id)) continue;
                var at = DeletedAtUtc(f);
                if (now - at > TimeSpan.FromDays(TrashDays)) continue;
                var inv = LoadFile(f, out _);
                if (inv == null || inv.Current.Id != id) continue;
                list.Add(new TrashEntry
                {
                    Id = id, Name = inv.Current.Name, TagsJa = LabCatalog.TagsJa(inv.Current.Tags), Revision = inv.Current.Revision,
                    DeletedAtUtc = at, Dna = inv.Current, TrashFile = f,
                });
            }
            return list.GroupBy(e => e.Id).Select(g => g.OrderByDescending(e => e.DeletedAtUtc).First())
                .OrderByDescending(e => e.DeletedAtUtc).ToList();
        }

        /// <summary>
        /// ごみ箱の発明を、保存した発明に戻す（ListTrash に出るもの。改良の履歴と実験の記録も戻る）。
        /// 同じ ID の保存があるときは戻さない（新しい発明にはごみ箱の ID を使わないので、ふつうは起きない）。
        /// </summary>
        public bool Restore(string id, out string error)
        {
            error = null;
            if (!DnaJson.IsSafeId(id)) { error = "不正な発明IDです"; return false; }
            if (Exists(id)) { error = "同じ ID の発明が保存されています"; return false; }
            var e = ListTrash().FirstOrDefault(x => x.Id == id);
            if (e == null) { error = "ごみ箱に見つかりません"; return false; }
            try { File.Move(e.TrashFile, PathFor(id)); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { error = ex.Message; return false; }
            _listCache.Remove(id);
            return true;
        }

        /// <summary>複製用の新しい安全なIDを作る（保存・ごみ箱・reserved と重ならない）。</summary>
        public string NewCopyId(string baseId, Func<string, bool> reserved = null)
        {
            string stem = baseId.Length > 36 ? baseId.Substring(0, 36) : baseId;
            for (int i = 2; i < 1000; i++)
            {
                string id = $"{stem}-copy{i}";
                if (!Taken(id, reserved)) return id;
            }
            return stem + "-" + DateTime.Now.Ticks.ToString(CultureInfo.InvariantCulture).Substring(10);
        }

        // ---- 実験記録（テレメトリ, 仕様9.2）。発話や音声は保存しない ----
        public static JObject ResultToJson(RainExperimentResult r)
        {
            var c = r.Config;
            return new JObject
            {
                ["experimentId"] = r.ExperimentId, ["inventionId"] = r.InventionId, ["revision"] = r.Revision, ["modelVersion"] = r.ModelVersion,
                ["mode"] = c.Mode, ["environment"] = r.Environment, ["seed"] = c.Seed, ["startTime"] = r.StartTime,
                ["durationSec"] = c.DurationSec,
                ["conditions"] = new JObject
                {
                    ["rainIntensity"] = c.RainIntensity, ["windSpeed"] = c.WindSpeed, ["windDirectionDeg"] = c.WindDirectionDeg,
                    ["obstacleCount"] = c.ObstacleCount, ["payloadKg"] = c.PayloadKg, ["targetDistance"] = c.TargetDistance,
                },
                ["metrics"] = new JObject
                {
                    ["wetnessScore"] = Math.Round(r.WetnessScore, 3), ["coverageRatio"] = Math.Round(r.CoverageRatio, 4),
                    ["dropsTotal"] = r.DropsTotal, ["baselineHits"] = r.BaselineHits, ["deviceHits"] = r.DeviceHits, ["blocked"] = r.Blocked,
                    ["headHits"] = r.HeadHits, ["upperHits"] = r.UpperHits, ["lowerHits"] = r.LowerHits,
                    ["energyWh"] = r.EnergyWh.HasValue ? new JValue(Math.Round(r.EnergyWh.Value, 4)) : JValue.CreateNull(),
                    ["driftM"] = Math.Round(r.DriftM, 3),
                    ["runtimeMin"] = Opt(r.RuntimeMinutes, 2), ["runtimeMinLow"] = Opt(r.RuntimeMinutesMin, 2), ["runtimeMinHigh"] = Opt(r.RuntimeMinutesMax, 2),
                    ["powerW"] = Opt(r.PowerW, 2), ["powerWLow"] = Opt(r.PowerWMin, 2), ["powerWHigh"] = Opt(r.PowerWMax, 2),
                    ["massKg"] = Opt(r.MassKg, 3), ["windForceN"] = Opt(r.WindForceN, 3), ["canHoldPosition"] = r.CanHoldPosition,
                },
                ["items"] = new JArray(r.Metrics.Select(x => new JObject
                {
                    ["key"] = x.Key, ["labelJa"] = x.LabelJa, ["value"] = Math.Round(x.Value, 4), ["unit"] = x.Unit,
                    ["format"] = x.Format, ["lowerIsBetter"] = x.LowerIsBetter, ["primary"] = x.Primary,
                })),
                ["passed"] = r.Passed.HasValue ? new JValue(r.Passed.Value) : JValue.CreateNull(),
                // 組み立て式の実験は条件が実験計画にしかないため、計画も残す（読み込み時に検証する）
                ["plan"] = r.IsScenarioLab && r.Plan != null ? ExperimentPlanJson.ToJObject(r.Plan) : null,
                ["criteria"] = r.Criteria ?? "",
                ["notes"] = new JArray(r.Limits.Concat(r.Assumptions).Take(10)),
                ["limitCount"] = r.Limits.Count,
                // 動作プログラムの発火の記録（S05 のタイムライン）。長くなりすぎないよう先頭 120 件
                ["timeline"] = r.Timeline.Count > 0 ? new JArray(r.Timeline.Take(120)) : null,
                // 結果の画面で計算し直した偶然の幅と係数の幅（2026-12-07。計算していなければ null）
                ["recheck"] = RecheckJson.ToJson(r),
            };
        }

        static string Trunc(string s, int max) => string.IsNullOrEmpty(s) ? "" : s.Length > max ? s.Substring(0, max) : s;

        static string StringOrEmpty(JToken t) => t != null && t.Type == JTokenType.String ? t.Value<string>() : "";

        public const int MaxRevisionNotes = 40;

        static JObject NoteToJson(RevisionNote n) => new JObject
        {
            ["revision"] = n.Revision, ["parentRevision"] = n.ParentRevision, ["source"] = n.Source,
            ["request"] = n.Request ?? "", ["summary"] = n.Summary ?? "", ["at"] = n.At ?? "",
            ["changes"] = new JArray(n.Changes.Take(RevisionNote.MaxChanges).Select(c => new JObject { ["label"] = c.Label ?? "", ["before"] = c.Before ?? "", ["after"] = c.After ?? "" })),
        };

        /// <summary>形が合わない記録は null（その版の記録なしとして扱う）。</summary>
        static RevisionNote NoteFromJson(JObject o)
        {
            if (o["revision"]?.Type != JTokenType.Integer) return null;
            int rev = o.Value<int>("revision");
            if (rev < 2 || rev > 100000) return null;
            string src = StringOrEmpty(o["source"]);
            if (Array.IndexOf(RevisionNote.Sources, src) < 0) return null;
            int parent = o["parentRevision"]?.Type == JTokenType.Integer ? o.Value<int>("parentRevision") : rev - 1;
            var note = new RevisionNote
            {
                Revision = rev, ParentRevision = parent > 0 && parent < rev ? parent : rev - 1, Source = src,
                Request = RevisionNote.Trunc(StringOrEmpty(o["request"]), RevisionNote.MaxRequestLength),
                Summary = RevisionNote.Trunc(StringOrEmpty(o["summary"]), RevisionNote.MaxSummaryLength),
                At = Trunc(StringOrEmpty(o["at"]), 32),
            };
            if (o["changes"] is JArray changes)
                foreach (var c in changes.OfType<JObject>().Take(RevisionNote.MaxChanges))
                    note.Changes.Add(new ChangeLine
                    {
                        Label = RevisionNote.Trunc(StringOrEmpty(c["label"]), RevisionNote.MaxChangeText),
                        Before = RevisionNote.Trunc(StringOrEmpty(c["before"]), RevisionNote.MaxChangeText),
                        After = RevisionNote.Trunc(StringOrEmpty(c["after"]), RevisionNote.MaxChangeText),
                    });
            return note;
        }

        static JToken Opt(float? v, int digits) => v.HasValue ? new JValue(Math.Round(v.Value, digits)) : JValue.CreateNull();

        static RainExperimentResult ResultFromJson(JObject o)
        {
            try
            {
                var cond = (JObject)o["conditions"];
                var m = (JObject)o["metrics"];
                string env = o.Value<string>("environment") ?? LabEnvironments.RainLab;
                var cfg = new RainExperimentConfig
                {
                    Mode = o.Value<string>("mode"), Seed = o.Value<int>("seed"), DurationSec = o.Value<float>("durationSec"),
                    Environment = env,
                    RainIntensity = cond.Value<float>("rainIntensity"), WindSpeed = cond.Value<float>("windSpeed"),
                    WindDirectionDeg = cond.Value<float>("windDirectionDeg"),
                    ObstacleCount = cond.Value<int?>("obstacleCount") ?? 4, PayloadKg = cond.Value<float?>("payloadKg") ?? 5f,
                    TargetDistance = cond.Value<float?>("targetDistance") ?? 7f,
                }.Clamped();
                ExperimentPlan plan = null;
                if (env == LabEnvironments.ScenarioLab)
                {
                    var rep = ExperimentPlanJson.Parse(o["plan"]?.ToString(Formatting.None) ?? "");
                    if (!rep.IsValid) return null;
                    plan = rep.Plan;
                }
                else if (!LabEnvironments.IsValid(env)) return null;
                var res = new RainExperimentResult
                {
                    Environment = env,
                    ExperimentId = o.Value<string>("experimentId"), InventionId = o.Value<string>("inventionId"),
                    Revision = o.Value<int>("revision"), Config = cfg, StartTime = o.Value<string>("startTime"),
                    WetnessScore = m.Value<float>("wetnessScore"), CoverageRatio = m.Value<float>("coverageRatio"),
                    DropsTotal = m.Value<int>("dropsTotal"), BaselineHits = m.Value<int>("baselineHits"),
                    DeviceHits = m.Value<int>("deviceHits"), Blocked = m.Value<int>("blocked"),
                    HeadHits = m.Value<int>("headHits"), UpperHits = m.Value<int>("upperHits"), LowerHits = m.Value<int>("lowerHits"),
                    EnergyWh = m.Value<float?>("energyWh"), DriftM = m.Value<float>("driftM"),
                    RuntimeMinutes = m.Value<float?>("runtimeMin"), RuntimeMinutesMin = m.Value<float?>("runtimeMinLow"),
                    RuntimeMinutesMax = m.Value<float?>("runtimeMinHigh"), PowerW = m.Value<float?>("powerW"),
                    PowerWMin = m.Value<float?>("powerWLow"), PowerWMax = m.Value<float?>("powerWHigh"),
                    MassKg = m.Value<float?>("massKg"), WindForceN = m.Value<float?>("windForceN"),
                    CanHoldPosition = m.Value<bool?>("canHoldPosition") ?? true,
                    // 合格の基準が無い実験は、前は不合格で保存していた（2026-12-27、D-120）
                    Passed = o.Value<string>("criteria") == ScenarioRunner.NoCriteria ? null : o.Value<bool?>("passed"), Criteria = o.Value<string>("criteria") ?? "",
                    Plan = plan, Scenario = plan?.Scenario ?? "",
                };
                if (o["items"] is JArray items)
                    foreach (var it in items.OfType<JObject>())
                    {
                        string key = it.Value<string>("key"), fmt = it.Value<string>("format") ?? "0.00";
                        if (string.IsNullOrEmpty(key) || key.Length > 40 || fmt.Length > 8 || fmt.Trim('0', '.').Length > 0) continue; // 書式は 0 と . のみ許可
                        float v = it.Value<float>("value");
                        if (float.IsNaN(v) || float.IsInfinity(v)) continue;
                        res.Metrics.Add(new ExperimentMetric
                        {
                            Key = key, LabelJa = Trunc(it.Value<string>("labelJa"), 40), Value = v, Unit = Trunc(it.Value<string>("unit"), 8),
                            Format = fmt, LowerIsBetter = it.Value<bool?>("lowerIsBetter") ?? true, Primary = it.Value<bool?>("primary") ?? true,
                        });
                    }
                // notes の先頭 limitCount 件が「制限」（改善案の判定に使う）、残りが「計算の前提」（結果の画面と公開ページに出す）
                int limits = o.Value<int?>("limitCount") ?? 0;
                if (o["notes"] is JArray notes)
                {
                    foreach (var n in notes.Take(limits)) { var t = n.Value<string>(); if (!string.IsNullOrEmpty(t)) res.Limits.Add(Trunc(t, 160)); }
                    foreach (var n in notes.Skip(limits)) { var t = n.Type == JTokenType.String ? n.Value<string>() : null; if (!string.IsNullOrEmpty(t)) res.Assumptions.Add(Trunc(t, 160)); }
                }
                if (o["timeline"] is JArray tl)
                    foreach (var n in tl.Take(120)) if (n.Type == JTokenType.String) res.Timeline.Add(Trunc(n.Value<string>(), 120));
                res.ModelVersion = o.Value<int?>("modelVersion") ?? 0;
                RecheckJson.Read(o["recheck"], res);
                return res;
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>AI の実験の案（題・狙い・計画）の保存の形。発明の保存と、承認待ちの設計の保存で使う。</summary>
    public static class ProposedPlanJson
    {
        /// <summary>保存する案の上限（設計と一緒に届く 3 件と、頼み直した 3 件）。</summary>
        public const int MaxSaved = ProxyProtocol.MaxPlans * 2;

        public static JArray ToJson(IEnumerable<ProposedPlan> plans) =>
            new JArray((plans ?? Enumerable.Empty<ProposedPlan>()).Where(p => p?.Plan != null).Take(MaxSaved)
                .Select(p => new JObject { ["title"] = p.Title ?? "", ["aim"] = p.Aim ?? "", ["plan"] = ExperimentPlanJson.ToJObject(p.Plan) }));

        /// <summary>
        /// 保存した案を読む。計画の形の検証（ExperimentPlanJson.Parse）を通らない案は外す。
        /// 設計に合うかは、候補にするときに今の設計で確かめる（PlanCandidates.Build）。文は書式のタグとして読まれないようにする。
        /// </summary>
        public static List<ProposedPlan> FromJson(JToken t)
        {
            var list = new List<ProposedPlan>();
            if (!(t is JArray arr)) return list;
            foreach (var item in arr.OfType<JObject>().Take(MaxSaved))
            {
                if (!(item["plan"] is JObject plan)) continue;
                var r = ExperimentPlanJson.Parse(plan.ToString(Formatting.None));
                if (!r.IsValid) continue;
                list.Add(new ProposedPlan { Title = Clip(item["title"], 40), Aim = Clip(item["aim"], 120), Plan = r.Plan });
            }
            return list;
        }

        static string Clip(JToken t, int n)
        {
            string s = t != null && t.Type == JTokenType.String ? (string)t : "";
            return PlainText.Of(s.Length > n ? s.Substring(0, n) : s);
        }
    }

    /// <summary>
    /// 承認を待っている設計（設計の確認の画面）を、アプリが止まっても残す（2026-12-09、SERVICE_READINESS 132）。
    /// AI の設計は時間と利用料がかかるので、承認するか新しく設計を頼むまで 1 件だけ置く。
    /// 発明の一覧に出ないよう、保存した発明のフォルダ（inventions）の外に置く。
    /// </summary>
    public static class PendingDesignStore
    {
        public const string FileName = "pending_design.json";
        public const int FormatVersion = 1;

        public static string PathIn(string root) => Path.Combine(root, FileName);

        /// <summary>承認待ちの設計を書く（途中で止まっても、前の内容か新しい内容のどちらかが残る）。</summary>
        public static void Save(string root, DesignOutcome outcome, string request)
        {
            if (string.IsNullOrEmpty(root) || outcome?.Dna == null) return;
            var o = new JObject
            {
                ["format"] = FormatVersion,
                ["savedAt"] = LabClock.NowIso(),
                ["request"] = Trunc(request, RequestRules.MaxRequestLength),
                ["source"] = outcome.Source == "ai" ? "ai" : "offline",
                ["message"] = Trunc(outcome.Message, 200),
                ["designPoints"] = new JArray((outcome.DesignPoints ?? new List<string>()).Take(4)),
                // 実験の案を頼んでいる途中で止まったら、戻ったときに頼み直す
                ["plansLater"] = outcome.PlansLater && outcome.Plans.Count == 0,
                ["plans"] = ProposedPlanJson.ToJson(outcome.Plans),
                ["planErrors"] = new JArray((outcome.PlanErrors ?? new List<string>()).Take(6)),
                ["dna"] = DnaJson.ToJObject(outcome.Dna),
            };
            SafeFile.Write(PathIn(root), o.ToString(Formatting.Indented));
        }

        /// <summary>
        /// 承認待ちの設計を読む。無い・読めない・設計の検証を通らないときは null（その設計は使わない）。
        /// 文は書式のタグとして読まれないようにする。
        /// </summary>
        public static DesignOutcome Load(string root, out string request)
        {
            request = "";
            if (string.IsNullOrEmpty(root)) return null;
            string path = PathIn(root);
            try { SafeFile.Recover(path, Readable); } catch (IOException) { }
            if (!File.Exists(path)) return null;
            JObject o;
            try { o = Read(path); }
            catch (Exception e) when (e is JsonException || e is IOException) { return null; }
            if (o.Value<int?>("format") != FormatVersion) return null;
            var rep = DnaJson.Parse(o["dna"]?.ToString() ?? "");
            if (!rep.IsValid) return null;
            request = Text(o["request"], RequestRules.MaxRequestLength);
            var outcome = new DesignOutcome
            {
                Status = DesignStatus.Success, Dna = rep.Dna, Report = rep,
                Source = Text(o["source"], 10) == "ai" ? "ai" : "offline",
                Message = Text(o["message"], 200),
                PlansLater = o.Value<bool?>("plansLater") ?? false,
            };
            if (o["designPoints"] is JArray pts) outcome.DesignPoints.AddRange(pts.Select(x => Text(x, 120)).Where(x => x.Length > 0).Take(4));
            if (o["planErrors"] is JArray errs) outcome.PlanErrors.AddRange(errs.Select(x => Text(x, 200)).Where(x => x.Length > 0).Take(6));
            outcome.Plans.AddRange(ProposedPlanJson.FromJson(o["plans"]));
            return outcome;
        }

        /// <summary>承認待ちの設計を消す（承認して組み立てた・新しく設計を頼んだ）。</summary>
        public static void Clear(string root)
        {
            if (string.IsNullOrEmpty(root)) return;
            string path = PathIn(root);
            foreach (var f in new[] { path, path + ".tmp", path + ".bak" })
                try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        // 日時の文字列を日付に変えず、書いたままの文字列で読む（発明の保存と同じ）
        static JObject Read(string path)
        {
            using (var reader = new JsonTextReader(new StringReader(File.ReadAllText(path))) { DateParseHandling = DateParseHandling.None })
                return JObject.Load(reader);
        }

        static bool Readable(string path)
        {
            try { return Read(path).Value<int?>("format") == FormatVersion; }
            catch (Exception) { return false; }
        }

        static string Trunc(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n) : s;

        static string Text(JToken t, int n) => PlainText.Of(Trunc(t != null && t.Type == JTokenType.String ? (string)t : "", n));
    }
}
