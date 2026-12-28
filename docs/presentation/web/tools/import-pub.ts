// 録画用：LAB の録画で「公開」した中身（publish-body.json）を、録画用のライブラリーの写しに入れる（本物のライブラリーには入れない）。
//   node import-pub.ts <libraryDir> <publish-body.json> [--creator-login <メール> <パスワード>]
//   --creator-login：この発明の発案者に、写しの中だけのログインを付ける（録画で発案者として返事を書くため）
import { readFileSync } from "node:fs";
import { LibraryStore, creatorHashOf } from "file:///D:/IMPOSSIBLE_LAB/proxy/src/library/store.ts";
import { PublishBody } from "file:///D:/IMPOSSIBLE_LAB/proxy/src/library/schema.ts";

const [dir, bodyFile] = process.argv.slice(2);
const b = PublishBody.parse(JSON.parse(readFileSync(bodyFile, "utf8")));
const store = new LibraryStore({ dir });
const glb = Buffer.from(b.glbBase64, "base64");
const images = b.images.map((im) => ({ kind: im.kind, caption: im.caption, revision: im.revision, jpg: Buffer.from(im.jpgBase64, "base64") }));
const CREATOR = "ilab-record-creator-aoi-0001";
const r = store.publish(CREATOR, b.publication, glb, images);
const li = process.argv.indexOf("--creator-login");
if (li > 0) store.members.setCreatorLogin(creatorHashOf(CREATOR), process.argv[li + 1], process.argv[li + 2]);
console.log(JSON.stringify({ ...r, name: b.publication.invention?.name ?? null, images: images.length, glbBytes: glb.length }));
