using System.Text;

namespace ImpossibleLab.Core
{
    /// <summary>パネルの日本語の折り返し。TextMeshPro は漢字・かなのどこでも折り返すので、語の切れ目に改行を入れてから渡す。</summary>
    public static class JaWrap
    {
        const string Particles = "をにでがはもとへやの";
        const string BreakAfter = "、。，．）」』！？：・ 　";
        const string NoLineStart = "、。，．）」』！？：・ーぁぃぅぇぉっゃゅょァィゥェォッャュョ%";
        const char NewLine = (char)10;

        static bool Hiragana(char c) => c >= 0x3041 && c <= 0x309F;
        static float Em(char c) => c < 0x2E80 ? 0.55f : 1f;
        static bool WordChar(char c) => (c > ' ' && c < 0x2E80) || (c >= 0x30A0 && c <= 0x30FF);

        /// <summary>行の頭に置かない字（句読点・閉じかっこ・小さい字など）か。</summary>
        public static bool NoStart(char c) => NoLineStart.IndexOf(c) >= 0;

        /// <summary>
        /// 位置 i（0〜長さ）から次の行を始めてよいか。any が false なら <see cref="Wrap"/> と同じ語の切れ目だけ、
        /// true なら語の途中でもよい。どちらも、行の頭に置かない字の前と、書式（&lt;…&gt;）・&lt;nobr&gt; の中は除く（2026-12-20）。
        /// </summary>
        public static bool[] LineStarts(string para, bool any)
        {
            var ok = new bool[para.Length + 1];
            bool nobr = false;
            for (int i = 0; i < para.Length; i++)
            {
                if (para[i] == '<')
                {
                    int end = para.IndexOf('>', i);
                    if (end > i)
                    {
                        string tag = para.Substring(i, end - i + 1);
                        if (tag == "<nobr>") nobr = true;
                        else if (tag == "</nobr>") nobr = false;
                        i = end;
                        continue;
                    }
                }
                if (nobr || i + 1 >= para.Length || NoLineStart.IndexOf(para[i + 1]) >= 0) continue;
                char a = para[i], b = para[i + 1];
                bool cut = any;
                if (!cut)
                {
                    bool particle = Particles.IndexOf(a) >= 0 && i > 0 && !Hiragana(para[i - 1]) && Particles.IndexOf(b) < 0;
                    cut = particle || BreakAfter.IndexOf(a) >= 0 || b == '（' || b == '「' || (WordChar(a) != WordChar(b) && (a < 0x2E80 || b < 0x2E80));
                    if (Particles.IndexOf(b) >= 0 && a != '、' && a != '。') cut = false;
                }
                // 英数字の語の途中（"Rev" や "1.5" の中）は、語の途中でよいときも切らない
                if (any && a < 0x2E80 && b < 0x2E80 && a > ' ' && b > ' ' && WordChar(a) && WordChar(b)) cut = false;
                // 数と、その後ろの単位・助数詞（「3 件」「0.05 m」）は分けない
                // （数の後ろの空白の前でも後ろでも切らない）
                if (a == ' ' && b != ' ' && !char.IsDigit(b) && i > 0 && char.IsDigit(para[i - 1])) cut = false;
                if (b == ' ' && char.IsDigit(a) && i + 2 < para.Length && para[i + 2] != ' ' && !char.IsDigit(para[i + 2])) cut = false;
                if (cut) ok[i + 1] = true;
            }
            return ok;
        }

        /// <summary>
        /// 日本語を、助詞・読点・かっこの前後など語の切れ目だけで折り返す（全角を 1、半角を 0.55 として数える）。
        /// 切れ目が見つからない長い語だけ途中で切る。行の頭に句読点・閉じかっこ・小さい字を置かない。
        /// </summary>
        public static string Wrap(string s, float maxEm)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder();
            foreach (var para in s.Split(NewLine))
            {
                if (sb.Length > 0) sb.Append(NewLine);
                int start = 0, lastBreak = -1, prevBreak = -1;
                float w = 0f;
                bool nobr = false;
                for (int i = 0; i < para.Length; i++)
                {
                    // TextMeshPro の書式（<nobr> など）は幅に数えず、中では切らない。<nobr> の中も切らない
                    if (para[i] == '<')
                    {
                        int end = para.IndexOf('>', i);
                        if (end > i)
                        {
                            string tag = para.Substring(i, end - i + 1);
                            if (tag == "<nobr>") nobr = true;
                            else if (tag == "</nobr>") nobr = false;
                            i = end;
                            continue;
                        }
                    }
                    w += Em(para[i]);
                    if (!nobr && i + 1 < para.Length && NoLineStart.IndexOf(para[i + 1]) < 0)
                    {
                        char a = para[i], b = para[i + 1];
                        // 助詞は、漢字・カタカナなどの語のすぐ後ろのときだけ切れ目にする（できます・そのもの を切らない）
                        // 「との」「には」のように助詞が続くときは、その間で切らない
                        bool particle = Particles.IndexOf(a) >= 0 && i > 0 && !Hiragana(para[i - 1]) && Particles.IndexOf(b) < 0;
                        bool cut = particle || BreakAfter.IndexOf(a) >= 0 || b == '（' || b == '「' || (WordChar(a) != WordChar(b) && (a < 0x2E80 || b < 0x2E80));
                        // 助詞の前では切らない（「）と」「カバーの」を行の頭に分けない）。読点・句点の後ろは別
                        if (Particles.IndexOf(b) >= 0 && a != '、' && a != '。') cut = false;
                        if (cut) { prevBreak = lastBreak; lastBreak = i + 1; }
                    }
                    // 句読点・閉じかっこは、実際の幅（maxEm + 0.6）に収まる間は行末にぶら下げてよい
                    if (w <= maxEm || i == start || (NoLineStart.IndexOf(para[i]) >= 0 && w <= maxEm + 0.6f)) continue;
                    // 切れ目が行の4割より後ろにあればそこで、無ければこの字の前で切る。この字の後ろの切れ目は使わない（行が幅を超えるため）
                    int cand = lastBreak == i + 1 ? prevBreak : lastBreak;
                    int at = cand > start && cand - start >= (i - start) * 0.4f ? cand : i;
                    while (at < para.Length && NoLineStart.IndexOf(para[at]) >= 0) at++;
                    sb.Append(para, start, at - start).Append(NewLine);
                    start = at;
                    while (start < para.Length && para[start] == ' ') start++;
                    i = start - 1; w = 0f; lastBreak = -1; prevBreak = -1;
                }
                if (start < para.Length) sb.Append(para, start, para.Length - start);
                while (sb.Length > 0 && sb[sb.Length - 1] == NewLine) sb.Length--;
            }
            return sb.ToString();
        }
    }
}
