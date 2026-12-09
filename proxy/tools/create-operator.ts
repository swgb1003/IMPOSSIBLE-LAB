// 運営のアカウントを作る（2026-12-09、SERVICE_READINESS 13）。パスワードは乱数で作り、認証アプリの確認コード（TOTP）を必ず付ける。
//   npm run create-operator -- --name "運営 山田" --email ops@example.jp
//   node tools/create-operator.ts --name … --email … --to <libraryDir>
// パスワードと、認証アプリに読み込ませるアドレス（otpauth://…）は、ここで 1 回だけ画面に出す。保存するのはパスワードのハッシュと秘密の値だけ。
// サーバーが動いている間に作ると、サーバーが覚えている古い内容で上書きされるので、サーバーを止めてから回す。
import { randomBytes } from "node:crypto";
import path from "node:path";
import { LibraryStore } from "../src/library/store.ts";

const arg = (name: string) => { const i = process.argv.indexOf(name); return i > 0 ? process.argv[i + 1] : undefined; };

if (import.meta.main) {
  const name = arg("--name")?.trim(), email = arg("--email")?.trim();
  const dir = path.resolve(arg("--to") ?? process.env.ILAB_LIBRARY_DIR ?? path.join(import.meta.dirname, "..", "library"));
  if (!name || !email) {
    console.error('使い方：npm run create-operator -- --name "運営 山田" --email ops@example.jp');
    process.exit(1);
  }
  const password = randomBytes(18).toString("base64url");
  const store = new LibraryStore({ dir });
  const o = store.members.createOperator({ name, email, password, totp: true });
  console.log(`運営「${o.name}」（${o.email}）を ${dir} に作りました。次の 2 つは今だけ表示します。`);
  console.log(`  パスワード：${password}`);
  console.log(`  認証アプリに読み込ませるアドレス：${o.otpauth}`);
  console.log("  （QR コードにして読み込むか、認証アプリに秘密の値 secret=… を手で入れる）");
}
