using System;
using System.IO;
using System.Text;

namespace ImpossibleLab.Core
{
    /// <summary>
    /// 途中でアプリが落ちても、元の内容か新しい内容のどちらかが必ず残る書き込み（2026-12-03）。
    /// 「.tmp に書いて確定 → 元を .bak へ → .tmp を元の名前へ → .bak を消す」の順。
    /// 起動時に Recover で残った .tmp と .bak を片付ける（読める .tmp はいちばん新しい内容なので、それを残す）。
    /// </summary>
    public static class SafeFile
    {
        public static void Write(string path, string text)
        {
            var bytes = new UTF8Encoding(false).GetBytes(text ?? "");
            using (var fs = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            Commit(path);
        }

        /// <summary>書き終えた .tmp を本体にする。</summary>
        static void Commit(string path)
        {
            string tmp = path + ".tmp", bak = path + ".bak";
            if (File.Exists(bak)) File.Delete(bak);
            if (File.Exists(path)) File.Move(path, bak);
            File.Move(tmp, path);
            if (File.Exists(bak)) File.Delete(bak);
        }

        /// <summary>
        /// 書き込みの途中で止まった跡を直す。読める .tmp（書き終えた新しい内容）を本体にする。
        /// .tmp が無いか読めなければ、本体を残して .bak を消す。本体が無ければ、読める .bak を本体に戻す。
        /// 読めない .bak は、本体が無いときは消さずに残す（手で取り出せるように）。
        /// </summary>
        public static void Recover(string path, Func<string, bool> readable)
        {
            string tmp = path + ".tmp", bak = path + ".bak";
            if (File.Exists(tmp))
            {
                if (readable(tmp)) { Commit(path); return; }
                File.Delete(tmp);
            }
            if (!File.Exists(bak)) return;
            if (File.Exists(path)) File.Delete(bak);
            else if (readable(bak)) File.Move(bak, path);
        }
    }
}
