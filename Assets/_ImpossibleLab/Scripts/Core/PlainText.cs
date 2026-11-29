using System.Text;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 外から来た文（サイトの利用者が書いた文・AI が作った文）を、画面に出せる普通の文にする。
    /// TextMeshPro は &lt;size&gt; などを書式として読むので、山かっこを全角にし、改行以外の制御文字を落とす。
    /// </summary>
    public static class PlainText
    {
        public static string Of(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            StringBuilder sb = null;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                char? to = c == '<' ? '＜' : c == '>' ? '＞' : (c < ' ' && c != '\n') || c == (char)0x7F ? ' ' : (char?)null;
                if (to == null) { sb?.Append(c); continue; }
                if (sb == null) sb = new StringBuilder(s, 0, i, s.Length);
                sb.Append(to.Value);
            }
            return sb == null ? s : sb.ToString();
        }
    }
}
