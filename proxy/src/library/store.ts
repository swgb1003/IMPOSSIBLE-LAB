// 発明ライブラリの保存と操作（docs/PUBLISH_LIBRARY.md 3・7章）。PC の中だけで動かし、ネットには出さない。
// 保存先：<dir>/db.json（状態・数・登録・やりとり）と <dir>/pubs/<公開ID>.json・.glb（公開データと 3D）。
// 発案者の端末の鍵（creatorKey）はそのまま保存せず、ハッシュだけを持つ。依頼文などの本文はログに書かない。
import { consistencyProblems } from "./consistency.ts";
import { createHash, randomBytes } from "node:crypto";
import { existsSync, mkdirSync, readFileSync, renameSync, writeFileSync, rmSync } from "node:fs";
import path from "node:path";
import { HttpError } from "../http-util.ts";
import type { Invention, Publication } from "./schema.ts";
import { hashPassword } from "./auth.ts";
import {
  accountView, Members, whoKey,
  type CreatorLoginRecord, type MailRecord, type MailTokenRecord, type NoticeRecord, type OperatorRecord, type ReportRecord,
  type SessionRecord, type Who,
} from "./members.ts";
import { cadPartsOf, type CadPart } from "../cad.ts";
import type { Catalog } from "../catalog.ts";
import { needChecks } from "./needcheck.ts";

/**
 * 安全と体の負担に関わる計測（人がはさまれる・やけど・倒れる・落ちる・衝撃・首と体の負担・痛み・音・視界・車からの見え方・吊る・座る・坂で止まる）。
 * 仮想の計算で目安を満たしても安全を確かめたことにはならないので、だれでも見られるページでは合否と目安を出さない。
 * 計測の名前（key）は Quest のアプリの実験カタログ（catalog.json の experiments.metrics）と同じ。
 */
export const SAFETY_METRICS: ReadonlySet<string> = new Set([
  "pinchForceN", "surfaceTempC", "burnMarginC", "standTipDeg", "fallEnergyJ", "peakImpactG", "cushionCompression",
  "neckMomentNm", "viewBlockedRatio", "visibleM", "visibleMarginM",
  // アプリが安全と体の負担に関わるとする計測（SafetyCriteria.BodyAndSafetyMetrics・カタログの bodyOrSafety）も入れる。
  // 抜けていると、ロープの余裕や坂で止まる余裕に「目安を満たした」と出ていた（2026-12-09。食い違いは library.test.ts で確かめる）。
  // ただし体に付ける重さの比（mountLoadRatio）は、体に付ける発明の REALITY の実験すべてに付く共通の計測なので入れない
  // （入れると雨よけの実験などの合否まで消える）
  "walkLoadRatio", "bodyWeightRatio", "liftIndex", "handleOffMm", "operatingNoiseDb", "painRatio",
  "seatLoadRatio", "backTipRatio", "ropeSafetyRatio", "slopeHoldRatio",
  // 分野の実験（2026-12-25）
  "slamSpeedMps", "lowBackLoadRatio", "shoulderKPa", "buoyancyRatio", "tiltMarginDeg", "landingSpeedMps", "landingG", "openBladeCount", "scorchMarginC",
  "currentMargin", "fuseSec", "emergencyStopSec", "slipMargin", "leanMargin", "fallForceKN", "insideDb", "petHoldRatio", "swingLoadRatio",
]);
export const isSafetyExperiment = (e: { metrics: { key: string }[] }) => e.metrics.some((m) => SAFETY_METRICS.has(m.key));

/**
 * サイトに出す実験は REALITY（部品の重さと電力を入れた計算）だけ。
 * 前の版のアプリが公開した DREAM の記録は、公開データの形を変えずに、ここで出さないようにする。
 */
export const isShownExperiment = (e: { mode: string }) => e.mode === "reality";
type Experiment = Invention["experiments"][number];

/** 前の版のアプリが公開データに書いた「目安を満たした」「目安に届かない」を、画面と同じ「合格」「不合格」に読み替える（2026-12-27、D-119）。 */
export const passWords = (s: string) => s
  .replace(/(?:と|で、?)(?:合格の)?目安に届かない$/, "で不合格")
  .replace(/^目安を満たした/, "合格").replace(/^目安に届かない/, "不合格")
  .replace(/目安の (?=\d)/, "合格の基準の ");

/**
 * サイトに出す形の発明：実験は REALITY だけ。DREAM の実験の注記にしか無い計算の前提（空想の条件の説明など）は外す。
 * 改良で実験の結果が変わったか（resultChanged）は、REALITY の実験だけで比べ直す。課題の文の頭のモードの名前も外す。
 */
export function siteInvention(inv: Invention): Invention {
  const shown = inv.experiments.filter(isShownExperiment);
  const dreamNotes = new Set(inv.experiments.filter((e) => !isShownExperiment(e)).flatMap((e) => e.notes));
  const shownNotes = new Set(shown.flatMap((e) => e.notes));
  const keep = (s: string) => !dreamNotes.has(s) || shownNotes.has(s);
  return {
    ...inv,
    experiments: shown,
    revisions: inv.revisions.map((r) => ({ ...r, resultChanged: resultChangedAt(shown, r.revision) })),
    research: { ...inv.research, assumptions: inv.research.assumptions.filter(keep), simplified: inv.research.simplified.filter(keep) },
    // 前の版のアプリは「REALITY では〇〇が 30.7 % で、合格の目安に届かない」と書いていた
    developer: {
      ...inv.developer,
      spec: inv.developer.spec.map((x) => ({ ...x, note: passWords(x.note) })),
      challenges: inv.developer.challenges.map((c) => passWords(c.replace(/^REALITY では/, ""))),
    },
  };
}

/** その版の実験の主な計測か合否が、同じ実験（題名と条件が同じ）の前の版から変わったか。アプリの PublicationBuilder.ResultChanged と同じ考え方。 */
/** 同じ実験か：題名と条件がそろっている（改良の前後は、同じ実験どうしだけで比べる）。 */
const sameRunKey = (e: Experiment) => `${e.title}|${e.conditions.map((c) => `${c.label}=${c.value}`).join("・")}`;

function resultChangedAt(exps: Experiment[], revision: number) {
  const key = sameRunKey;
  for (const r of exps.filter((e) => e.revision === revision)) {
    const before = exps.filter((e) => e.revision < revision && key(e) === key(r)).at(-1);
    if (!before) continue;
    const a = before.metrics.find((m) => m.primary)?.value, b = r.metrics.find((m) => m.primary)?.value;
    if (a != null && b != null && Math.abs(a - b) > 1e-4) return true;
    if (before.passed !== r.passed) return true;
  }
  return false;
}

/** 一覧に出す実験の要約：REALITY の同じ実験の最初の版と最後の版の主な計測と、合否。 */
export interface ResultSummary {
  title: string; mode: "reality"; label: string; unit: string; lowerIsBetter: boolean;
  /** 目安（安全に関わる計測では空）。 */
  criteria: string;
  /** 安全に関わる計測（合否は null）。 */
  safety: boolean;
  /** 改良の前の版。主な計測の値が変わったときだけ（0 → 0 のような変わらない比べは出さない）。 */
  before: { revision: number; display: string; passed: boolean | null } | null;
  after: { revision: number; display: string; passed: boolean | null };
  /** 後の版で、偶然で決まる所を変えて計算し直した回数と、目安を満たした回数（安全に関わる計測と、計算していない実験には無い）。 */
  sweep: { runs: number; passed: number } | null;
}

/** 一覧の結果の欄：REALITY の実験だけで作る（無ければ null。サイトは「実験の結果はまだありません」と出す）。 */
export function resultSummary(inv: Invention): ResultSummary | null {
  const runs = inv.experiments.filter((e) => isShownExperiment(e) && e.metrics.some((m) => m.primary));
  if (runs.length === 0) return null;
  // いちばん多くの版で測った実験を選ぶ（改良の前後を比べられる）。同じなら新しい版で測ったもの。
  // 同じ実験は題名と条件の両方で決める（題名だけでまとめると、雨の強さを変えた実験を「改良の前 → 後」として比べていた。2026-12-09）
  const byTitle = new Map<string, typeof runs>();
  for (const r of runs) byTitle.set(sameRunKey(r), [...(byTitle.get(sameRunKey(r)) ?? []), r]);
  const revs = (g: typeof runs) => new Set(g.map((x) => x.revision)).size;
  const top = (g: typeof runs) => Math.max(...g.map((x) => x.revision));
  const group = [...byTitle.values()].sort((a, b) => revs(b) - revs(a) || top(b) - top(a))[0];
  const sorted = [...group].sort((a, b) => a.revision - b.revision);
  const last = sorted[sorted.length - 1];
  const first = sorted.find((r) => r.revision < last.revision) ?? null;
  const prev = (key: string) => first?.metrics.find((x) => x.key === key);
  const primaries = last.metrics.filter((x) => x.primary);
  // 主な計測が2つ以上あるときは、改良の前後で値が変わったものを出す
  const m = primaries.find((x) => { const p = prev(x.key); return p != null && p.value !== x.value; }) ?? primaries[0];
  const fm = prev(m.key);
  const safety = isSafetyExperiment(last);
  const pass = (p: boolean | null) => (safety ? null : p);
  return {
    title: last.title, mode: "reality", label: m.label, unit: m.unit, lowerIsBetter: m.lowerIsBetter,
    criteria: safety ? "" : last.criteria, safety,
    before: first && fm && fm.value !== m.value ? { revision: first.revision, display: fm.display, passed: pass(first.passed) } : null,
    after: { revision: last.revision, display: m.display, passed: pass(last.passed) },
    sweep: !safety && last.sweep ? { runs: last.sweep.runs, passed: last.sweep.passed } : null,
  };
}

/**
 * だれでも見られる発明の中身：名前・何をするものか・分類と、実験の結果の要点（REALITY の主な計測と、目安を満たしたか）。
 * 安全に関わる計測は、合否と目安を出さない（safety: true）。
 * 依頼の原文・部品としくみ・実験の条件とほかの計測・改良の履歴・計算の前提と課題は、ログインした開発者だけに見せる（detail）。
 */
export function publicInvention(inv: Invention) {
  const experiments = inv.experiments.filter(isShownExperiment);
  return {
    id: inv.id, revision: inv.revision, name: inv.name, summary: inv.summary, purpose: inv.purpose,
    tags: inv.tags, sceneTags: inv.sceneTags, mount: inv.mount,
    partCount: inv.parts.length, experimentCount: experiments.length,
    experiments: experiments.map((e) => {
      const safety = isSafetyExperiment(e);
      return {
        revision: e.revision, title: e.title, mode: e.mode, safety,
        passed: safety ? null : e.passed, criteria: safety ? "" : e.criteria,
        metrics: e.metrics.filter((m) => m.primary),
        // 偶然と係数の幅で計算し直した結果（合否の確かさ。安全に関わる計測は合否を出さないので載せない。2026-12-07）
        ...(safety ? {} : { sweep: e.sweep, coefRange: e.coefRange }),
        // サーバーで同じ計算をし直した照合の結果（プロキシが付けたもの。2026-12-07）
        serverCheck: e.serverCheck,
      };
    }),
  };
}

/** 詳しい内容（ログインした開発者など）：サイトに出す形の公開データ。実験には安全に関わる計測の印を足す。 */
function detailInvention(inv: Invention, catalog?: Catalog) {
  const v = siteInvention(inv);
  // 要望ごとに、公開した実験（REALITY）で確かめたか。カタログが無ければ付けない（サイトは確かめられない要望だけを出す）
  const checks = catalog ? needChecks(v.needs, v.experiments, catalog, v.revision) : null;
  return {
    ...v, partCount: v.parts.length, experimentCount: v.experiments.length,
    experiments: v.experiments.map((e) => ({ ...e, safety: isSafetyExperiment(e) })),
    needs: v.needs.map((n, i) => (checks ? { ...n, check: checks[i] } : n)),
  };
}

export const LIMITS = {
  maxPublications: 500,
  maxPerCreator: 100,
  maxAccounts: 200,
  maxThreads: 500,
  /** 同じ発明と開発者の組のやりとりの数（質問と採用を合わせて。2026-12-14）。 */
  maxThreadsPerPair: 5,
  /** 開発者ごとの、開いている採用の前の質問の数（2026-12-14）。 */
  maxOpenQuestions: 10,
  maxMessagesPerThread: 200,
  maxGlbBytes: 1536 * 1024,
  maxImageBytes: 300 * 1024,
  maxImages: 4,
};

export type PubStatus = "open" | "considering" | "adopted";
/** 終わったやりとりに言葉を送ったときの文（終わった訳ごと）。 */
const CLOSED_TEXT = {
  left: "採用した人が退会したため、このやりとりは終わりました",
  takedown: "運営が発明の公開を取り下げたため、このやりとりは終わりました",
  cancelled: "採用が取り消されたため、このやりとりは終わりました",
  declined: "発案者が採用を断ったため、このやりとりは終わりました",
  finished: "採用が終わったため、このやりとりは終わりました",
  ended: "この質問のやりとりは終わりました",
} as const;
export type SortKey = "wants" | "new" | "adoptions" | "name";
/** 採用の目的：研究のテーマ・製品化の検討。 */
export type AdoptPurpose = "research" | "product";
/** やりとりのどちらの側か。 */
type Side = "adopter" | "creator";
/** やりとりを開いた所：サイトか Quest か。 */
export type Via = "site" | "quest";

/**
 * 採用の終わり方（2026-12-14、SERVICE_READINESS 144）：cancelled は採用した人が取り消した・declined は発案者が断った・
 * finished はどちらかが採用を終えた。取り消した採用と断った採用は、採用の数に入れない（終えた採用は実績として数える）。
 */
export type AdoptionEnd = "cancelled" | "declined" | "finished";
/** やりとりを終える操作：cancel（採用した人が取り消す）・decline（発案者が断る）・finish（採用を終える）・end（採用の前の質問を終える）。 */
export type EndAction = "cancel" | "decline" | "finish" | "end";
/** 採用。revision と name は採用したときの版と名前（公開し直すと公開は変わるので、どれを採用したかを残す。2026-12-09 より前の採用には無い）。end が無い採用は進行中。 */
interface Adoption {
  id: string; accountId: string; reason: string; at: string; threadId: string; purpose?: AdoptPurpose; revision?: number; name?: string;
  end?: AdoptionEnd; endedAt?: string; endedBy?: Side; endNote?: string;
}
export interface ImageInput { kind: "stage" | "experiment" | "result"; caption: string; revision: number; jpg: Buffer }
interface ImageMeta { kind: ImageInput["kind"]; caption: string; revision: number }
interface Considering { accountId: string; at: string }
export interface PubRecord {
  id: string;
  creatorHash: string;
  inventionId: string;
  displayName: string;
  anonymous: boolean;
  consentVersion: string;
  consentAt: string;
  publishedAt: string;
  updatedAt: string;
  withdrawn: boolean;
  withdrawnBy: "creator" | "admin" | null;
  withdrawReason: string;
  /**
   * ほしい：VR は試した端末ごと、サイトはログインした人ごと（wantsMembers。どちらもハッシュ）。サイトに出すのは両方の合計だけ。
   * wantsSite は前の版のブラウザごとの記録。だれが押したか確かめられないので、今は数えない（記録は消さずに残す）。
   */
  wantsSite: string[];
  wantsVr: string[];
  wantsMembers?: string[];
  /** VR で呼び出して試した端末。 */
  tried: string[];
  considering: Considering[];
  adoptions: Adoption[];
  /** 詳しい内容を見た開発者（開発者ごとに最初と最後の時刻。運営が確かめる）。 */
  views?: { accountId: string; first: string; last: string }[];
  /** 見本（見本と明記して出す）。 */
  sample: boolean;
  /** 写真（pubs/<公開ID>.img<番号>.jpg）。 */
  images?: ImageMeta[];
}
/** 開発者の登録。名前・所属・専門・紹介は、採用した発明の発案者と運営にだけ見せる。 */
export interface AccountRecord {
  id: string; name: string; affiliation: string; field: string; intro: string;
  verified: boolean; createdAt: string; sample: boolean;
  /** ログイン（小文字にしたメールアドレスと、元に戻せない形のパスワード）。 */
  email?: string; passwordHash?: string; emailVerified?: boolean;
}
interface Message { id: string; from: Side; text: string; at: string }
interface Open { at: string; via: Via }
interface ThreadRecord {
  id: string; pubId: string; accountId: string; creatorHash: string; createdAt: string; messages: Message[];
  /** それぞれが最後に読んだ時刻。 */
  readAt?: { adopter?: string; creator?: string };
  /** それぞれが、相手の新しい言葉のあとに初めて開いた時刻と所（相手の言葉の下に出す）。 */
  opens?: { adopter?: Open[]; creator?: Open[] };
  /** question：採用の前の質問（開発者が採用する前に発案者へ聞く。採用したら同じ場で続ける。2026-12-14）。無ければ採用のやりとり。 */
  kind?: "question";
  /**
   * 採用した人が退会したら終わる。運営が発明を取り下げても終わる（closedBy: "takedown"。2026-12-09）。
   * 採用を取り消す・断る・終える、質問を終えるでも終わる（2026-12-14）。closedSide は終えた側、closedNote は終えた人が添えた言葉。
   */
  closed?: boolean;
  closedBy?: "left" | "takedown" | "cancelled" | "declined" | "finished" | "ended";
  closedSide?: Side; closedAt?: string; closedNote?: string;
}
/** やりとりから運営に送った、契約の相談。 */
/** 契約の相談。handledAt は運営が対応した時刻（済んだ相談は上限に数えない）。 */
export interface ConsultRecord { id: string; threadId: string; pubId: string; from: Side; text: string; at: string; handledAt?: string }
export interface Db {
  version: 1; pubs: PubRecord[]; accounts: AccountRecord[]; threads: ThreadRecord[];
  operators?: OperatorRecord[]; creatorLogins?: CreatorLoginRecord[]; sessions?: SessionRecord[]; mailTokens?: MailTokenRecord[];
  outbox?: MailRecord[]; notices?: NoticeRecord[]; reports?: ReportRecord[]; consults?: ConsultRecord[];
}

/** やりとりに加わる人。Quest は端末の鍵、サイトはログインした開発者か発案者。 */
export type Identity = Who;

export interface StoreOptions {
  dir: string;
  /** 部品と実験のカタログ。あれば、発明のページの要望ごとに実験で確かめたかを付ける（needcheck.ts）。 */
  catalog?: Catalog;
  now?: () => string;
  newId?: (prefix: string) => string;
  /** 本番（ILAB_ENV=production）。見本の人では入れず、運営には確認コードの設定を求める（SERVICE_READINESS 13）。 */
  production?: boolean;
}

const hash = (s: string) => createHash("sha256").update(s, "utf8").digest("hex");
/** 端末の鍵から、公開してよい発案者の ID を作る（鍵は戻せない）。 */
export const publicCreatorId = (creatorHash: string) => "c-" + hash("public:" + creatorHash).slice(0, 12);
export const creatorHashOf = (creatorKey: string) => hash("creator:" + creatorKey);

/** JPEG の見出しと大きさを確かめる（中身までは見ない）。 */
export function checkJpeg(b: Buffer): string | null {
  if (b.length < 4 || b[0] !== 0xff || b[1] !== 0xd8 || b[2] !== 0xff) return "写真は JPEG で送ってください";
  if (b.length > LIMITS.maxImageBytes) return `写真が大きすぎます（1枚 ${LIMITS.maxImageBytes / 1024} KB まで）`;
  return null;
}

/** GLB の見出しと JSON の区切りを確かめる（中身の三角形までは見ない）。 */
export function checkGlb(b: Buffer): string | null {
  if (b.length < 28) return "3D のファイルが短すぎます";
  if (b.length > LIMITS.maxGlbBytes) return `3D のファイルが大きすぎます（${LIMITS.maxGlbBytes / 1024} KB まで）`;
  if (b.readUInt32LE(0) !== 0x46546c67) return "glTF（GLB）のファイルではありません";
  if (b.readUInt32LE(4) !== 2) return "glTF の版が 2 ではありません";
  if (b.readUInt32LE(8) !== b.length) return "GLB の長さが合いません";
  const jsonLen = b.readUInt32LE(12);
  if (b.readUInt32LE(16) !== 0x4e4f534a || 20 + jsonLen > b.length) return "GLB の JSON の区切りが正しくありません";
  try {
    const j = JSON.parse(b.subarray(20, 20 + jsonLen).toString("utf8")) as { asset?: { version?: string } };
    if (j?.asset?.version !== "2.0") return "glTF の版が 2.0 ではありません";
  } catch { return "GLB の JSON を読めません"; }
  return null;
}

/**
 * だれでも取れる 3D から、部品の名前と種類を外す（形と色は残す）。
 * アプリの GLB は、部品ごとの節に部品の ID（core・shield など）と種類（extras.type）を入れている。部品の内訳は
 * 詳しい内容（ログインした開発者だけ）なので、だれでも見られる入口ではすべての name と extras を消す（2026-12-09）。
 * 3D の部品を押して光らせるのは、詳しい内容を読める人だけ（部品の一覧が無いと光らせない）なので、表示は変わらない。
 */
export function anonymizeGlb(b: Buffer): Buffer {
  const jsonLen = b.readUInt32LE(12);
  const j = JSON.parse(b.subarray(20, 20 + jsonLen).toString("utf8")) as Record<string, unknown>;
  const strip = (o: unknown) => { if (o && typeof o === "object") { delete (o as Record<string, unknown>).name; delete (o as Record<string, unknown>).extras; } };
  for (const [k, v] of Object.entries(j)) {
    if (Array.isArray(v)) v.forEach(strip);
    else if (k !== "asset") strip(v);
  }
  delete j.extras;
  if (j.asset && typeof j.asset === "object") delete (j.asset as Record<string, unknown>).extras;
  const text = Buffer.from(JSON.stringify(j), "utf8");
  const pad = (4 - (text.length % 4)) % 4;
  const json = Buffer.concat([text, Buffer.alloc(pad, 0x20)]);
  const rest = b.subarray(20 + jsonLen); // BIN の区切り（そのまま）
  const head = Buffer.alloc(20);
  head.writeUInt32LE(0x46546c67, 0); head.writeUInt32LE(2, 4); head.writeUInt32LE(20 + json.length + rest.length, 8);
  head.writeUInt32LE(json.length, 12); head.writeUInt32LE(0x4e4f534a, 16);
  return Buffer.concat([head, json, rest]);
}

export class LibraryStore {
  private dir: string;
  private catalog?: Catalog;
  private now: () => string;
  private newId: (prefix: string) => string;
  private db: Db = { version: 1, pubs: [], accounts: [], threads: [] };
  private pubData = new Map<string, Publication>();
  /** サイトの利用者（ログイン・メール・知らせ・通報）。 */
  readonly members: Members;

  constructor(o: StoreOptions) {
    this.dir = o.dir;
    this.catalog = o.catalog;
    this.now = o.now ?? (() => new Date().toISOString());
    this.newId = o.newId ?? ((p) => `${p}-${randomBytes(5).toString("hex")}`);
    mkdirSync(path.join(this.dir, "pubs"), { recursive: true });
    const dbPath = path.join(this.dir, "db.json");
    if (existsSync(dbPath)) {
      const raw = JSON.parse(readFileSync(dbPath, "utf8")) as Db;
      if (raw?.version !== 1) throw new Error("library/db.json の形式が非対応です");
      this.db = { ...raw, version: 1, pubs: raw.pubs ?? [], accounts: raw.accounts ?? [], threads: raw.threads ?? [] };
      for (const p of this.db.pubs) {
        const f = this.pubPath(p.id, ".json");
        if (existsSync(f)) this.pubData.set(p.id, JSON.parse(readFileSync(f, "utf8")) as Publication);
      }
      // 公開データが無い記録（手で消したなど）は出さない
      this.db.pubs = this.db.pubs.filter((p) => this.pubData.has(p.id));
    }
    this.members = new Members({ db: () => this.db, save: () => this.save(), now: this.now, newId: this.newId, production: o.production });
  }

  // ---------------- 保存 ----------------
  private pubPath(id: string, ext: string) {
    if (!/^[a-z0-9-]{3,40}$/.test(id)) throw new HttpError(400, "bad_id", "公開 ID が不正です");
    return path.join(this.dir, "pubs", id + ext);
  }
  private writeAtomic(file: string, data: string | Buffer) {
    const tmp = file + ".tmp";
    writeFileSync(tmp, data);
    renameSync(tmp, file);
  }
  private save() { this.writeAtomic(path.join(this.dir, "db.json"), JSON.stringify(this.db, null, 1)); }

  // ---------------- 公開（Quest から） ----------------
  /** 公開する。同じ端末の同じ発明はページを更新する（ほしい・採用の数は残し、取り下げていたら戻す）。 */
  publish(creatorKey: string, publication: Publication, glb: Buffer, images: ImageInput[] = []): { id: string; created: boolean } {
    const err = checkGlb(glb);
    if (err) throw new HttpError(400, "bad_glb", err);
    if (images.length > LIMITS.maxImages) throw new HttpError(400, "bad_image", `写真は ${LIMITS.maxImages} 枚までです`);
    for (const im of images) { const e = checkJpeg(im.jpg); if (e) throw new HttpError(400, "bad_image", e); }
    const creatorHash = creatorHashOf(creatorKey);
    const inv = publication.invention;
    // 計算し直しの元（DNA と計画）は保存しない（入口で照合に使ったあと。直接呼ばれたときも残さない）
    delete inv.recompute;
    const partIds = new Set(inv.parts.map((p) => p.id));
    if (partIds.size !== inv.parts.length) throw new HttpError(400, "bad_publication", "部品の ID が重なっています");
    // 部品表と実験の重さなどが食い違う公開は受け付けない（アプリでも同じ検査をしてから送る。D-61）
    const problems = consistencyProblems(inv);
    if (problems.length) throw new HttpError(400, "inconsistent", `数値が食い違っています：${problems.slice(0, 2).join(" / ")}`);
    let rec = this.db.pubs.find((p) => p.creatorHash === creatorHash && p.inventionId === inv.id);
    const now = this.now();
    const created = !rec;
    if (!rec) {
      if (this.db.pubs.length >= LIMITS.maxPublications) throw new HttpError(507, "library_full", "ライブラリーがいっぱいです");
      if (this.db.pubs.filter((p) => p.creatorHash === creatorHash).length >= LIMITS.maxPerCreator) throw new HttpError(429, "too_many", "この端末から公開できる数の上限です");
      rec = {
        id: this.newId("p"), creatorHash, inventionId: inv.id, displayName: "", anonymous: true,
        consentVersion: "", consentAt: "", publishedAt: now, updatedAt: now,
        withdrawn: false, withdrawnBy: null, withdrawReason: "",
        wantsSite: [], wantsVr: [], tried: [], considering: [], adoptions: [], sample: false,
      };
    }
    if (rec.withdrawn && rec.withdrawnBy === "admin") throw new HttpError(403, "taken_down", "運営が取り下げた発明は公開し直せません");
    const before = created ? null : { inv: this.pubData.get(rec.id)?.invention, anonymous: rec.anonymous, displayName: rec.displayName, withdrawn: rec.withdrawn };
    rec.displayName = publication.creator.anonymous ? "" : publication.creator.displayName.trim();
    rec.anonymous = publication.creator.anonymous || rec.displayName === "";
    rec.consentVersion = publication.consent.version;
    rec.consentAt = publication.consent.agreedAt;
    rec.updatedAt = now;
    rec.withdrawn = false; rec.withdrawnBy = null; rec.withdrawReason = "";
    this.writeAtomic(this.pubPath(rec.id, ".glb"), glb);
    // 写真は公開し直すたびに入れ替える
    for (let i = 0; i < LIMITS.maxImages; i++) rmSync(this.pubPath(rec.id, `.img${i}.jpg`), { force: true });
    images.forEach((im, i) => this.writeAtomic(this.pubPath(rec.id, `.img${i}.jpg`), im.jpg));
    rec.images = images.map((im) => ({ kind: im.kind, caption: im.caption, revision: im.revision }));
    this.writeAtomic(this.pubPath(rec.id, ".json"), JSON.stringify(publication));
    this.pubData.set(rec.id, publication);
    if (created) this.db.pubs.push(rec);
    // 採用した人と検討中の人に、公開し直したことと、変わったこと（版・名前・発案者の名前の出し方）を知らせる（SERVICE_READINESS 141）
    if (before) {
      const changes = this.publicChanges(before, rec, inv);
      if (before.withdrawn) this.notifyFollowers(rec, { kind: "republished", note: changes.join("・") });
      else if (changes.length) this.notifyFollowers(rec, { kind: "updated", note: changes.join("・") });
    }
    this.save();
    return { id: rec.id, created };
  }

  /** 公開し直したときに、採用した人と検討中の人に伝える違い：版・名前・発案者の名前の出し方。 */
  private publicChanges(before: { inv?: Invention; anonymous: boolean; displayName: string }, rec: PubRecord, inv: Invention) {
    const out: string[] = [];
    if (before.inv && before.inv.revision !== inv.revision) out.push(`Rev.${before.inv.revision} → Rev.${inv.revision}`);
    if (before.inv && before.inv.name !== inv.name) out.push(`名前「${before.inv.name}」→「${inv.name}」`);
    if (before.anonymous !== rec.anonymous) out.push(rec.anonymous ? "発案者の名前を出さない公開になりました" : `発案者の名前（${rec.displayName}）を出す公開になりました`);
    else if (!rec.anonymous && before.displayName !== rec.displayName) out.push(`発案者の名前「${before.displayName}」→「${rec.displayName}」`);
    return out;
  }

  /**
   * 採用した開発者（やりとりつき）と、検討中の開発者（採用していない人）に知らせる。退会した人には送らない（2026-12-09、SERVICE_READINESS 140・141）。
   * 運営が取り下げた理由（note）は発案者にだけ伝えるので、ここでは送らない。
   */
  private notifyFollowers(rec: PubRecord, n: { kind: "withdrawn" | "republished" | "updated"; note?: string; by?: "creator" | "admin" }) {
    const pubName = this.nameOf(rec.id);
    const exists = (id: string) => this.db.accounts.some((a) => a.id === id);
    // 取り消した・断られた・終えた採用の人には送らない（やりとりは終わっている。検討中なら検討中として送る）
    const live = rec.adoptions.filter((a) => !a.end);
    const adopters = new Set(live.map((a) => a.accountId));
    for (const a of live) {
      if (!exists(a.accountId)) continue;
      this.members.notify({ kind: "account", id: a.accountId }, { kind: n.kind, pubId: rec.id, pubName, threadId: a.threadId, ...(n.note ? { note: n.note } : {}), ...(n.by ? { by: n.by } : {}) });
    }
    for (const c of rec.considering) {
      if (adopters.has(c.accountId) || !exists(c.accountId)) continue;
      this.members.notify({ kind: "account", id: c.accountId }, { kind: n.kind, pubId: rec.id, pubName, ...(n.note ? { note: n.note } : {}), ...(n.by ? { by: n.by } : {}) });
    }
  }

  /** 発案者が取り下げる。採用した人と検討中の人に知らせる（やりとりは続けられる。SERVICE_READINESS 140）。 */
  withdraw(id: string, creatorKey: string) {
    const rec = this.pubOrThrow(id, true);
    if (rec.creatorHash !== creatorHashOf(creatorKey)) throw new HttpError(403, "not_owner", "この端末で公開した発明ではありません");
    if (!rec.withdrawn) {
      rec.withdrawn = true; rec.withdrawnBy = "creator"; rec.updatedAt = this.now();
      this.notifyFollowers(rec, { kind: "withdrawn", by: "creator" });
      this.save();
    }
    return { id, withdrawn: true };
  }

  /** Quest が自分の公開の状態・採用の知らせ・やりとりを取りにくる。 */
  mine(creatorKey: string) { return this.mineByHash(creatorHashOf(creatorKey)); }

  /** 発案者の公開（Quest と、サイトの自分のページ）。 */
  mineByHash(h: string) {
    return this.db.pubs.filter((p) => p.creatorHash === h).map((p) => ({
      id: p.id,
      inventionId: p.inventionId,
      revision: this.pubData.get(p.id)!.invention.revision,
      name: this.pubData.get(p.id)!.invention.name,
      status: p.withdrawn ? "withdrawn" : this.status(p),
      withdrawnBy: p.withdrawnBy,
      wants: this.wantsOf(p), // total は VR とサイトの両方で押した同じ人を1人と数えた合計
      tried: p.tried.length,
      // 取り消した採用と断った採用は出さない（やりとりの一覧には、終わったやりとりとして残る）。end は終えた採用（"finished"）
      adoptions: this.counted(p).map((a) => ({
        id: a.id, at: a.at, reason: a.reason, purpose: a.purpose ?? null, revision: a.revision ?? null, adopter: this.partner(a.accountId), threadId: a.threadId,
        end: a.end ?? null, ...this.threadCounts(a.threadId),
      })),
      considering: p.considering.length, publishedAt: p.publishedAt, sample: p.sample,
    }));
  }

  // ---------------- 一覧と1件（サイト・VR のライブラリ） ----------------
  list(q: { sort?: string; tag?: string; scene?: string; status?: string } = {}) {
    // 発案者の採用実績は、表示名で公開した公開中の発明だけで数える（発案者のページと同じ）。匿名の公開を足すと、
    // 匿名の発明が採用されたときに同じ人の表示名の発明の値も増え、匿名の公開と発案者を結び付けられる（2026-12-09）
    const adoptionsByCreator = new Map<string, number>();
    for (const p of this.db.pubs.filter((x) => !x.withdrawn && !x.anonymous)) adoptionsByCreator.set(p.creatorHash, (adoptionsByCreator.get(p.creatorHash) ?? 0) + this.counted(p).length);
    const creatorAdoptions = (p: PubRecord) => (p.anonymous ? null : adoptionsByCreator.get(p.creatorHash) ?? 0);
    let items = this.db.pubs.filter((p) => !p.withdrawn).map((p) => ({ rec: p, inv: this.pubData.get(p.id)!.invention }));
    if (q.tag) items = items.filter((x) => x.inv.tags.some((t) => t.id === q.tag));
    if (q.scene) items = items.filter((x) => x.inv.sceneTags.some((t) => t.id === q.scene));
    if (q.status) items = items.filter((x) => this.status(x.rec) === q.status);
    const sort = (["wants", "new", "adoptions", "name"] as const).includes(q.sort as SortKey) ? (q.sort as SortKey) : "wants";
    const wants = (p: PubRecord) => this.wantsOf(p);
    const newer = (a: PubRecord, b: PubRecord) => b.publishedAt.localeCompare(a.publishedAt);
    items.sort((a, b) => {
      switch (sort) {
        case "new": return newer(a.rec, b.rec);
        case "name": return a.inv.name.localeCompare(b.inv.name, "ja") || newer(a.rec, b.rec);
        // 匿名の発明は発案者の実績を出さないので後ろに回す
        case "adoptions": return ((creatorAdoptions(b.rec) ?? -1) - (creatorAdoptions(a.rec) ?? -1)) || newer(a.rec, b.rec);
        // ほしいは VR とサイトの合計で並べる（同じ数なら新しい順）
        default: return (wants(b.rec).total - wants(a.rec).total) || newer(a.rec, b.rec);
      }
    });
    return {
      sort,
      items: items.map(({ rec, inv }) => ({
        id: rec.id, name: inv.name, summary: inv.summary,
        tags: inv.tags, sceneTags: inv.sceneTags, mount: inv.mount, status: this.status(rec), revision: inv.revision,
        creator: this.creatorPublic(rec), creatorAdoptions: creatorAdoptions(rec),
        wants: wants(rec).total, wantsVr: wants(rec).vr, wantsSite: wants(rec).site,
        adoptions: this.counted(rec).length, considering: rec.considering.length,
        publishedAt: rec.publishedAt, updatedAt: rec.updatedAt, sample: rec.sample,
        result: resultSummary(inv),
        thumb: this.imagesOf(rec).find((m) => m.kind === "stage")?.url ?? null,
      })),
    };
  }

  /**
   * だれでも見られる1件：名前・何をするものか・3D と写真・実験の結果の要点・ほしいと採用の数。採用した人の名前は出さない。
   * ほしいは合計（wants。サイトはこれだけを出す）と、VR で試して押した人（wantsVr）・サイトでログインして押した人（wantsSite）を返す。
   */
  get(id: string) {
    const rec = this.pubOrThrow(id);
    const w = this.wantsOf(rec);
    return {
      id: rec.id, status: this.status(rec), sample: rec.sample, detail: false,
      publishedAt: rec.publishedAt, updatedAt: rec.updatedAt, consentVersion: rec.consentVersion,
      creator: this.creatorPublic(rec),
      // 製品にするときの発案者の希望（許諾ではない）。前の公開には無い
      terms: this.pubData.get(rec.id)!.creator.terms ?? null,
      wants: w.total, wantsVr: w.vr, wantsSite: w.site, adoptions: this.counted(rec).length, considering: rec.considering.length,
      images: this.shownImages(rec),
      invention: publicInvention(this.pubData.get(rec.id)!.invention),
    };
  }

  /**
   * 詳しい内容つきの1件。読めるのは、ログインした開発者・公開した発案者・運営だけ。
   * ほかの発案者には、だれでも見られる1件を返す（detail: false）。
   * 開発者が読んだら、その記録を残す（運営が確かめる）。開発者には、自分の採用と検討中の状態も返す。
   * どのログインにも、自分がほしいを押したか（wanted）と、自分が公開した発明か（own）を返す。
   * locked：メールアドレスを確認していない開発者。だれでも見られる1件と needVerify を返し、読んだ記録は残さない（SERVICE_READINESS 19）。
   */
  detail(id: string, who: Who, opts: { locked?: boolean } = {}) {
    const rec = this.pubOrThrow(id);
    const own = who.kind === "creator" && who.hash === rec.creatorHash;
    // VR で押した発案者も、押した人として扱う（数は1人）
    const wanted = !own && who.kind !== "operator" && ((rec.wantsMembers ?? []).includes(this.memberWant(who)) || (who.kind === "creator" && rec.wantsVr.includes(who.hash)));
    if (who.kind === "creator" && !own) return { ...this.get(id), mine: null, wanted, own };
    if (opts.locked) return { ...this.get(id), mine: null, wanted, own, needVerify: true };
    const inv = this.pubData.get(rec.id)!.invention;
    // cad：図面（STEP）と閉じた形（STL）をサーバーで作れるか（部品の形と位置の記録がある版だけ。2026-12-07）
    const page = { ...this.get(id), detail: true, invention: detailInvention(inv, this.catalog), cad: cadPartsOf(inv.parts).length > 0, wanted, own };
    if (who.kind !== "account") return { ...page, mine: null };
    this.accountOrThrow(who.id);
    const now = this.now();
    const views = (rec.views ??= []);
    const v = views.find((x) => x.accountId === who.id);
    if (v) v.last = now; else views.push({ accountId: who.id, first: now, last: now });
    this.save();
    // adopted は進行中の採用。questionThreadId は開いている採用の前の質問、declined は発案者に断られたか（もう採用も質問もできない）、
    // lastEnd は進行中の採用が無いときの、最後の採用の終わり方（2026-12-14）
    const mineAdoptions = rec.adoptions.filter((x) => x.accountId === who.id);
    const a = mineAdoptions.find((x) => !x.end);
    const last = mineAdoptions[mineAdoptions.length - 1];
    const q = this.openQuestion(rec.id, who.id);
    return { ...page, mine: {
      adopted: !!a, threadId: a?.threadId ?? null, considering: rec.considering.some((c) => c.accountId === who.id),
      questionThreadId: q?.id ?? null, declined: mineAdoptions.some((x) => x.end === "declined"),
      lastEnd: !a && last?.end ? { end: last.end, at: last.endedAt ?? null, by: last.endedBy ?? null, threadId: last.threadId } : null,
    } };
  }

  /**
   * 図面（STEP）と形（STL）を作る部品（設計の部品で、形と位置の記録があるもの）。読めるのは、詳しい内容と同じ人
   * （ログインした開発者・公開した発案者・運営）だけ。記録の無い版は 404。key は作った図面を使い回す目印（公開し直すと変わる）。
   */
  cadSource(id: string, who: Who): { parts: CadPart[]; name: string; base: string; key: string } {
    const rec = this.pubOrThrow(id);
    if (who.kind === "creator" && who.hash !== rec.creatorHash) throw new HttpError(403, "detail_only", "図面は、ログインした開発者が取り出せます");
    const inv = this.pubData.get(rec.id)!.invention;
    const parts = cadPartsOf(inv.parts);
    if (!parts.length) throw new HttpError(404, "no_cad", "この版には部品の形と位置の記録が無いので、図面を作れません");
    return { parts, name: `${inv.name} Rev.${inv.revision}`, base: `${rec.id}-rev${inv.revision}`, key: `${rec.id}@${rec.updatedAt}` };
  }

  /** 公開の状態（サイトの画面の入口で、見つからない・取り下げたを分ける）。 */
  pubState(id: string): "live" | "withdrawn" | "missing" {
    const rec = this.db.pubs.find((p) => p.id === id);
    return !rec ? "missing" : rec.withdrawn ? "withdrawn" : "live";
  }

  /** 1件のページの HTML に入れる題名・説明・写真（だれでも見られる内容だけ）。公開中でなければ null。 */
  pageMeta(id: string) {
    const rec = this.db.pubs.find((p) => p.id === id && !p.withdrawn);
    const inv = rec ? this.pubData.get(rec.id)?.invention : undefined;
    if (!rec || !inv) return null;
    const images = this.shownImages(rec);
    const image = images.find((m) => m.kind === "stage") ?? images[0];
    return { name: inv.name, summary: inv.summary, image: image?.url ?? null, imageAlt: image?.caption ?? "", sample: rec.sample, updatedAt: rec.updatedAt };
  }

  /** サイトマップに載せる公開中の発明。 */
  sitemap() {
    return this.db.pubs.filter((p) => !p.withdrawn).map((p) => ({ id: p.id, updatedAt: p.updatedAt }));
  }

  /** だれでも取れる 3D（部品の名前と種類を外したもの）。 */
  model(id: string): Buffer {
    return anonymizeGlb(this.fullModel(id));
  }

  /** 部品の名前と種類が入った 3D（詳しい内容を読める人だけ。入口で確かめる）。 */
  fullModel(id: string, who?: Who): Buffer {
    const rec = this.pubOrThrow(id);
    if (who?.kind === "creator" && who.hash !== rec.creatorHash) throw new HttpError(403, "detail_only", "部品ごとの 3D は、ログインした開発者が読めます");
    return readFileSync(this.pubPath(rec.id, ".glb"));
  }

  image(id: string, n: number): Buffer {
    const rec = this.pubOrThrow(id);
    if (!Number.isInteger(n) || n < 0 || n >= (rec.images?.length ?? 0)) throw new HttpError(404, "not_found", "写真が見つかりません");
    return readFileSync(this.pubPath(rec.id, `.img${n}.jpg`));
  }

  private imagesOf(rec: PubRecord) {
    return (rec.images ?? []).map((m, i) => ({ ...m, url: `/library/${rec.id}/images/${i}.jpg` }));
  }

  /**
   * ページに出す写真：発明台の写真と、REALITY の実験がある版の実験と結果の写真（DREAM だけの版の写真は出さない）。
   * 前の版のアプリが書いた説明の「REALITY で」も外す（Rev.3 を REALITY で測ると → Rev.3 を測ると）。
   */
  private shownImages(rec: PubRecord) {
    const revs = new Set(this.pubData.get(rec.id)!.invention.experiments.filter(isShownExperiment).map((e) => e.revision));
    return this.imagesOf(rec).filter((m) => m.kind === "stage" || revs.has(m.revision))
      .map((m) => ({ ...m, caption: passWords(m.caption.replace(/ ?(?:REALITY|DREAM) ?で/g, "")) }));
  }

  // ---------------- ほしい・試した ----------------
  /**
   * ほしいの数。VR は試した端末ごと（発案者の端末は数えない）、サイトはログインした人ごと。
   * 前の版のブラウザごとの記録（wantsSite）は、だれが押したか確かめられないので数えない。
   */
  private wantsOf(p: PubRecord) {
    const vrHashes = p.wantsVr.filter((h) => h !== p.creatorHash);
    const members = p.wantsMembers ?? [];
    // 同じ発案者が VR とサイトの両方で押したら、1人と数える
    const both = vrHashes.filter((h) => members.includes(this.memberWant({ kind: "creator", hash: h }))).length;
    return { vr: vrHashes.length, site: members.length, total: vrHashes.length + members.length - both };
  }
  private wantsView(p: PubRecord) { const w = this.wantsOf(p); return { wants: w.total, wantsVr: w.vr, wantsSite: w.site }; }
  private memberWant(who: Who) { return hash("member:" + whoKey(who)); }

  /** サイトのほしい（ログインした人ごとに1回）。運営は押せない。発案者が自分の発明に押しても数えない（own）。 */
  wantSite(id: string, who: Who) {
    const rec = this.pubOrThrow(id);
    if (who.kind === "operator") throw new HttpError(403, "forbidden", "運営のアカウントでは、ほしいは押せません");
    if (who.kind === "account") this.accountOrThrow(who.id);
    const own = who.kind === "creator" && who.hash === rec.creatorHash;
    let added = false;
    if (!own) {
      const h = this.memberWant(who);
      const list = (rec.wantsMembers ??= []);
      if (!list.includes(h)) { list.push(h); added = true; this.save(); }
    }
    return { added, own, ...this.wantsView(rec) };
  }

  /**
   * サイトのほしいを取り消す（2026-12-14）。発案者は、同じ鍵で VR で押したほしいも取り消す（サイトでは1人として出しているので）。
   * 押していなければ何もしない（removed: false）。
   */
  unwantSite(id: string, who: Who) {
    const rec = this.pubOrThrow(id);
    if (who.kind === "operator") throw new HttpError(403, "forbidden", "運営のアカウントでは、ほしいは押せません");
    if (who.kind === "account") this.accountOrThrow(who.id);
    const h = this.memberWant(who);
    const before = (rec.wantsMembers ?? []).length + rec.wantsVr.length;
    if (rec.wantsMembers) rec.wantsMembers = rec.wantsMembers.filter((x) => x !== h);
    if (who.kind === "creator") rec.wantsVr = rec.wantsVr.filter((x) => x !== who.hash);
    const removed = (rec.wantsMembers ?? []).length + rec.wantsVr.length !== before;
    if (removed) this.save();
    return { removed, ...this.wantsView(rec) };
  }

  /** VR で呼び出して試した（端末ごとに1回）。 */
  tried(id: string, creatorKey: string) {
    const rec = this.pubOrThrow(id);
    const h = creatorHashOf(creatorKey);
    const added = !rec.tried.includes(h);
    if (added) { rec.tried.push(h); this.save(); }
    return { added, tried: rec.tried.length };
  }

  /** VR のほしい（試した端末だけ、端末ごとに1回）。発案者が自分の発明に押しても数えない（own）。 */
  wantVr(id: string, creatorKey: string) {
    const rec = this.pubOrThrow(id);
    const h = creatorHashOf(creatorKey);
    if (h === rec.creatorHash) return { added: false, own: true, ...this.wantsView(rec) };
    if (!rec.tried.includes(h)) throw new HttpError(409, "not_tried", "VR で試してから、ほしいを押してください");
    const added = !rec.wantsVr.includes(h);
    if (added) { rec.wantsVr.push(h); this.save(); }
    return { added, own: false, ...this.wantsView(rec) };
  }

  // ---------------- 検討中・採用（登録した開発者） ----------------
  consider(id: string, accountId: string) {
    const rec = this.pubOrThrow(id);
    this.accountOrThrow(accountId);
    if (!rec.considering.some((c) => c.accountId === accountId)) {
      rec.considering.push({ accountId, at: this.now() });
      // 検討中は、だれかを伝えない（名前が伝わるのは採用したときだけ）
      this.members.notify({ kind: "creator", hash: rec.creatorHash }, { kind: "considering", pubId: rec.id, pubName: this.nameOf(rec.id) });
      this.save();
    }
    return { status: this.status(rec), considering: true };
  }

  /** 検討中を取り消す（発案者への知らせは送らない）。 */
  unconsider(id: string, accountId: string) {
    const rec = this.pubOrThrow(id);
    this.accountOrThrow(accountId);
    const before = rec.considering.length;
    rec.considering = rec.considering.filter((c) => c.accountId !== accountId);
    if (rec.considering.length !== before) this.save();
    return { status: this.status(rec), considering: false };
  }

  /**
   * 採用する。採用した人と発案者の2人だけが読めるやりとりの場を作る。目的は研究のテーマか製品化の検討。
   * 進行中の採用は1人1つ。取り消した・終えた採用のあとは採用し直せるが、発案者に断られたらもう採用できない（2026-12-14）。
   * 採用の前の質問が開いていたら、新しい場は作らず、その場を採用のやりとりにする（それまでの言葉を残す）。
   */
  adopt(id: string, accountId: string, reason: string, purpose?: AdoptPurpose) {
    const rec = this.pubOrThrow(id);
    const acc = this.accountOrThrow(accountId);
    if (rec.adoptions.some((a) => a.accountId === accountId && !a.end)) throw new HttpError(409, "already_adopted", "すでに採用しています");
    this.refuseIfDeclined(rec, accountId);
    const asked = this.openQuestion(rec.id, accountId);
    if (!asked) this.checkNewThread(rec, accountId);
    const now = this.now();
    const thread: ThreadRecord = asked ?? { id: this.newId("t"), pubId: rec.id, accountId, creatorHash: rec.creatorHash, createdAt: now, messages: [] };
    const inv = this.pubData.get(rec.id)!.invention;
    const adoption: Adoption = { id: this.newId("a"), accountId, reason: reason.trim(), at: now, threadId: thread.id, ...(purpose ? { purpose } : {}), revision: inv.revision, name: inv.name };
    rec.adoptions.push(adoption);
    if (asked) delete asked.kind; else this.db.threads.push(thread);
    this.members.notify({ kind: "creator", hash: rec.creatorHash }, { kind: "adopted", pubId: rec.id, pubName: this.nameOf(rec.id), threadId: thread.id, fromName: acc.name });
    this.save();
    return { status: this.status(rec), adoptionId: adoption.id, threadId: thread.id };
  }

  /**
   * 採用の前に発案者へ質問する（2026-12-14、SERVICE_READINESS 144）。採用と同じ2人だけのやりとりの場を「質問」として開く。
   * 発案者には、採用と同じく開発者の名前・所属・専門・紹介が伝わる。採用している人・断られた人は送れない。
   * 開いている質問は、発明ごとに1つ・開発者ごとに 10 まで。
   */
  ask(id: string, accountId: string, text: string) {
    const rec = this.pubOrThrow(id);
    const acc = this.accountOrThrow(accountId);
    if (rec.adoptions.some((a) => a.accountId === accountId && !a.end)) throw new HttpError(409, "already_adopted", "採用しているので、やりとりの場で聞いてください");
    this.refuseIfDeclined(rec, accountId);
    if (this.openQuestion(rec.id, accountId)) throw new HttpError(409, "already_asked", "この発明への質問のやりとりが、もう開いています");
    if (this.db.threads.filter((t) => t.kind === "question" && !t.closed && t.accountId === accountId).length >= LIMITS.maxOpenQuestions) {
      throw new HttpError(429, "too_many", `開いている質問は ${LIMITS.maxOpenQuestions} までです。済んだ質問を終えてから送ってください`);
    }
    this.checkNewThread(rec, accountId);
    const now = this.now();
    const thread: ThreadRecord = {
      id: this.newId("t"), pubId: rec.id, accountId, creatorHash: rec.creatorHash, createdAt: now, kind: "question",
      messages: [{ id: this.newId("m"), from: "adopter", text: text.trim(), at: now }], readAt: { adopter: now },
    };
    this.db.threads.push(thread);
    this.members.notify({ kind: "creator", hash: rec.creatorHash }, { kind: "question", pubId: rec.id, pubName: this.nameOf(rec.id), threadId: thread.id, fromName: acc.name });
    this.save();
    return { threadId: thread.id };
  }

  /**
   * やりとりを終える（2026-12-14、SERVICE_READINESS 144）。採用のやりとりでは、採用した人は取り消す（cancel）か終える（finish）、
   * 発案者は断る（decline）か終える（finish）。採用の前の質問は、どちらからでも終える（end）。相手に知らせ、やりとりは読めるまま残す。
   * note は終える人が添える言葉（相手に見せる。無くてもよい）。
   */
  endThread(id: string, who: Identity, action: EndAction, note: string) {
    const t = this.threadFor(id, who);
    if (t.closed) throw new HttpError(409, "closed", "このやりとりはもう終わっています");
    const side = this.sideOf(who);
    const rec = this.db.pubs.find((p) => p.id === t.pubId);
    const adoption = t.kind === "question" ? undefined : rec?.adoptions.find((a) => a.threadId === t.id);
    const allowed: EndAction[] = t.kind === "question" ? ["end"] : side === "adopter" ? ["cancel", "finish"] : ["decline", "finish"];
    if (!allowed.includes(action) || (t.kind !== "question" && !adoption)) throw new HttpError(400, "bad_action", "このやりとりでは、その操作はできません");
    const now = this.now();
    const closedBy = ({ cancel: "cancelled", decline: "declined", finish: "finished", end: "ended" } as const)[action];
    const trimmed = note.trim();
    if (adoption) {
      adoption.end = closedBy as AdoptionEnd; adoption.endedAt = now; adoption.endedBy = side;
      if (trimmed) adoption.endNote = trimmed;
    }
    t.closed = true; t.closedBy = closedBy; t.closedSide = side; t.closedAt = now;
    if (trimmed) t.closedNote = trimmed;
    const fromName = side === "creator" ? (rec ? this.creatorPublic(rec).name : "発案者") : this.partner(t.accountId).name;
    const to: Who = side === "creator" ? { kind: "account", id: t.accountId } : { kind: "creator", hash: t.creatorHash };
    // 退会した人には送らない
    if (to.kind === "creator" || this.db.accounts.some((a) => a.id === t.accountId)) {
      this.members.notify(to, { kind: "ended", end: closedBy, pubId: t.pubId, pubName: this.nameOf(t.pubId), threadId: t.id, fromName, ...(trimmed ? { note: trimmed } : {}) });
    }
    this.save();
    return this.threadView(t, who);
  }

  // ---------------- 開発者の登録 ----------------
  /** 登録を作る。メールアドレスとパスワードを付けるとログインできる（見本とテストでは付けないこともある）。 */
  createAccount(input: { name: string; affiliation: string; field: string; intro: string; email?: string; password?: string }) {
    if (this.db.accounts.length >= LIMITS.maxAccounts) throw new HttpError(507, "library_full", "登録の数の上限です");
    let email: string | undefined;
    if (input.email != null) {
      email = this.members.checkEmail(input.email);
      if (this.members.emailTaken(email)) throw new HttpError(409, "email_taken", "このメールアドレスはすでに登録されています");
    }
    if (input.password != null) this.members.checkNewPassword(input.password);
    const a: AccountRecord = {
      id: this.newId("u"), name: input.name.trim(), affiliation: input.affiliation.trim(),
      field: input.field.trim(), intro: input.intro.trim(), verified: false, createdAt: this.now(), sample: false,
      ...(email ? { email, emailVerified: false } : {}),
      ...(input.password != null ? { passwordHash: hashPassword(input.password) } : {}),
    };
    this.db.accounts.push(a);
    this.save();
    return accountView(a);
  }

  /** サイトの新規登録：登録してログインし、確認のメールを送る。 */
  signup(input: { name: string; affiliation: string; field: string; intro: string; email: string; password: string }) {
    const v = this.createAccount(input);
    this.members.sendVerification(this.accountOrThrow(v.id));
    return { kind: "account" as const, id: v.id };
  }

  /** 自分の登録を直す（名前・所属・専門・紹介）。 */
  updateProfile(id: string, input: { name: string; affiliation: string; field: string; intro: string }) {
    const a = this.accountOrThrow(id);
    a.name = input.name.trim(); a.affiliation = input.affiliation.trim(); a.field = input.field.trim(); a.intro = input.intro.trim();
    this.save();
    return this.members.me({ kind: "account", id });
  }

  /**
   * 退会：登録とログインを消す。採用の記録は「退会した人」として残し、やりとりは終える。
   * 検討中・ほしい・この人が送った契約の相談も消す（2026-12-03：ほしいと相談が残っていた）。
   */
  deleteAccount(id: string, password: string) {
    const who: Who = { kind: "account", id };
    this.members.confirmPassword(who, password);
    this.db.accounts = this.db.accounts.filter((a) => a.id !== id);
    const want = this.memberWant(who);
    for (const p of this.db.pubs) {
      p.considering = p.considering.filter((c) => c.accountId !== id);
      if (p.wantsMembers) p.wantsMembers = p.wantsMembers.filter((h) => h !== want);
    }
    const mine = new Set(this.db.threads.filter((t) => t.accountId === id).map((t) => t.id));
    if (this.db.consults) this.db.consults = this.db.consults.filter((c) => !(mine.has(c.threadId) && c.from === "adopter"));
    for (const t of this.db.threads) if (t.accountId === id && !t.closed) { t.closed = true; t.closedBy = "left"; }
    this.members.dropNoticesOf(who);
    this.members.endAllSessions(who);
    this.save();
    return { deleted: true };
  }

  /** 運営に見せる開発者の一覧（メールアドレスと確認の状態、採用した数、詳しい内容を見た発明の数）。ほかの人には一覧を見せない。 */
  adminAccounts() {
    const live = this.db.pubs.filter((p) => !p.withdrawn);
    return this.db.accounts.map((a) => ({
      ...accountView(a), email: a.email ?? "", emailVerified: a.emailVerified ?? false,
      adoptions: live.filter((p) => this.counted(p).some((x) => x.accountId === a.id)).length,
      viewed: live.filter((p) => (p.views ?? []).some((x) => x.accountId === a.id)).length,
    }));
  }

  /** 表示名で公開している発案者の一覧。匿名の公開は出さない。 */
  listCreators() {
    const byId = new Map<string, { publicId: string; name: string; published: number }>();
    for (const p of this.db.pubs.filter((x) => !x.withdrawn && !x.anonymous)) {
      const id = publicCreatorId(p.creatorHash);
      const c = byId.get(id) ?? { publicId: id, name: p.displayName, published: 0 };
      c.published++;
      byId.set(id, c);
    }
    return [...byId.values()];
  }

  /**
   * 自分のページ：採用した発明と検討中の発明。採用した発明は、取り下げられても残す（やりとりを開けるように。2026-12-09）。
   * revision は採用した版（前の採用には無い）、currentRevision は今の公開の版、withdrawnBy は取り下げた人（公開中は null）。
   * 発明ごとに最後の採用を出す。end は終わり方（進行中は null）、endedBy は終えた側（2026-12-14）。
   */
  accountActivity(id: string) {
    this.accountOrThrow(id);
    const live = this.db.pubs.filter((p) => !p.withdrawn);
    const ongoing = (p: PubRecord) => p.adoptions.some((x) => x.accountId === id && !x.end);
    return {
      adopted: this.db.pubs.filter((p) => p.adoptions.some((x) => x.accountId === id))
        .map((p) => {
          const mine = p.adoptions.filter((x) => x.accountId === id);
          const a = mine.find((x) => !x.end) ?? mine[mine.length - 1];
          return { id: p.id, name: this.nameOf(p.id), at: a.at, threadId: a.threadId, revision: a.revision ?? null,
            currentRevision: this.pubData.get(p.id)!.invention.revision, withdrawnBy: p.withdrawn ? p.withdrawnBy : null,
            end: a.end ?? null, endedAt: a.endedAt ?? null, endedBy: a.endedBy ?? null };
        }),
      considering: live.filter((p) => p.considering.some((x) => x.accountId === id) && !ongoing(p))
        .map((p) => ({ id: p.id, name: this.nameOf(p.id), at: p.considering.find((x) => x.accountId === id)!.at })),
    };
  }

  /** 発案者のページ：表示名で公開した発明だけで作る（匿名の公開は数えない・出さない）。 */
  creator(publicId: string) {
    const pubs = this.db.pubs.filter((p) => !p.withdrawn && !p.anonymous && publicCreatorId(p.creatorHash) === publicId);
    if (pubs.length === 0) throw new HttpError(404, "not_found", "発案者が見つかりません");
    const latest = [...pubs].sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))[0];
    return {
      publicId, displayName: latest.displayName,
      published: pubs.length, adopted: pubs.filter((p) => this.counted(p).length > 0).length,
      inventions: pubs.map((p) => {
        const inv = this.pubData.get(p.id)!.invention;
        return { id: p.id, name: inv.name, summary: inv.summary, status: this.status(p), publishedAt: p.publishedAt,
          wants: this.wantsOf(p).total, adoptions: this.counted(p).length };
      }),
    };
  }

  // ---------------- やりとり ----------------
  threads(who: Identity) {
    return this.db.threads.filter((t) => this.isMember(t, who)).map((t) => this.threadView(t, who));
  }

  /**
   * 1件を読む（読んだ時刻を残し、このやりとりの知らせを読んだことにする）。
   * via：サイトで開いたか Quest で開いたか。相手の新しい言葉のあとに初めて開いた時刻を、相手に見せる。
   */
  thread(id: string, who: Identity, via: Via = "site") {
    const t = this.threadFor(id, who);
    const now = this.now();
    const side = this.sideOf(who);
    t.readAt = { ...(t.readAt ?? {}), [side]: now };
    this.noteOpen(t, side, via, now);
    const view = { ...this.threadView(t, who), messages: t.messages.map((m) => ({ ...m })) };
    this.members.readNotices(who, t.id);
    this.save();
    return view;
  }

  postMessage(id: string, who: Identity, text: string, via: Via = "site") {
    const t = this.threadFor(id, who);
    if (t.closed) throw new HttpError(410, "closed", CLOSED_TEXT[t.closedBy ?? "left"]);
    if (t.messages.length >= LIMITS.maxMessagesPerThread) throw new HttpError(429, "too_many", "このやりとりの上限に達しました");
    const from = this.sideOf(who);
    const at = this.now();
    // 書いた人は、それまでの相手の言葉を開いている
    this.noteOpen(t, from, via, at);
    const m: Message = { id: this.newId("m"), from, text: text.trim(), at };
    t.messages.push(m);
    t.readAt = { ...(t.readAt ?? {}), [from]: m.at };
    const rec = this.db.pubs.find((p) => p.id === t.pubId);
    const fromName = from === "creator" ? (rec ? this.creatorPublic(rec).name : "発案者") : this.partner(t.accountId).name;
    const to: Who = from === "creator" ? { kind: "account", id: t.accountId } : { kind: "creator", hash: t.creatorHash };
    this.members.notify(to, { kind: "message", pubId: t.pubId, pubName: this.nameOf(t.pubId), threadId: t.id, fromName });
    this.save();
    return m;
  }

  /** やりとりの当事者が、製品化の条件などを運営に相談する（運営の画面に出る。相手には見せない）。 */
  consult(threadId: string, who: Identity, text: string) {
    const t = this.threadFor(threadId, who);
    if (t.kind === "question") throw new HttpError(409, "not_adopted", "契約の相談は、採用してからできます");
    const list = this.db.consults ?? [];
    // 上限は、運営がまだ対応していない相談の数（対応した相談は数えない）
    if (list.filter((c) => !c.handledAt).length >= 500) throw new HttpError(507, "too_many", "相談の数の上限です");
    const rec: ConsultRecord = { id: this.newId("k"), threadId: t.id, pubId: t.pubId, from: this.sideOf(who), text: text.trim(), at: this.now() };
    this.db.consults = [...list, rec];
    this.save();
    return { id: rec.id, at: rec.at };
  }

  /** 運営が相談に対応した印を付ける（done=false で外す）。 */
  handleConsult(id: string, done: boolean) {
    const c = (this.db.consults ?? []).find((x) => x.id === id);
    if (!c) throw new HttpError(404, "not_found", "相談が見つかりません");
    if (done) c.handledAt ??= this.now(); else delete c.handledAt;
    this.save();
    return { id, handledAt: c.handledAt ?? null };
  }

  /** 運営に見せる契約の相談（新しい順。発明の名前と、送った人・相手の名前つき）。 */
  consults() {
    return [...(this.db.consults ?? [])].reverse().map((c) => {
      const t = this.db.threads.find((x) => x.id === c.threadId);
      const rec = this.db.pubs.find((p) => p.id === c.pubId);
      const adopter = t ? this.partner(t.accountId).name : "";
      const creator = rec ? this.creatorPublic(rec).name : "発案者";
      return { ...c, pubName: this.nameOf(c.pubId), fromName: c.from === "creator" ? creator : adopter, toName: c.from === "creator" ? adopter : creator };
    });
  }

  // ---------------- 運営 ----------------
  /** 所属の印（運営の画面だけの、形だけの印）。所属を確かめる仕組みができるまで、本人には知らせず、ほかの画面にも出さない（SERVICE_READINESS 19）。 */
  verifyAccount(id: string, verified: boolean) {
    const a = this.accountOrThrow(id);
    a.verified = verified;
    this.save();
    return { id, verified };
  }

  /**
   * 規約に反する公開を運営が取り下げる（発案者は公開し直せない）。この発明の通報は片づける。
   * 採用した人と検討中の人にも知らせ（理由は発案者にだけ）、この発明のやりとりは終える（SERVICE_READINESS 140）。
   */
  takedown(id: string, reason: string) {
    const rec = this.pubOrThrow(id, true);
    const already = rec.withdrawn && rec.withdrawnBy === "admin";
    rec.withdrawn = true; rec.withdrawnBy = "admin"; rec.withdrawReason = reason.trim(); rec.updatedAt = this.now();
    for (const r of this.db.reports ?? []) if (r.pubId === id && r.status === "open") { r.status = "takedown"; r.resolvedAt = this.now(); r.note = reason.trim(); }
    this.members.notify({ kind: "creator", hash: rec.creatorHash }, { kind: "takedown", pubId: rec.id, pubName: this.nameOf(rec.id), note: reason.trim() });
    if (!already) this.notifyFollowers(rec, { kind: "withdrawn", by: "admin" });
    for (const t of this.db.threads) if (t.pubId === rec.id && !t.closed) { t.closed = true; t.closedBy = "takedown"; }
    this.save();
    return { id, withdrawn: true };
  }

  /** 通報する（公開中の発明だけ）。 */
  report(id: string, reason: Parameters<Members["report"]>[1], detail: string) {
    const rec = this.pubOrThrow(id);
    return this.members.report(rec.id, reason, detail);
  }

  /** 通報の一覧（新しい順。発明の名前と今の状態つき）。 */
  reports() {
    return [...(this.db.reports ?? [])].reverse().map((r) => {
      const rec = this.db.pubs.find((p) => p.id === r.pubId);
      return { ...r, pubName: this.nameOf(r.pubId), pubStatus: rec ? (rec.withdrawn ? "withdrawn" : this.status(rec)) : "withdrawn" };
    });
  }

  /** 通報を片づける：問題なし、か取り下げ。 */
  resolveReport(reportId: string, action: "dismiss" | "takedown", note: string) {
    const r = this.members.reportOrThrow(reportId);
    if (r.status !== "open") throw new HttpError(409, "resolved", "この通報はすでに片づいています");
    if (action === "takedown") this.takedown(r.pubId, note || r.reason);
    else { r.status = "dismissed"; r.resolvedAt = this.now(); r.note = note.trim(); this.save(); }
    return { id: reportId, status: this.members.reportOrThrow(reportId).status };
  }

  adminList() {
    const open = (this.db.reports ?? []).filter((r) => r.status === "open");
    return this.db.pubs.map((p) => ({
      id: p.id, name: this.nameOf(p.id), status: p.withdrawn ? "withdrawn" : this.status(p),
      withdrawnBy: p.withdrawnBy, withdrawReason: p.withdrawReason, creator: this.creatorPublic(p),
      publishedAt: p.publishedAt, adoptions: this.counted(p).length, sample: p.sample, reports: open.filter((r) => r.pubId === p.id).length,
      viewers: (p.views ?? []).map((v) => ({ ...this.partner(v.accountId), first: v.first, last: v.last })),
    }));
  }

  // ---------------- 内部 ----------------
  private status(p: PubRecord): PubStatus {
    return this.counted(p).length > 0 ? "adopted" : p.considering.length > 0 ? "considering" : "open";
  }

  /** 採用の数に入れる採用（取り消した採用と断った採用は入れない。終えた採用は実績として入れる。2026-12-14）。 */
  private counted(p: PubRecord) { return p.adoptions.filter((a) => a.end !== "cancelled" && a.end !== "declined"); }

  /** 開いている採用の前の質問（発明と開発者ごとに1つまで）。 */
  private openQuestion(pubId: string, accountId: string) {
    return this.db.threads.find((t) => t.kind === "question" && !t.closed && t.pubId === pubId && t.accountId === accountId);
  }

  /** 発案者に採用を断られた開発者は、その発明をもう採用できず、質問も送れない。 */
  private refuseIfDeclined(rec: PubRecord, accountId: string) {
    if (rec.adoptions.some((a) => a.accountId === accountId && a.end === "declined")) {
      throw new HttpError(409, "declined", "発案者が採用を断ったので、この発明はもう採用も質問もできません");
    }
  }

  /** 新しいやりとりの場を作れるか：全体の上限と、同じ発明と開発者の組の上限（取り消しと採用し直しを繰り返して知らせを送り続けないように）。 */
  private checkNewThread(rec: PubRecord, accountId: string) {
    if (this.db.threads.length >= LIMITS.maxThreads) throw new HttpError(507, "library_full", "やりとりの数の上限です");
    if (this.db.threads.filter((t) => t.pubId === rec.id && t.accountId === accountId).length >= LIMITS.maxThreadsPerPair) {
      throw new HttpError(429, "too_many", "この発明とのやりとりの数の上限です");
    }
  }

  private pubOrThrow(id: string, includeWithdrawn = false) {
    const rec = this.db.pubs.find((p) => p.id === id);
    if (!rec) throw new HttpError(404, "not_found", "公開された発明が見つかりません");
    if (rec.withdrawn && !includeWithdrawn) throw new HttpError(410, "withdrawn", "この発明は公開を取り下げられました");
    return rec;
  }

  private accountOrThrow(id: string) {
    const a = this.db.accounts.find((x) => x.id === id);
    if (!a) throw new HttpError(404, "no_account", "登録が見つかりません");
    return a;
  }

  private creatorPublic(p: PubRecord) {
    return p.anonymous ? { name: "発案者", publicId: null } : { name: p.displayName, publicId: publicCreatorId(p.creatorHash) };
  }

  /** 採用で結びついた相手（発案者）と運営に見せる開発者。退会した人は名前を出さない。 */
  private partner(id: string) {
    const a = this.db.accounts.find((x) => x.id === id);
    if (!a) return { id, name: "退会した人", affiliation: "", field: "", intro: "", verified: false, gone: true };
    const v = accountView(a);
    return { id: v.id, name: v.name, affiliation: v.affiliation, field: v.field, intro: v.intro, verified: v.verified, gone: false };
  }

  private nameOf(pubId: string) { return this.pubData.get(pubId)?.invention.name ?? ""; }

  private isMember(t: ThreadRecord, who: Identity) {
    return who.kind === "creator" ? t.creatorHash === who.hash : who.kind === "account" ? t.accountId === who.id : false;
  }

  private threadFor(id: string, who: Identity) {
    const t = this.db.threads.find((x) => x.id === id);
    // 相手でない人には、やりとりがあるかどうかも見せない
    if (!t || !this.isMember(t, who)) throw new HttpError(404, "not_found", "やりとりが見つかりません");
    return t;
  }

  private threadCounts(threadId: string) {
    const t = this.db.threads.find((x) => x.id === threadId);
    const last = t?.messages[t.messages.length - 1];
    return { messageCount: t?.messages.length ?? 0, lastFrom: last?.from ?? null, lastAt: last?.at ?? null };
  }

  private sideOf(who: Identity): Side { return who.kind === "creator" ? "creator" : "adopter"; }

  /** このやりとりの採用（採用の前の質問には無い）。 */
  private adoptionOf(t: ThreadRecord) {
    if (t.kind === "question") return undefined;
    return this.db.pubs.find((p) => p.id === t.pubId)?.adoptions.find((a) => a.threadId === t.id);
  }

  /**
   * 開いた記録を残す。相手の新しい言葉（発案者には採用の理由も）のあとで初めて開いたときだけ足す
   * （開いている間に読み直しても増えない）。新しい 100 件まで。
   */
  private noteOpen(t: ThreadRecord, side: Side, via: Via, at: string) {
    const other = t.messages.filter((m) => m.from !== side);
    // 発案者には採用の理由も新しい言葉（質問から採用したやりとりは、採用した時刻）
    const reasonAt = side === "creator" ? (this.adoptionOf(t)?.at ?? t.createdAt) : "";
    const lastNew = [other[other.length - 1]?.at ?? "", reasonAt].sort().pop()!;
    const opens = ((t.opens ??= {})[side] ??= []);
    const lastOpen = opens[opens.length - 1]?.at ?? "";
    if (opens.length > 0 && lastOpen >= lastNew) return;
    opens.push({ at, via });
    if (opens.length > 100) opens.splice(0, opens.length - 100);
  }

  /**
   * 一覧と1件に出すやりとり。見ている人（who）から見て：
   * turn は返事を待っている側（you：あなたの返事待ち・partner：相手の返事待ち）。言葉がまだ無いときは、採用の理由への発案者の返事を待つ。
   * partnerOpens は相手が開いた時刻と所（自分の言葉の下に出す）。consultedAt は自分が運営に相談した最後の時刻。
   */
  private threadView(t: ThreadRecord, who?: Identity) {
    const rec = this.db.pubs.find((p) => p.id === t.pubId);
    const side: Side = who?.kind === "creator" ? "creator" : "adopter";
    const other: Side = side === "creator" ? "adopter" : "creator";
    const readAt = t.readAt?.[side] ?? "";
    const last = t.messages[t.messages.length - 1];
    const adoption = this.adoptionOf(t);
    // 返事を待つ側は、最後の言葉で決める。採用の理由が最後の言葉より新しければ、発案者の返事を待つ（質問から採用したとき）
    const lastFrom: Side | null = adoption && (!last || adoption.at > last.at) ? "adopter" : last?.from ?? null;
    const mineConsults = (this.db.consults ?? []).filter((c) => c.threadId === t.id && c.from === side);
    return {
      id: t.id, pubId: t.pubId, pubName: this.nameOf(t.pubId), createdAt: t.createdAt,
      // kind：採用のやりとり（adoption）か採用の前の質問（question）。you は見ている人の側。adoptedAt は採用した時刻（質問のあいだは null）
      kind: t.kind ?? "adoption", you: side, adoptedAt: adoption?.at ?? null,
      adopter: this.partner(t.accountId),
      creator: rec ? this.creatorPublic(rec) : { name: "発案者", publicId: null },
      reason: adoption?.reason ?? "",
      purpose: adoption?.purpose ?? null,
      // 採用した版と名前（前の採用には無い）と、今の公開の版。取り下げた人（公開中は null）。終わった訳（退会・運営の取り下げ）
      adoptedRevision: adoption?.revision ?? null, adoptedName: adoption?.name ?? null,
      currentRevision: this.pubData.get(t.pubId)?.invention.revision ?? null,
      withdrawnBy: rec?.withdrawn ? rec.withdrawnBy : null,
      closed: t.closed ?? false,
      closedBy: t.closed ? (t.closedBy ?? "left") : null,
      // 終えた側・時刻・添えた言葉（取り消す・断る・終えるで終わったときだけ）
      closedSide: t.closed ? (t.closedSide ?? null) : null, closedAt: t.closed ? (t.closedAt ?? null) : null, closedNote: t.closed ? (t.closedNote ?? "") : "",
      unread: who ? t.messages.filter((m) => m.from !== side && m.at > readAt).length : 0,
      turn: t.closed ? null : !lastFrom ? (side === "creator" ? "you" : "partner") : lastFrom === side ? "partner" : "you",
      partnerOpens: (t.opens?.[other] ?? []).map((o) => ({ ...o })),
      partnerReadAt: t.readAt?.[other] ?? null,
      consultedAt: mineConsults[mineConsults.length - 1]?.at ?? null,
      ...this.threadCounts(t.id),
    };
  }

  /**
   * 入口でしくみを紹介するための、見本の発明の詳しい内容（運営が作った見本だけ。実在の発案者の公開は出さない）。
   */
  showcase(id: string) {
    const rec = this.pubOrThrow(id);
    if (!rec.sample) throw new HttpError(403, "not_sample", "入口に出せるのは見本だけです");
    return { ...this.get(id), detail: true, invention: detailInvention(this.pubData.get(rec.id)!.invention) };
  }

  /** テスト・見本用：公開を見本として印を付ける。 */
  markSample(id: string, sample = true) { const r = this.pubOrThrow(id, true); r.sample = sample; this.save(); }
  /** 見本の開発者は、届かないアドレス（〇〇@sample.invalid）なので、確認済みとして扱う（PC の中のデモ用。本番では見本の人で入れない）。 */
  markSampleAccount(id: string, sample = true) { const a = this.accountOrThrow(id); a.sample = sample; if (sample && a.email) a.emailVerified = true; this.save(); }
  /** 見本用：見本の人にログインを付ける（パスワードはハッシュで受け取る）。 */
  setSampleLogin(id: string, email: string, passwordHash: string) {
    const a = this.accountOrThrow(id);
    if (!a.sample) throw new HttpError(400, "not_sample", "見本ではありません");
    a.email = email.toLowerCase(); a.passwordHash = passwordHash; a.emailVerified = true;
    this.save();
  }

  /** テスト用：保存先を消す。 */
  static wipe(dir: string) { rmSync(dir, { recursive: true, force: true }); }
}
