// 設計・実験計画・改良の 3 つの入口で、カタログの部分（共通の先頭）がキャッシュで共有されるかを確かめる（SERVICE_READINESS 104。2026-12-07）。
// 出力の形（structured output）は入口ごとに違う。形が違うと共有されないかもしれないので、短い答えで 2 回だけ頼んで、2 回目の読み込みの量を見る。
// 実行：node --env-file-if-exists=.env eval/cache-probe.ts   （料金がかかる。1 回およそ 0.3〜0.5 ドル）
import Anthropic from "@anthropic-ai/sdk";
import { betaZodOutputFormat } from "@anthropic-ai/sdk/helpers/beta/zod";
import path from "node:path";
import { loadCatalog } from "../src/catalog.ts";
import { buildSchemas } from "../src/schemas.ts";
import { catalogText, experimentText, programText } from "../src/prompts.ts";

const MODEL = process.env.ILAB_MODEL ?? "claude-opus-5-5";
const catalog = loadCatalog(path.join(import.meta.dirname, "..", "catalog.json"));
const schemas = buildSchemas(catalog);
const client = new Anthropic({ timeout: 120_000, maxRetries: 2 });
const cc = { type: "ephemeral" as const, ttl: "1h" as const };
// 前の確かめと同じ先頭にならないよう、1 行目に日時を入れる（本番の指示文には入れない）
const shared = `Probe ${new Date().toISOString()}\n\n${catalogText(catalog)}\n\n${experimentText(catalog)}\n\n${programText(catalog)}`;

async function ask(label: string, own: string, format: ReturnType<typeof betaZodOutputFormat>) {
  const res = await client.beta.messages.create({
    model: MODEL, max_tokens: 4000,
    system: [{ type: "text", text: shared, cache_control: cc }, { type: "text", text: own, cache_control: cc }],
    output_config: { effort: "low", format },
    messages: [{ role: "user", content: "これは確かめるための依頼です。status を unsupported にして、ほかは空にしてください。" }],
  });
  const u = res.usage;
  console.log(`${label}: in=${u.input_tokens} cacheRead=${u.cache_read_input_tokens ?? 0} cacheWrite=${u.cache_creation_input_tokens ?? 0} out=${u.output_tokens} stop=${res.stop_reason}`);
  return u;
}

const a = await ask("設計の形", "You are the AI inventor. Design inventions from the catalog above. " + "Follow the catalog. ".repeat(150), betaZodOutputFormat(schemas.design));
const b = await ask("計画の形", "You are the experiment designer. Propose plans from the catalog above. " + "Follow the rules. ".repeat(150), betaZodOutputFormat(schemas.planOnly));
const sharedTokens = a.cache_creation_input_tokens ?? 0;
console.log((b.cache_read_input_tokens ?? 0) > 0
  ? `共有された：2 回目は ${b.cache_read_input_tokens} トークンを読み込んだ（1 回目の書き込み ${sharedTokens}）`
  : "共有されなかった：出力の形が違うと、共通の先頭もキャッシュから読まれない");
