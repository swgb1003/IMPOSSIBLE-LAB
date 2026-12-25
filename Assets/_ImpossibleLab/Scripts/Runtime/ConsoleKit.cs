using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ImpossibleLab
{
    /// <summary>ボタンの種類。Primary は画面に1つ（右下の主役）、Warm は改良案の採用だけ。</summary>
    /// <summary>Danger：取り消せない操作（赤い枠）。</summary>
    public enum ConKind { Normal, Primary, Warm, On, Quiet, Danger }

    /// <summary>
    /// 輪の計器コンソールの部品（docs/design/console6.js の Unity 版）。
    /// 座標は設計図と同じ 1600×900、左上が原点。文字の y は基線（ベースライン）。
    /// 重なりの順：図形 → 押せる部品 → 明滅する図形 → 文字。
    /// 部品は作り直しのたびに捨てずに使い回す（<see cref="Clear"/> で使い始め、<see cref="Finish"/> で余りを隠す）。
    /// Quest では、画面を変えるたびに数百個の部品を作って壊すと 0.1〜0.3 秒止まるため。
    /// </summary>
    public sealed class ConsoleLayer
    {
        public const float W = 1600f, H = 900f;
        /// <summary>計器の中心と、1 m の長さ（px）。</summary>
        public static readonly Vector2 C = new Vector2(800f, 372f);
        public const float M = 140f;
        /// <summary>左右の板の位置と幅。</summary>
        public const float LX = 28f, RX = 1118f, PW = 454f;

        public readonly RectTransform Root;
        public VecGraphic G { get; private set; }
        public VecGraphic Ghost { get; private set; }
        readonly RectTransform _fx, _hits, _texts;

        /// <summary>使い回す部品の置き場。種類ごとに、作った順に並べておき、前から順に使う。</summary>
        sealed class Pool<T> where T : class
        {
            readonly Transform _parent;
            readonly System.Func<Transform, T> _create;
            readonly System.Func<T, GameObject> _go;
            readonly List<T> _items = new List<T>();
            int _used;
            public Pool(Transform parent, System.Func<Transform, T> create, System.Func<T, GameObject> go) { _parent = parent; _create = create; _go = go; }
            public void Begin() => _used = 0;
            public T Take()
            {
                T it;
                if (_used < _items.Count) { it = _items[_used]; var g = _go(it); if (!g.activeSelf) g.SetActive(true); }
                else { it = _create(_parent); _items.Add(it); }
                _used++;
                return it;
            }
            public void End() { for (int i = _used; i < _items.Count; i++) { var g = _go(_items[i]); if (g.activeSelf) g.SetActive(false); } }
        }

        sealed class BtnSlot { public VecGraphic G; public Button B; public TextMeshProUGUI Label; }
        sealed class HitSlot { public Image I; public Button B; }

        readonly Pool<TextMeshProUGUI> _textPool;
        readonly Pool<BtnSlot> _btnPool, _triPool;
        readonly Pool<HitSlot> _hitPool;
        readonly Pool<TMP_InputField> _inputPool;
        readonly Pool<VecGraphic> _fxPool;

        public ConsoleLayer(Transform parent)
        {
            Root = UiKit.Rect("Console", parent); UiKit.Stretch(Root);
            var bg = UiKit.Image("Bg", Root, LabTheme.ConBg, raycast: true); UiKit.Stretch(bg.rectTransform);
            G = NewGraphic("Shapes", Root);
            _fx = UiKit.Rect("Fx", Root); UiKit.Stretch(_fx);
            _hits = UiKit.Rect("Hits", Root); UiKit.Stretch(_hits);
            Ghost = NewGraphic("Ghost", Root);
            Ghost.gameObject.AddComponent<ConsolePulse>();
            _texts = UiKit.Rect("Texts", Root); UiKit.Stretch(_texts);

            // 押せる部品は種類ごとの入れ物に分ける。重なったときは後の入れ物が上（行の当たり判定 → ボタン → 三角 → 入力欄）
            var rows = UiKit.Rect("Rows", _hits); UiKit.Stretch(rows);
            var btns = UiKit.Rect("Buttons", _hits); UiKit.Stretch(btns);
            var tris = UiKit.Rect("Tris", _hits); UiKit.Stretch(tris);
            var inputs = UiKit.Rect("Inputs", _hits); UiKit.Stretch(inputs);

            _textPool = new Pool<TextMeshProUGUI>(_texts, tr => UiKit.Text(tr, "", LabTheme.ConMinFont, LabTheme.ConInk), t => t.gameObject);
            _btnPool = new Pool<BtnSlot>(btns, tr =>
            {
                var g = NewGraphic("Btn", tr, raycast: true);
                var b = g.gameObject.AddComponent<Button>();
                g.gameObject.AddComponent<UiFeedback>();
                var t = UiKit.Text(g.transform, "", LabTheme.ConMinFont, LabTheme.ConInk, bold: true, align: TextAlignmentOptions.Center, name: "Label");
                t.textWrappingMode = TextWrappingModes.NoWrap;
                UiKit.Stretch(t.rectTransform, 12f, 12f, 0f, 0f);
                return new BtnSlot { G = g, B = b, Label = t };
            }, x => x.G.gameObject);
            _triPool = new Pool<BtnSlot>(tris, tr =>
            {
                var g = NewGraphic("Tri", tr, raycast: true);
                g.gameObject.AddComponent<UiFeedback>();
                return new BtnSlot { G = g, B = g.gameObject.AddComponent<Button>() };
            }, x => x.G.gameObject);
            _hitPool = new Pool<HitSlot>(rows, tr =>
            {
                var img = UiKit.Image("Hit", tr, LabTheme.ConCy, raycast: true);
                var btn = img.gameObject.AddComponent<Button>();
                img.gameObject.AddComponent<UiFeedback>();
                btn.targetGraphic = img;
                var cb = btn.colors;
                // 行：レイを当てると水色の地がはっきり出る。押すとさらに濃く
                cb.normalColor = new Color(1f, 1f, 1f, 0f);
                cb.highlightedColor = VecGraphic.Soft(Color.white, 0.16f);
                cb.selectedColor = cb.normalColor;
                cb.pressedColor = VecGraphic.Soft(Color.white, 0.3f);
                cb.disabledColor = cb.normalColor;
                cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f;
                btn.colors = cb;
                return new HitSlot { I = img, B = btn };
            }, x => x.I.gameObject);
            _inputPool = new Pool<TMP_InputField>(inputs, tr =>
            {
                var input = UiKit.Input(tr, "", 0, null);
                input.GetComponent<Image>().color = LabTheme.ConWell;
                input.pointSize = 20f;
                input.textComponent.fontSize = 20f; input.textComponent.color = LabTheme.ConInk;
                if (input.placeholder is TMP_Text ph) { ph.fontSize = 19f; ph.color = LabTheme.ConMut; ph.fontStyle = FontStyles.Normal; ph.alpha = 1f; }
                var area = input.textViewport; if (area != null) UiKit.Stretch(area, 14f, 14f, 4f, 4f);
                return input;
            }, x => x.gameObject);
            _fxPool = new Pool<VecGraphic>(_fx, tr => NewGraphic("LiveArc", tr), x => x.gameObject);
        }

        // 真ん中の列に置く画像（試作品の立体の写し）。図形の上、押せる部品と文字の下。触れて動かすと drag に動いた量（px）を渡す
        RawImage _winImg;
        ConsoleDrag _winDrag;
        bool _winUsed;
        bool _dirsShown; // 前後左右の文字を、この作り直しで置いたか

        /// <summary>設計図の座標の四角に画像を置く。押したまま動かすと、動いた量（px・右と上が正）を drag に渡す。</summary>
        public void Window(Texture tex, float x, float y, float w, float h, System.Action<Vector2> drag)
        {
            if (_winImg == null)
            {
                _winImg = new GameObject("Window", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                _winImg.transform.SetParent(Root, false);
                _winImg.transform.SetSiblingIndex(G.transform.GetSiblingIndex() + 1);
                _winImg.raycastTarget = true;
                _winDrag = _winImg.gameObject.AddComponent<ConsoleDrag>();
            }
            _winUsed = true;
            if (!_winImg.gameObject.activeSelf) _winImg.gameObject.SetActive(true);
            Place(_winImg.rectTransform, x, y, w, h);
            if (_winImg.texture != tex) _winImg.texture = tex;
            _winDrag.Moved = drag;
        }

        /// <summary>作り直しを始める。部品は消さずに、前から順に使い直す。</summary>
        public void Clear()
        {
            _winUsed = false; _dirsShown = false;
            Plates.Clear(); Hidden.Clear(); Heads.Clear(); Overfull.Clear(); Paged.Clear();
            G.BeginShapes(); Ghost.BeginShapes();
            _textPool.Begin(); _btnPool.Begin(); _triPool.Begin(); _hitPool.Begin(); _inputPool.Begin(); _fxPool.Begin();
            // 押したボタンが選ばれたまま別の場所で使い直されると色が残るので、選択を外す（入力中の欄はそのまま）
            var es = EventSystem.current;
            var sel = es != null ? es.currentSelectedGameObject : null;
            if (sel != null && sel.GetComponent<TMP_InputField>() == null && sel.transform.IsChildOf(Root)) es.SetSelectedGameObject(null);
        }

        /// <summary>作り直しの終わり。使わなかった部品を隠し、図形が前と違うときだけ描き直す。</summary>
        public void Finish()
        {
            _textPool.End(); _btnPool.End(); _triPool.End(); _hitPool.End(); _inputPool.End(); _fxPool.End();
            if (_winImg != null && _winImg.gameObject.activeSelf != _winUsed) _winImg.gameObject.SetActive(_winUsed);
            G.EndShapes(); Ghost.EndShapes();
        }

        static VecGraphic NewGraphic(string name, Transform parent, bool raycast = false)
        {
            var rt = UiKit.Rect(name, parent); UiKit.Stretch(rt);
            var g = rt.gameObject.AddComponent<VecGraphic>();
            g.raycastTarget = raycast;
            return g;
        }

        /// <summary>設計図の座標（左上原点）に四角を置く。</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static Vector2 Pol(float r, float deg) => VecGraphic.Polar(C, r, deg);
        static Color A(Color c, float a) => VecGraphic.Soft(c, a);

        // ---------------- 文字 ----------------
        /// <summary>1行の文字。anchor：-1 左、0 中央、+1 右。y は基線。</summary>
        public TextMeshProUGUI T(float x, float y, string text, float size = 18f, Color? fill = null, bool bold = false, int anchor = -1, bool halo = false)
        {
            size = Mathf.Max(size, LabTheme.ConMinFont);
            var t = NewText(text, size, fill ?? LabTheme.ConInk, bold,
                anchor < 0 ? TextAlignmentOptions.BaselineLeft : anchor == 0 ? TextAlignmentOptions.Baseline : TextAlignmentOptions.BaselineRight, halo);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(anchor < 0 ? 0f : anchor == 0 ? 0.5f : 1f, 0.5f);
            rt.sizeDelta = new Vector2(8f, size * 1.4f);
            rt.anchoredPosition = new Vector2(x, -y);
            return t;
        }

        /// <summary>使い回す文字の部品を取り出し、前に使ったときの設定を全部入れ直す（同じ値なら TMP は作り直さない）。</summary>
        TextMeshProUGUI NewText(string text, float size, Color color, bool bold, TextAlignmentOptions align, bool halo)
        {
            var t = _textPool.Take();
            var font = bold && LabTheme.FontBold != null ? LabTheme.FontBold : LabTheme.Font;
            t.font = font;
            var mat = halo ? Halo(font) : null;
            if (font != null) t.fontSharedMaterial = mat != null ? mat : font.material;
            t.fontSize = size;
            t.fontStyle = FontStyles.Normal;
            t.characterSpacing = 0f;
            t.color = color;
            t.alignment = align;
            t.text = text ?? "";
            return t;
        }

        /// <summary>1行の文字（左寄せ）。名前と同じく切らない：幅 w に入らなければ字を少し小さくし、2 行まで折り返す（<see cref="Name"/>）。</summary>
        public TextMeshProUGUI TLine(float x, float y, float w, string text, float size = 17f, Color? fill = null, bool bold = false) =>
            Name(x, y, w, text, size, fill, bold);

        /// <summary>折り返す文字（枠の左上から）。… で切らない：入りきらない分は枠の下へはみ出す（通し検証が重なりとして見つける）。</summary>
        public TextMeshProUGUI TBox(float x, float y, float w, float h, string text, float size = 17f, Color? fill = null, bool bold = false)
        {
            size = Mathf.Max(size, LabTheme.ConMinFont);
            // 語の途中で折り返さないよう、語の切れ目に改行を入れる（実際の幅で測って折り返す。TextMeshPro は漢字・かなのどこでも折り返すため）
            text = string.Join("\n", Lines(text, w, size, bold));
            var t = NewText(text, size, fill ?? LabTheme.ConInk, bold, TextAlignmentOptions.TopLeft, false);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }

        // ---------------- 切らない文字（2026-12-20） ----------------
        // 名前・理由・説明は … で切らない。入らないときは字を少し小さくし、語の切れ目で折り返す。

        /// <summary>行の間隔（字の大きさに掛ける）。</summary>
        public const float Lead = 1.3f;

        /// <summary>最後に <see cref="Name"/>・<see cref="Para"/> で置いた文字の行数・字の大きさ・最後の行の基線。</summary>
        public int LastLines { get; private set; }
        public float LastSize { get; private set; }
        public float LastBaseline { get; private set; }

        // 測るだけの文字（画面には出さない）。測った幅は覚えておく（Quest で画面を作り直すたびに測り直さない）
        TextMeshProUGUI _meter;
        readonly Dictionary<(string, float, bool), float> _widths = new Dictionary<(string, float, bool), float>();

        TextMeshProUGUI Meter(float size, bool bold)
        {
            if (_meter == null)
            {
                _meter = UiKit.Text(Root, "", LabTheme.ConMinFont, LabTheme.ConInk, name: "Meter");
                _meter.textWrappingMode = TextWrappingModes.NoWrap;
                _meter.overflowMode = TextOverflowModes.Overflow;
                _meter.alignment = TextAlignmentOptions.TopLeft;
                _meter.raycastTarget = false;
                _meter.enabled = false;
            }
            var font = bold && LabTheme.FontBold != null ? LabTheme.FontBold : LabTheme.Font;
            if (font != null && _meter.font != font) _meter.font = font;
            _meter.fontSize = size;
            _meter.fontStyle = FontStyles.Normal;
            _meter.characterSpacing = 0f;
            _meter.lineSpacing = 0f;
            return _meter;
        }

        /// <summary>1行に並べたときの幅（設計図の px）。置かずに測る。</summary>
        public float Width(string text, float size, bool bold = false)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            var key = (text, size, bold);
            if (_widths.TryGetValue(key, out float w)) return w;
            w = Meter(size, bold).GetPreferredValues(text).x;
            if (_widths.Count > 4000) _widths.Clear();
            _widths[key] = w;
            return w;
        }

        /// <summary>改行を入れた文を <see cref="TBox"/> で置いたときの高さ（設計図の px）。置かずに測る。</summary>
        public float BoxHeight(string wrapped, float size, bool bold = false)
        {
            if (string.IsNullOrEmpty(wrapped)) return 0f;
            var key = ("\u0001" + wrapped, size, bold);
            if (_widths.TryGetValue(key, out float h)) return h;
            h = Meter(size, bold).GetPreferredValues(wrapped).y;
            if (_widths.Count > 4000) _widths.Clear();
            _widths[key] = h;
            return h;
        }

        /// <summary>
        /// 幅 w の中で折り返した行（実際の幅で測る）。各行は、幅に入るいちばん後ろの語の切れ目で終える。
        /// 切れ目が行の minFill より前にしかなければ（短すぎる行になるとき）、語の途中で切る。any なら初めから語の途中でも切る。
        /// 行の頭に置かない字（句読点・閉じかっこなど）は、前の行の終わりにぶら下げる。書式（&lt;…&gt;）の中では切らない（2026-12-20）。
        /// </summary>
        public List<string> Lines(string text, float w, float size, bool bold = false, bool any = false, float minFill = 0.4f)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text)) return result;
            foreach (var para in text.Split('\n'))
            {
                if (para.Length == 0) { result.Add(""); continue; }
                var word = ImpossibleLab.Core.JaWrap.LineStarts(para, false);
                var anyStart = ImpossibleLab.Core.JaWrap.LineStarts(para, true);
                // 行の終わりにしてよい位置（書式の中ではない所）
                var ends = new List<int>();
                for (int i = 0; i < para.Length; i++)
                {
                    if (para[i] == '<') { int e = para.IndexOf('>', i); if (e > i) { i = e; ends.Add(e + 1); continue; } }
                    ends.Add(i + 1);
                }
                int start = 0;
                while (start < para.Length)
                {
                    string rest = para.Substring(start);
                    if (Width(rest, size, bold) <= w) { result.Add(rest); break; }
                    // 幅に入るいちばん長い所を二分探索で探す（幅は字を足すほど広がる）
                    int lo = ends.FindIndex(e => e > start), hi = ends.Count - 1, fit = -1;
                    while (lo <= hi)
                    {
                        int mid = (lo + hi) / 2;
                        if (Width(para.Substring(start, ends[mid] - start), size, bold) <= w) { fit = ends[mid]; lo = mid + 1; }
                        else hi = mid - 1;
                    }
                    if (fit < 0) fit = ends.Find(e => e > start); // 1 字も入らない幅：1 字ずつ置く
                    int cut = -1;
                    if (!any)
                        for (int e = fit; e > start; e--)
                            if (word[e]) { cut = e; break; }
                    if (cut < 0 || (cut - start) < (fit - start) * minFill)
                    {
                        cut = -1;
                        // 長い語は、まず漢字とカタカナの境目（「発明｜ライブラリー」）で切る
                        if (!any)
                            for (int e = fit; e - start >= (fit - start) * 0.6f; e--)
                                if (anyStart[e] && ImpossibleLab.Core.JaWrap.ScriptChange(para, e)) { cut = e; break; }
                        for (int e = fit; cut < 0 && e > start; e--)
                            if (anyStart[e]) cut = e;
                        if (cut < 0) cut = fit;
                    }
                    // 行の頭に置かない字は、前の行にぶら下げる
                    while (cut < para.Length && ImpossibleLab.Core.JaWrap.NoStart(para[cut])) cut++;
                    result.Add(para.Substring(start, cut - start).TrimEnd(' '));
                    start = cut;
                    while (start < para.Length && para[start] == ' ') start++;
                }
            }
            return result;
        }

        /// <summary>
        /// 名前など、切ってはいけない短い文字（発明・部品・実験・機能・係数の名前）。y は1行目の基線。
        /// 幅 w に1行で入らなければ字を 3 px まで小さくし、それでも入らなければ語の切れ目で maxLines 行まで折り返す
        /// （字は元の大きさから最小 16 まで小さくして試す）。それでも入らなければ最小の字で行を増やす（切らない）。
        /// grow：+1 は y から下へ行を足す、0 は行のまとまりの真ん中を y に合わせる、-1 は最後の行の基線を y に合わせる（上へ伸ばす）。
        /// 置いた行数は <see cref="LastLines"/>。
        /// </summary>
        public TextMeshProUGUI Name(float x, float y, float w, string text, float size = 18f, Color? fill = null, bool bold = false,
            int maxLines = 2, int anchor = -1, bool halo = false, int grow = 1)
        {
            var lines = NameLayout(text, w, size, bold, maxLines, out float s);
            if (grow <= 0) y -= (lines.Count - 1) * s * Lead * (grow == 0 ? 0.5f : 1f);
            return PutLines(x, y, lines, s, fill, bold, anchor, halo);
        }

        /// <summary><see cref="Name"/> と同じ決め方で、行と字の大きさを決める（置かない）。行を送る高さの計算に使う。</summary>
        public List<string> NameLayout(string text, float w, float size, bool bold, int maxLines, out float s)
        {
            size = Mathf.Max(size, LabTheme.ConMinFont);
            text = text ?? "";
            s = size;
            float floor1 = Mathf.Max(LabTheme.ConMinFont, size - 3f);
            for (float k = size; k >= floor1; k -= 1f)
                if (Width(text, k, bold) <= w) { s = k; return new List<string> { text }; }
            // 語の切れ目で折り返す（短い行になってもよい）。入らなければ字を小さくし、最後は語の途中でも切って行数に収める
            for (int n = 2; n <= maxLines; n++)
                for (float k = size; k >= LabTheme.ConMinFont; k -= 1f)
                {
                    var ls = Lines(text, w, k, bold, false, 0f);
                    if (ls.Count <= n) { s = k; return ls; }
                }
            for (float k = size; k >= LabTheme.ConMinFont; k -= 1f)
            {
                var ls = Lines(text, w, k, bold, true);
                if (ls.Count <= maxLines) { s = k; return ls; }
            }
            s = LabTheme.ConMinFont;
            if (Overfull.Count < 200) Overfull.Add(text);
            return Lines(text, w, s, bold);
        }

        /// <summary><see cref="Name"/> で置いたときに、1行目の基線から最後の行の基線までの高さ。</summary>
        public float NameHeight(string text, float w, float size, bool bold = false, int maxLines = 2)
        {
            var lines = NameLayout(text, w, size, bold, maxLines, out float s);
            return (lines.Count - 1) * s * Lead;
        }

        /// <summary>長い文（理由・作り方・依頼の文・説明）。語の切れ目で折り返して全文を置く（… で切らない）。y は1行目の基線。</summary>
        public TextMeshProUGUI Para(float x, float y, float w, string text, float size = 17f, Color? fill = null, bool bold = false) =>
            PutLines(x, y, Lines(text ?? "", w, Mathf.Max(size, LabTheme.ConMinFont), bold), Mathf.Max(size, LabTheme.ConMinFont), fill, bold, -1, false);

        /// <summary>折り返した行を、基線 y から Lead の間隔で置く。</summary>
        public TextMeshProUGUI PutLines(float x, float y, IList<string> lines, float s, Color? fill, bool bold, int anchor = -1, bool halo = false)
        {
            TextMeshProUGUI first = null;
            int n = Mathf.Max(1, lines.Count);
            // 行をまたぐ書式（色・大きさ）は、次の行の頭で開き直す（行ごとに別の文字の部品にするため）
            var open = new List<string>();
            for (int i = 0; i < n; i++)
            {
                string line = i < lines.Count ? lines[i] : "";
                var t = T(x, y + i * s * Lead, string.Concat(open) + line, s, fill, bold, anchor, halo);
                if (i == 0) first = t;
                for (int k = line.IndexOf('<'); k >= 0; k = line.IndexOf('<', k + 1))
                {
                    int e = line.IndexOf('>', k);
                    if (e < 0) break;
                    string tag = line.Substring(k, e - k + 1);
                    if (tag.StartsWith("</")) { string nm = tag.Substring(2, tag.Length - 3); int at = open.FindLastIndex(o => o.StartsWith("<" + nm)); if (at >= 0) open.RemoveAt(at); }
                    else if (!tag.EndsWith("/>")) open.Add(tag);
                }
            }
            LastLines = n; LastSize = s; LastBaseline = y + (n - 1) * s * Lead;
            return first;
        }

        /// <summary>文が占める高さ（1行目の基線から最後の行の基線まで）。行を送る計算に使う。</summary>
        public float ParaHeight(string text, float w, float size, bool bold = false) =>
            (Mathf.Max(1, Lines(text ?? "", w, Mathf.Max(size, LabTheme.ConMinFont), bold).Count) - 1) * Mathf.Max(size, LabTheme.ConMinFont) * Lead;

        /// <summary>検証用：字数で切った文字（表示した文字 → 元の文字）。通し検証が切れた文字を見つけるために使う（2026-12-19）。</summary>
        public static readonly Dictionary<string, string> FitCuts = new Dictionary<string, string>();

        /// <summary>検証用：今の画面の板の四角（設計図の座標）。通し検証が、板からはみ出した文字を見つけるために使う（2026-12-19）。</summary>
        public readonly List<Rect> Plates = new List<Rect>();

        /// <summary>検証用：場所が足りずに出さなかった文（通し検証が、入りきらずに隠れた文を見つけるために使う。2026-12-19）。</summary>
        public readonly List<string> Hidden = new List<string>();

        /// <summary>検証用：決めた行数に入らず、最小の字で行を増やした文（通し検証が、配置で直すべき所として見つける。2026-12-20）。</summary>
        public readonly List<string> Overfull = new List<string>();

        /// <summary>頁に分けた文のうち、今の頁に出ていない文（行をつないだもの）。確認で「◀ ▶ で見られる」ことを確かめるのに使う。</summary>
        public readonly List<string> Paged = new List<string>();

        /// <summary>板の見出し：見出しの文字（切り替えを含む）の右の端、右の文字、頁送りを置いたか。段落の頁送りを見出しに置けるかを決めるのに使う。</summary>
        public sealed class PlateHead { public Rect R; public float TitleRight; public TextMeshProUGUI Right; public bool Pager; }
        public readonly List<PlateHead> Heads = new List<PlateHead>();

        /// <summary>(x, y) が左上の板の見出し（なければ null）。</summary>
        public PlateHead HeadOf(float x, float y) => Heads.Find(h => Mathf.Abs(h.R.x - x) < 1f && Mathf.Abs(h.R.y - y) < 1f);

        // 計器の線の上でも読めるよう、文字の後ろに暗いにじみを付ける材質（フォントごとに1つを使い回す）
        static readonly Dictionary<TMP_FontAsset, Material> HaloMaterials = new Dictionary<TMP_FontAsset, Material>();
        static Material Halo(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return null;
            if (HaloMaterials.TryGetValue(font, out var m) && m != null) return m;
            m = new Material(font.material) { name = font.name + " Halo" };
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.035f, 0.043f, 1f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0f);
            m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 1f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.1f);
            HaloMaterials[font] = m;
            return m;
        }

        // ---------------- 押せる部品 ----------------
        static void Tint(Button b, Graphic g, bool enabled)
        {
            b.targetGraphic = g;
            var cb = b.colors;
            cb.normalColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            cb.highlightedColor = Color.white;
            cb.selectedColor = cb.normalColor;
            cb.pressedColor = new Color(0.45f, 0.45f, 0.45f, 1f);
            cb.disabledColor = new Color(0.7f, 0.7f, 0.7f, 0.3f);
            cb.colorMultiplier = 1.45f; cb.fadeDuration = 0.06f;
            b.colors = cb;
            b.interactable = enabled;
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(UiKit.NotifyClick);
        }

        /// <summary>斜めのボタン。</summary>
        public Button Button(float x, float y, float w, float h, string label, UnityAction onClick, ConKind kind = ConKind.Normal, float size = 20f, bool enabled = true)
        {
            var slot = _btnPool.Take();
            var g = slot.G;
            g.name = "Btn_" + UiKit.Sanitize(label);
            Place(g.rectTransform, x, y, w, h);
            Color fill = kind == ConKind.Primary ? LabTheme.ConCy : kind == ConKind.Warm ? LabTheme.ConOr : kind == ConKind.On ? LabTheme.ConCyDeep : LabTheme.ConPlate2;
            Color stroke = kind == ConKind.Primary || kind == ConKind.On ? LabTheme.ConCy : kind == ConKind.Warm ? LabTheme.ConOr : kind == ConKind.Danger ? LabTheme.ConRed : kind == ConKind.Quiet ? LabTheme.ConEdgeHi : LabTheme.ConCyDim;
            var pts = VecGraphic.Slant(1f, 1f, w - 2f, h - 2f, 12f);
            g.BeginShapes();
            g.Poly(fill, pts);
            g.PolyLine(2f, stroke, true, pts);
            g.EndShapes();
            var btn = slot.B;
            Tint(btn, g, enabled);
            if (onClick != null) btn.onClick.AddListener(onClick);
            Color ink = kind == ConKind.Primary || kind == ConKind.Warm ? LabTheme.ConOnCy : kind == ConKind.Quiet ? LabTheme.ConMut : LabTheme.ConInk;
            var t = slot.Label;
            // 入らない言葉は字を 3 px まで小さくし、それでも入らなければ 2 行に折り返す（AI の頼み方の例など、変わる言葉。切らない）
            string shown = label ?? "";
            float fs = Mathf.Max(size, LabTheme.ConMinFont), room = w - 24f; // 文字の枠（左右 12 px の余白の内側）
            if (Width(shown, fs, true) > room)
            {
                float k = fs, floor = Mathf.Max(LabTheme.ConMinFont, fs - 3f);
                while (k > floor && Width(shown, k, true) > room) k -= 1f;
                if (Width(shown, k, true) > room) { k = Mathf.Max(LabTheme.ConMinFont, fs - 2f); shown = string.Join("\n", Lines(shown, room, k, true)); }
                fs = k;
            }
            t.text = shown;
            t.fontSize = fs;
            t.lineSpacing = shown.IndexOf('\n') >= 0 ? -18f : 0f;
            t.color = ink;
            if (!enabled) t.alpha = 0.45f;
            return btn;
        }

        /// <summary>三角のスイッチ（48×48 の当たり判定）。dir：-1 左向き、+1 右向き。</summary>
        public Button Tri(float x, float y, int dir, UnityAction onClick, bool sel = false, bool enabled = true, string name = "Tri")
        {
            var slot = _triPool.Take();
            var g = slot.G;
            g.name = name + (dir < 0 ? "_Prev" : "_Next");
            Place(g.rectTransform, x, y, 48f, 48f);
            var pts = dir < 0
                ? new[] { new Vector2(36f, 8f), new Vector2(36f, 40f), new Vector2(10f, 24f) }
                : new[] { new Vector2(12f, 8f), new Vector2(12f, 40f), new Vector2(38f, 24f) };
            g.BeginShapes();
            g.Poly(LabTheme.ConPlate2, pts);
            g.PolyLine(2f, sel ? LabTheme.ConOr : LabTheme.ConCy, true, pts);
            g.EndShapes();
            var btn = slot.B;
            Tint(btn, g, enabled);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        /// <summary>見えない当たり判定（行・チップ）。レイを当てると薄く明るくなる。</summary>
        public Button Hit(float x, float y, float w, float h, UnityAction onClick, string name = "Hit")
        {
            var slot = _hitPool.Take();
            slot.I.name = name;
            Place(slot.I.rectTransform, x, y, w, h);
            var btn = slot.B;
            btn.interactable = true;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(UiKit.NotifyClick);
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        /// <summary>入力欄（黒いくぼみ）。</summary>
        /// <summary>入力欄。multiLine なら折り返して全文を見せる（Enter は改行せず確定。入りきらない分は上下に送る）。</summary>
        public TMP_InputField Input(float x, float y, float w, float h, string placeholder, int limit, System.Action<string> onChanged, bool strong = false, bool multiLine = false)
        {
            var input = _inputPool.Take();
            Place((RectTransform)input.transform, x, y, w, h);
            // 使い回す欄なので、1 行・複数行の設定を毎回決め直す
            input.lineType = multiLine ? TMP_InputField.LineType.MultiLineSubmit : TMP_InputField.LineType.SingleLine;
            var wrap = multiLine ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            var align = multiLine ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            float size = multiLine ? 18f : 20f;
            input.pointSize = size;
            input.textComponent.fontSize = size; input.textComponent.textWrappingMode = wrap; input.textComponent.alignment = align;
            if (input.placeholder is TMP_Text phText) { phText.fontSize = size - 1f; phText.textWrappingMode = wrap; phText.alignment = align; }
            if (input.textViewport != null) UiKit.Stretch(input.textViewport, 14f, 14f, multiLine ? 8f : 4f, multiLine ? 8f : 4f);
            input.characterLimit = limit;
            input.onValueChanged.RemoveAllListeners();
            if (onChanged != null) input.onValueChanged.AddListener(v => onChanged(v));
            if (input.placeholder is TMP_Text ph) ph.text = placeholder ?? "";
            var o = input.GetComponent<Outline>();
            if (o != null) { o.effectColor = strong ? LabTheme.ConCy : LabTheme.ConCyDim; o.effectDistance = new Vector2(1.5f, -1.5f); }
            return input;
        }

        // ---------------- 板と行 ----------------
        public void Plate(float x, float y, float w, float h, string title = null, string right = null)
        {
            Plates.Add(new Rect(x, y, w, h));
            G.RectV(x, y, w, h, LabTheme.ConMetalTop, LabTheme.ConMetalBottom);
            G.PolyLine(1f, LabTheme.ConEdge, true, new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h));
            G.Line(new Vector2(x + 4f, y + 0.5f), new Vector2(x + w - 4f, y + 0.5f), 1f, LabTheme.ConEdgeHi);
            var head = new PlateHead { R = new Rect(x, y, w, h), TitleRight = x + 20f };
            if (!string.IsNullOrEmpty(title)) { T(x + 20f, y + 34f, title, 20f, bold: true); head.TitleRight = x + 20f + Width(title, 20f, true); }
            if (!string.IsNullOrEmpty(right)) head.Right = T(x + w - 20f, y + 34f, right, 17f, LabTheme.ConMut, anchor: 1);
            Heads.Add(head);
        }

        /// <summary>
        /// 板の中の1行。sel はオレンジの枠（選んでいる行）。名前（title）と下の行（sub）は切らない：
        /// 入らなければ字を少し小さくし、2 行まで折り返す。そのときは行が高くなるので、高さは <see cref="RowHeight"/> で決める。
        /// </summary>
        public void Row(float x, float y, float w, float h, string title, string sub = null, string right = null, Color? rightFill = null,
            bool sel = false, UnityAction onClick = null, float size = 19f, float ty = -1f, string name = "Row")
        {
            var (tl, ts, sl, ss) = RowLayout(w, title, sub, right, size);
            float extraT = (tl.Count - 1) * ts * Lead, extraS = sl == null ? 0f : (sl.Count - 1) * ss * Lead;
            h += extraT + extraS;
            if (sel) SelBox(x + 8f, y, w - 16f, h);
            if (onClick != null) Hit(x + 8f, y, w - 16f, h, onClick, name);
            bool two = sl != null;
            // 名前の折り返しは太字で決める（選んで太字になっても、行の切れ目が変わらないように）
            float ty0 = ty > 0f ? ty : two ? 27f : h * 0.5f + 7f - extraT * 0.5f;
            PutLines(x + 24f, y + ty0, tl, ts, sel ? LabTheme.ConOr : LabTheme.ConInk, sel);
            if (two) PutLines(x + 24f, y + 50f + extraT, sl, ss, LabTheme.ConMut, false);
            if (!string.IsNullOrEmpty(right)) T(x + w - 24f, y + (two ? 27f : ty0), right, 16f, rightFill ?? LabTheme.ConMut, anchor: 1);
        }

        /// <summary><see cref="Row"/> を置いたときの高さ（名前・下の行が 2 行になると高くなる）。</summary>
        public float RowHeight(float w, float h, string title, string sub = null, string right = null, float size = 19f)
        {
            var (tl, ts, sl, ss) = RowLayout(w, title, sub, right, size);
            return h + (tl.Count - 1) * ts * Lead + (sl == null ? 0f : (sl.Count - 1) * ss * Lead);
        }

        (List<string> tl, float ts, List<string> sl, float ss) RowLayout(float w, string title, string sub, string right, float size)
        {
            float rightW = string.IsNullOrEmpty(right) ? 0f : Width(right, 16f) + 16f;
            var tl = NameLayout(title, w - 48f - rightW, size, true, 2, out float ts);
            List<string> sl = null; float ss = 16f;
            if (!string.IsNullOrEmpty(sub)) sl = NameLayout(sub, w - 48f, 16f, false, 2, out ss);
            return (tl, ts, sl, ss);
        }

        /// <summary>選んでいることを示すオレンジの枠。</summary>
        public void SelBox(float x, float y, float w, float h)
        {
            G.Rect(x, y, w, h, A(LabTheme.ConOr, 0.07f));
            G.PolyLine(1.5f, LabTheme.ConOr, true, new Vector2(x + 0.75f, y + 0.75f), new Vector2(x + w - 0.75f, y + 0.75f), new Vector2(x + w - 0.75f, y + h - 0.75f), new Vector2(x + 0.75f, y + h - 0.75f));
        }

        /// <summary>
        /// 斜めの区画のバー（1刻み＝1区画）。on までを塗り、ghostTo までをオレンジの枠で明滅させる（改良案）。
        /// </summary>
        public void SegBar(float x, float y, float w, float h, int count, int on, Color col, int ghostTo = -1, bool glow = false)
        {
            if (count <= 0) return;
            float sw = w / count, slant = Mathf.Min(5f, sw * 0.35f);
            for (int k = 0; k < count; k++)
            {
                float sx = x + k * sw;
                var pts = new[] { new Vector2(sx + slant, y), new Vector2(sx + sw - 2f, y), new Vector2(sx + sw - 2f - slant, y + h), new Vector2(sx, y + h) };
                bool filled = k < on, ghost = !filled && k < ghostTo;
                if (filled) { G.Poly(col, pts); if (glow) G.Glow(col, pts); }
                else if (ghost) Ghost.PolyLine(2f, LabTheme.ConOr, true, pts);
                else G.PolyLine(1.5f, LabTheme.ConCyDeep, true, pts);
            }
        }

        // ---------------- 計器 ----------------
        /// <summary>発明台を上から見た輪。rings＝距離の輪、orbit＝回せることを示す点線の輪。前後左右の文字は <see cref="Dirs"/> で置く。</summary>
        public void Dial(bool rings = true, bool orbit = true)
        {
            G.Circle(C, 304f, 10f, new Color(0.043f, 0.063f, 0.075f, 1f));
            G.Circle(C, 309f, 1f, LabTheme.ConEdgeHi);
            G.Disc(C, 296f, LabTheme.ConDial);
            G.Circle(C, 296f, 1.5f, LabTheme.ConEdge);
            if (rings)
                foreach (float m in new[] { 0.5f, 1.0f, 1.5f })
                {
                    G.Circle(C, m * M, 1.5f, LabTheme.ConCyDeep);
                    if (m < 0.75f) continue;
                    var p = Pol(m * M, 58f);
                    T(p.x + 8f, p.y + 4f, m.ToString("0.0") + " m", 15f, LabTheme.ConMut, halo: true);
                }
            for (int a = 0; a < 360; a += 5)
            {
                bool lng = a % 30 == 0;
                G.Line(Pol(228f, a), Pol(lng ? 214f : 221f, a), lng ? 2f : 1.5f, lng ? LabTheme.ConCy : LabTheme.ConCyDim);
            }
            // 試作品を回せることを示す点線の輪（回転はさせない：キャンバスの中を毎フレーム動かすと、全体のまとめ直しが毎フレーム起きる）
            if (orbit) G.DashedCircle(C, 236f, 2f, LabTheme.ConCyDim, 0.6f, 2.4f);
        }

        /// <summary>
        /// 輪の前後左右の文字。向きを読む意味があるとき（風の矢印を描いた・上から見た形が左右か前後で違う）だけ置く。
        /// 何度呼んでも、1回の作り直しで置くのは1度だけ。前はいつも置いていたが、向きのない図では読んでも分かることがなかった（2026-12-20）。
        /// </summary>
        public void Dirs()
        {
            if (_dirsShown) return;
            _dirsShown = true;
            foreach (var (a, name) in new[] { (270f, "前"), (0f, "右"), (90f, "後"), (180f, "左") })
            {
                var p = Pol(247f, a);
                T(p.x, p.y + 6f, name, 15f, LabTheme.ConMut, anchor: 0);
            }
        }

        public static float Ang(float f) => 150f + 240f * Mathf.Clamp01(f);

        /// <summary>外周の弧ゲージ（150°〜390°）。v＝今の値、pass＝合格の線、prev＝前の版の値。</summary>
        public void Gauge(float? v, float max, float? pass = null, string passLabel = null, float? prev = null, string prevLabel = null, Color? col = null)
        {
            G.Arc(C, 270f, 16f, 150f, 390f, LabTheme.ConCyDeep);
            // 止まっている値なので光らせない（光るのは動いているデータと選んでいる所だけ）
            if (v.HasValue && v.Value > 0f && max > 0f) G.Arc(C, 270f, 16f, 150f, Ang(v.Value / max), col ?? LabTheme.ConCy);
            for (int k = 0; k <= 10; k++) G.Line(Pol(282f, Ang(k / 10f)), Pol(290f, Ang(k / 10f)), 1.5f, LabTheme.ConMut);
            if (pass.HasValue && max > 0f)
            {
                float a = Ang(pass.Value / max);
                G.Line(Pol(240f, a), Pol(296f, a), 4f, LabTheme.ConInk);
                if (!string.IsNullOrEmpty(passLabel))
                {
                    // 線の手前（角度の小さい側）の内側に置き、文字は計器の中心へ向かって伸ばす
                    float cos = Mathf.Cos(a * Mathf.Deg2Rad);
                    if (Mathf.Abs(cos) < 0.3f) { var p = Pol(196f, a); T(p.x, p.y + 6f, passLabel, 17f, anchor: 0, halo: true); }
                    else { var p = Pol(206f, a - 9f); T(p.x, p.y, passLabel, 17f, anchor: cos > 0f ? 1 : -1, halo: true); }
                }
            }
            if (prev.HasValue && max > 0f)
            {
                float a = Ang(prev.Value / max);
                G.Line(Pol(258f, a), Pol(284f, a), 3f, LabTheme.ConMut);
                if (!string.IsNullOrEmpty(prevLabel)) { var p = Pol(312f, a); T(Mathf.Clamp(p.x, 500f, 1100f), p.y, prevLabel, 15f, LabTheme.ConMut, anchor: 0, halo: true); }
            }
        }

        /// <summary>動いている間だけ描き直す弧（実験の経過）。<see cref="SetLive"/> で進み具合を入れる。</summary>
        public VecGraphic LiveArc() { var g = _fxPool.Take(); g.ClearShapes(); return g; }

        public static void SetLive(VecGraphic g, float fraction)
        {
            if (g == null) return;
            g.ClearShapes();
            if (fraction > 0.002f) g.GlowArc(C, 270f, 16f, 150f, Ang(fraction), LabTheme.ConCy);
        }

        /// <summary>ゲージの下の切れ目に置く大きい数字。</summary>
        public void BigNumber(string text, string unit, string label, Color? fill = null, float size = 76f)
        {
            var t = T(C.x, 688f, string.IsNullOrEmpty(unit) ? text : $"{text}<size=40%> {unit}</size>", size, fill ?? LabTheme.ConCy, bold: true, anchor: 0, halo: true);
            t.characterSpacing = -2f;
            if (!string.IsNullOrEmpty(label)) T(C.x, 716f, label, 16f, LabTheme.ConMut, anchor: 0);
        }

        /// <summary>数字の代わりに置く言葉（未実験・確認待ち など）。</summary>
        public void BigWord(string text, string label, Color? fill = null)
        {
            T(C.x, 690f, text, 34f, fill ?? LabTheme.ConMut, bold: true, anchor: 0, halo: true);
            if (!string.IsNullOrEmpty(label)) T(C.x, 716f, label, 16f, LabTheme.ConMut, anchor: 0);
        }

        /// <summary>
        /// ゲージの下の切れ目に置く名前（製品の説明の画面）。切らない：1行に入らなければ字を 3 px まで小さくし、
        /// それでも入らなければ 24 px から小さくして 2 行にし、上へ伸ばす。
        /// </summary>
        public void BigName(string text, string label, Color? fill = null)
        {
            const float Room = 600f;
            text = text ?? "";
            float k = 34f;
            while (k > 31f && Width(text, k, true) > Room) k -= 1f;
            if (Width(text, k, true) <= Room) T(C.x, 690f, text, k, fill ?? LabTheme.ConMut, bold: true, anchor: 0, halo: true);
            else Name(C.x, 690f, Room, text, 24f, fill ?? LabTheme.ConMut, bold: true, anchor: 0, halo: true, grow: -1);
            if (!string.IsNullOrEmpty(label)) T(C.x, 716f, label, 16f, LabTheme.ConMut, anchor: 0);
        }

        /// <summary>上から見た人（肩と頭）。</summary>
        public void Person()
        {
            G.Disc(C, 0.22f * M, LabTheme.ConBody, squashY: 0.12f / 0.22f);
            G.Disc(C, 0.10f * M, LabTheme.ConBody2);
        }

        /// <summary>防ぐ範囲の円。dashed は、まだ組み立てていない設計。</summary>
        public void Canopy(float radiusPx, bool dashed = false)
        {
            G.Disc(C, radiusPx, A(LabTheme.ConCy, 0.08f));
            if (dashed) G.DashedCircle(C, radiusPx, 3f, LabTheme.ConCy, 10f / radiusPx * Mathf.Rad2Deg, 8f / radiusPx * Mathf.Rad2Deg);
            else G.Arc(C, radiusPx, 3f, 0f, 360f, LabTheme.ConCy);
        }
    }

    /// <summary>
    /// 押したまま動かした量を、画像の上の距離（px）で知らせる。コントローラーの光線でもマウスでも同じ。
    /// 光線が当たっている点（ワールド座標）を画像の座標に直して差を取る（当たっていない間は数えない）。
    /// </summary>
    public sealed class ConsoleDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public System.Action<Vector2> Moved;
        Vector2? _last;

        Vector2? Local(PointerEventData e)
        {
            var hit = e.pointerCurrentRaycast;
            // 同じ板の上に当たっているときだけ（隣の板に移ると、面が違うので差が飛ぶ）
            var canvas = GetComponentInParent<Canvas>();
            if (hit.gameObject == null || canvas == null || !hit.gameObject.transform.IsChildOf(canvas.rootCanvas.transform)) return null;
            return transform.InverseTransformPoint(hit.worldPosition);
        }

        public void OnBeginDrag(PointerEventData e) => _last = Local(e);

        public void OnDrag(PointerEventData e)
        {
            var p = Local(e);
            if (p.HasValue && _last.HasValue) Moved?.Invoke(p.Value - _last.Value);
            if (p.HasValue) _last = p;
        }

        public void OnEndDrag(PointerEventData e) => _last = null;
    }
}
