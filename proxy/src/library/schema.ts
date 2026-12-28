// 発明ライブラリ（IMPOSSIBLE LIBRARY）が受け取るデータの形（docs/PUBLISH_LIBRARY.md 3・7章）。
// Quest が公開ページの中身（表示する文・計算済みの値）を作って送り、ここでは形と大きさだけを確かめる。
// 知らない欄は捨てる。文字はそのまま保存し、サイトで表示するときに必ずエスケープする。
import { z } from "zod";

// 検証の失敗の文を日本語にする（Quest の画面と、サイトにそのまま出す。プロセス全体の設定）
z.config(z.locales.ja());

const text = (max: number) => z.string().max(max);
const line = (max: number) => z.string().max(max).refine((s) => !/[\r\n]/.test(s), "改行は使えません");
const num = (min: number, max: number) => z.number().finite().min(min).max(max);
const optNum = (min: number, max: number) => num(min, max).nullable();
const int = (min: number, max: number) => z.number().int().min(min).max(max);
/** 部品・発明の ID（アプリの DnaJson.IsSafeId と同じ文字）。 */
export const safeId = z.string().regex(/^[A-Za-z0-9_-]{1,64}$/, "ID に使えない文字があります");
const labeled = z.object({ id: line(32), label: line(40) });

/** 要望の確かめ方（アプリの FunctionNeed.Status と同じ。demonstrated は動作プログラムの動きで見せる）。 */
export const FunctionStatus = z.enum(["simulated", "simplified", "demonstrated", "unverifiable"]);

const need = z.object({
  need: line(120),
  status: FunctionStatus,
  blocks: z.array(labeled).max(8),
  /** 機能ではなく計測項目で確かめる要望の計測のキー（電池の持ち・部品代など）。前の公開には無い（2026-12-09）。 */
  metrics: z.array(line(40)).max(8).optional(),
  how: text(300),
  note: text(300),
});

const part = z.object({
  id: safeId,
  type: line(32),
  label: line(40),
  role: text(300),
  shape: line(40),
  material: line(40),
  sizeM: z.tuple([num(0, 10), num(0, 10), num(0, 10)]),
  /** 図面（STEP）用：形の種類（box・cylinder・sphere・capsule・dome・cone・ring）、中心の位置（アプリの座標、上が y・前が z）、横倒しの円柱は axis "x"。設計の部品だけ。前の公開には無い（2026-12-07）。 */
  shapeId: z.enum(["box", "cylinder", "sphere", "capsule", "dome", "cone", "ring"]).optional(),
  positionM: z.tuple([num(-10, 10), num(-10, 10), num(-10, 10)]).optional(),
  axis: z.enum(["x"]).optional(),
  massKg: optNum(0, 1000),
  /** 品番（任意）の名前と、推定価格（円。品番の無い部品・計算で仮定した部品にもある。アプリの CostModel）。 */
  model: line(60).optional(),
  /** 品番の値の根拠（出典か、市販の汎用部品のよくある値に近い目安である旨）。前の公開には無い（2026-12-07）。 */
  modelBasis: text(200).optional(),
  priceJpy: optNum(0, 10000000).optional(),
  /** design：設計の部品 / function：機能の値から決まる部品（雨よけの側面カバー）/ assumed：設計に無いが計算で仮定した部品。 */
  origin: z.enum(["design", "function", "assumed"]).default("design"),
  /** 重さの出し方（仮定の部品・機能が足す部品）。 */
  basis: text(200).default(""),
});

const experiment = z.object({
  revision: int(1, 100000),
  title: line(80),
  mode: z.enum(["dream", "reality"]),
  conditions: z.array(z.object({ label: line(40), value: line(40) })).max(12),
  metrics: z.array(z.object({
    key: line(40),
    label: line(40),
    value: num(-1e9, 1e9),
    unit: line(12),
    display: line(24),
    lowerIsBetter: z.boolean(),
    primary: z.boolean(),
  })).max(16),
  passed: z.boolean().nullable(),
  criteria: text(200),
  seed: int(0, 1e9),
  notes: z.array(text(160)).max(10),
  at: line(32),
  /** 結果の画面で、偶然で決まる所を変えて計算し直した結果（アプリの SeedSweep。割合は % にした値）。前の公開と、計算していない実験には無い（2026-12-07）。 */
  sweep: z.object({
    runs: int(1, 1000), passed: int(0, 1000), metric: line(40), unit: line(12), min: num(-1e9, 1e9), max: num(-1e9, 1e9),
  }).refine((s) => s.passed <= s.runs && s.min <= s.max, "計算し直した回数と幅が合いません").optional(),
  /** 係数の幅（悲観の値）で計算し直した合否の 3 段（アプリの CoefficientRange）。robust：悲観の値でも合格／nominal：真ん中の値なら合格／fail：不合格。 */
  coefRange: z.object({
    level: z.enum(["robust", "nominal", "fail"]), varied: int(0, 1000), failedMetric: line(40), pessimistic: line(40),
  }).optional(),
  /**
   * サーバーで同じ計算をし直した結果（プロキシが付ける。端末から送られた値は使わない。2026-12-07、SERVICE_READINESS 46）。
   * match：計測と合否がそろった／mismatch：違った（keys に違った計測。合否は "passed"）／error：計算し直せなかった。
   */
  serverCheck: z.object({ status: z.enum(["match", "mismatch", "error"]), keys: z.array(line(40)).max(16).default([]) }).optional(),
});

/** 計算し直しの元の大きさの上限（JSON の文字数）。DNA は部品 24 個・動作プログラムを入れても数十 KB。 */
export const MAX_RECOMPUTE_CHARS = 400_000;
const jsonObject = z.record(z.string(), z.unknown());
/**
 * サーバーで計算し直すための元（アプリの PublicationBuilder.RecomputeSource）：今の版の DNA と、今の版の実験の計画か雨の条件。
 * at は experiments の番号。プロキシはワーカーで計算し直して serverCheck を付け、この元は保存しない。前の公開には無い。
 */
const recompute = z.object({
  dna: jsonObject,
  experiments: z.array(z.object({ at: int(0, 39), plan: jsonObject.optional(), rain: jsonObject.optional() })).max(40),
}).refine((r) => JSON.stringify(r).length <= MAX_RECOMPUTE_CHARS, "計算し直しの元が大きすぎます");

const revision = z.object({
  revision: int(1, 100000),
  parent: int(0, 100000),
  /** unknown：依頼文を保存する前の版（何を変えたかは版どうしの差分から作った）。 */
  source: z.enum(["ai", "offline", "manual", "unknown"]),
  request: text(400),
  summary: text(120),
  changes: z.array(z.object({ label: line(80), before: line(80), after: line(80) })).max(12),
  resultChanged: z.boolean(),
});

export const Invention = z.object({
  id: safeId,
  revision: int(1, 100000),
  name: line(60).refine((s) => s.trim().length > 0, "名前が空です"),
  summary: text(400),
  purpose: text(200),
  tags: z.array(labeled).max(6),
  /** 使う場面のタグ（9章の8）。設計に無い前の発明は、アプリが機能のタグから仮に決める。 */
  sceneTags: z.array(labeled).max(6).default([]),
  /** 使う人（短い文）。前の発明では空。 */
  users: line(60).default(""),
  mount: labeled,
  /** 最初の依頼文の原文。前に保存した発明では空（ページには「記録なし」）。 */
  request: text(400),
  designSource: z.enum(["ai", "offline", ""]),
  needs: z.array(need).max(12),
  // 設計の部品（上限 24）＋側面カバー＋計算で仮定した推進と電池（アプリの MassBudget.MaxItems と同じ）
  parts: z.array(part).min(1).max(27),
  experiments: z.array(experiment).max(40),
  revisions: z.array(revision).max(40),
  research: z.object({
    unverifiable: z.array(z.object({ need: line(120), reason: text(300) })).max(12),
    assumptions: z.array(text(200)).max(20),
    simplified: z.array(text(200)).max(20),
  }),
  developer: z.object({
    totalMassKg: optNum(0, 10000),
    tipAngleDeg: optNum(0, 90),
    powerW: optNum(0, 1e7),
    runtimeMin: optNum(0, 1e6),
    /** 仕様の要約：大きさ・付け方・重さ・電力・使える時間と、実験ごとの主な結果（幅は良い場合〜悪い場合）。 */
    spec: z.array(z.object({ label: line(40), value: line(80), range: line(40).default(""), note: text(120).default("") })).max(12).default([]),
    challenges: z.array(text(200)).max(12),
  }),
  recompute: recompute.optional(),
});
export type Invention = z.infer<typeof Invention>;

/**
 * 同意の文面の版。サイトの利用規約と VR の同意の画面で同じ版を使う。
 * 2026-11-26：詳しい内容（依頼の原文・部品としくみ・実験の条件・改良の履歴）は、ログインした開発者だけに見せる。
 * 前の版（2026-11-25、だれでも読めるページに載せる）で同意した公開も受け付ける（見せる範囲は狭くなっただけのため）。
 */
export const CONSENT_VERSION = "2026-11-26";
export const CONSENT_VERSIONS = ["2026-11-25", CONSENT_VERSION] as const;

export const Publication = z.object({
  format: z.literal(1),
  creator: z.object({
    /** 表示名。匿名なら空でよい。 */
    displayName: line(40),
    anonymous: z.boolean(),
    /** 製品にするときの発案者の希望（許諾ではない）。 */
    terms: z.enum(["free", "royalty", "codevelop", "undecided"]).default("undecided"),
  }),
  consent: z.object({
    version: z.enum(CONSENT_VERSIONS),
    agreed: z.literal(true),
    agreedAt: line(32),
  }),
  invention: Invention,
});
export type Publication = z.infer<typeof Publication>;

/** 公開ページに載せる写真の種類：発明台に置いた試作品・実験の様子・研究所の結果の画面。 */
export const ImageKind = z.enum(["stage", "experiment", "result"]);

export const PublishBody = z.object({
  publication: Publication,
  /** 試作品の 3D（GLB）を base64 で。 */
  glbBase64: z.string().max(2_100_000),
  /** 写真（JPEG を base64 で、1枚 300KB まで、4枚まで）。無くてもよい。 */
  images: z.array(z.object({
    kind: ImageKind,
    caption: line(80),
    revision: int(1, 100000),
    jpgBase64: z.string().max(410_000),
  })).max(4).default([]),
});

/** 開発者の登録の内容。名前・所属・専門・紹介は、採用した発明の発案者と運営にだけ見せる。 */
export const AccountInput = z.object({
  // 画面には「名前：入れてください」と出る（describeIssues が欄の名前を前に付ける）
  name: line(40).refine((s) => s.trim().length > 0, "入れてください"),
  affiliation: line(60),
  field: line(60),
  intro: text(200),
});

/** サイトの新規登録：紹介、メールアドレスとパスワード、利用規約と個人情報の扱いへの同意。 */
export const SignupBody = AccountInput.extend({
  email: z.string().max(254),
  password: z.string().max(128),
  agreed: z.boolean(),
});

/** otp：運営の確認コード（認証アプリの 6 桁）。 */
export const LoginBody = z.object({ email: z.string().max(254), password: z.string().max(128), otp: z.string().max(12).optional() });
export const ProfileBody = AccountInput;
export const PasswordBody = z.object({ current: z.string().max(128), next: z.string().max(128) });
export const ConfirmBody = z.object({ password: z.string().max(128) });
export const EmailBody = z.object({ email: z.string().max(254) });
const mailToken = z.string().regex(/^[A-Za-z0-9_-]{20,100}$/, "リンクの形が正しくありません");
export const TokenBody = z.object({ token: mailToken });
export const ResetBody = z.object({ token: mailToken, password: z.string().max(128) });
export const PairBody = z.object({ code: z.string().regex(/^\d{6}$/, "6 桁の数字を入れてください") });

/** 採用の理由の短さの下限（1字の理由で採用できないように）。 */
export const MIN_REASON = 30;

/** 採用：目的（研究のテーマ・製品化の検討）と、30〜200 字の理由。 */
export const ReasonBody = z.object({
  purpose: z.enum(["research", "product"], { error: "選んでください" }),
  reason: text(200).refine((s) => [...s.trim()].length >= MIN_REASON, `${MIN_REASON} 字以上で書いてください`),
});

/** やりとりから運営に送る契約の相談。 */
export const ConsultBody = z.object({ text: text(500).refine((s) => s.trim().length > 0, "書いてください") });

export const ReportBody = z.object({ reason: z.enum(["rights", "personal", "danger", "other"]), detail: text(400) });
export const ResolveBody = z.object({ action: z.enum(["dismiss", "takedown"]), note: text(200) });

export const VoteBody = z.object({
  /** site：サイトのブラウザごとの ID。vr のときは使わない（端末の発案者キーで数える）。 */
  voter: z.string().regex(/^[A-Za-z0-9_-]{8,64}$/).optional(),
});

export const MessageBody = z.object({ text: text(500).refine((s) => s.trim().length > 0, "書いてください") });

/** やりとりを終える：取り消す・断る・終える・質問を終える。note は相手に見せる言葉（無くてもよい。2026-12-14）。 */
export const EndBody = z.object({
  action: z.enum(["cancel", "decline", "finish", "end"], { error: "選んでください" }),
  note: text(400).default(""),
});

export const VerifyBody = z.object({ verified: z.boolean() });
/** 運営が契約の相談に対応した印（false で外す）。 */
export const HandledBody = z.object({ done: z.boolean() });

export const TakedownBody = z.object({ reason: text(200) });

/** 画面に出す欄の名前（英語の欄の名前を出さない）。公開データの深い欄は、いちばん近い知っている名前で言う。 */
const FIELD_NAMES: Record<string, string> = {
  name: "名前", affiliation: "所属", field: "専門の分野", intro: "紹介", email: "メールアドレス", password: "パスワード",
  current: "今のパスワード", next: "新しいパスワード", agreed: "同意", code: "番号", token: "リンク", reason: "理由", purpose: "目的",
  detail: "くわしく", text: "本文", note: "メモ", verified: "確認の印", action: "操作", voter: "ほしい",
  invention: "発明", creator: "発案者", consent: "同意", displayName: "表示名", glbBase64: "3D", jpgBase64: "写真",
  images: "写真", parts: "部品", experiments: "実験", revisions: "改良の履歴", needs: "要望", metrics: "計測", summary: "説明",
  request: "依頼の文", id: "ID", label: "名前", tags: "分類", sceneTags: "使う場面", mount: "付ける所",
  conditions: "条件", criteria: "合格の基準", notes: "注記", caption: "写真の説明", kind: "種類", revision: "版", version: "版",
  users: "使う人", spec: "仕様", origin: "部品の出どころ", basis: "重さの出し方", modelBasis: "品番の値の根拠", terms: "製品にするときの希望", range: "幅", value: "値",
  developer: "開発者向けの情報", challenges: "課題", research: "計算の前提", recompute: "計算し直しの元", serverCheck: "サーバーでの計算し直し",
};

/**
 * zod の検証の失敗を、画面に出せる短い文にする。欄の名前は日本語で言う（例：くわしく：…・発明の依頼の文：…）。
 * 知らない欄が混じるときだけ、欄の道筋（invention.parts.0.shape）をそのまま出す。
 */
export function describeIssues(e: z.ZodError): string {
  return e.issues.slice(0, 3).map((i) => {
    const keys = i.path.filter((k): k is string => typeof k === "string" && k !== "publication");
    const names = keys.map((k) => FIELD_NAMES[k]);
    const where = keys.length && names.every(Boolean) ? names.join("の") : i.path.length ? i.path.join(".") : "本文";
    return `${where}：${i.message}`;
  }).join(" / ");
}
