// 部品・機能・実験を増やしたあとに、①指示文の長さ（トークン数。無料）と、②構造化出力の形が API の上限に収まるかを確かめる（2026-12-25）。
// 実行：node --env-file-if-exists=.env eval/schema-probe.ts           長さだけを測る（料金はかからない）
//       node --env-file-if-exists=.env eval/schema-probe.ts --call    3 つの形で短い依頼を 1 回ずつ送る（指示文なし。合わせて 0.1 ドル未満）
import Anthropic from "@anthropic-ai/sdk";
import { betaZodOutputFormat } from "@anthropic-ai/sdk/helpers/beta/zod";
import path from "node:path";
import { loadCatalog } from "../src/catalog.ts";
import { estimateCostUsd } from "../src/cost.ts";
import { pickFields } from "../src/fields.ts";
import { requestModelsText } from "../src/models.ts";
import { designSystemPrompt, planSystemPrompt, reviseSystemPrompt } from "../src/prompts.ts";
import { buildSchemas } from "../src/schemas.ts";

const MODEL = process.env.ILAB_MODEL ?? "claude-opus-5-5";
const catalog = loadCatalog(process.env.ILAB_CATALOG ?? path.join(import.meta.dirname, "..", "catalog.json"));
const client = new Anthropic({ timeout: 180_000, maxRetries: 1 });
const none = { input: 0, output: 0, cacheRead: 0, cacheWrite: 0 };
const count = async (system: string, user = "依頼") =>
  (await client.messages.countTokens({ model: MODEL, ...(system ? { system } : {}), messages: [{ role: "user", content: user }] })).input_tokens;

console.log(`部品 ${catalog.partTypes.length} 種類・品番 ${catalog.partModels?.length ?? 0}・機能 ${catalog.behaviors.length}・実験 ${catalog.experiments.scenarios.length}・計測 ${catalog.experiments.metrics.length}`);
for (const [name, text] of [["設計", designSystemPrompt(catalog)], ["実験計画", planSystemPrompt(catalog)], ["改良", reviseSystemPrompt(catalog)]] as const) {
  const n = await count(text);
  console.log(`${name}の指示文：${n} トークン（書き込み $${estimateCostUsd({ ...none, cacheWrite1h: n }).toFixed(3)}・読み込み $${estimateCostUsd({ ...none, cacheRead: n }).toFixed(3)}）`);
}
for (const text of ["池に浮かべて物を運ぶ小さな船", "祖母が新聞の小さい文字を読みやすくする道具", "荷物を載せて後ろをついてくる台車", "キャンプで洗濯して乾かして、しまっておける道具"]) {
  const extra = requestModelsText(catalog, text);
  const n = extra ? await count("", extra) : 0;
  console.log(`「${text}」に添える分野：${pickFields(catalog, text).join("・") || "なし"}（${n} トークン・$${estimateCostUsd({ ...none, input: n }).toFixed(3)}）`);
}

if (process.argv.includes("--call")) {
  let total = 0;
  for (const [name, schema] of Object.entries(buildSchemas(catalog))) {
    const started = Date.now();
    try {
      const res = await client.beta.messages.create({
        model: MODEL, max_tokens: 2000, output_config: { effort: "low", format: betaZodOutputFormat(schema) },
        messages: [{ role: "user", content: "これは出力の形を確かめるための依頼です。status を unsupported にして、ほかは空にしてください。" }],
      });
      const usd = estimateCostUsd({ ...none, input: res.usage.input_tokens, output: res.usage.output_tokens });
      total += usd;
      console.log(`${name} の形：通った（stop=${res.stop_reason} in=${res.usage.input_tokens} out=${res.usage.output_tokens} $${usd.toFixed(4)} ${Date.now() - started}ms）`);
    } catch (e) { console.log(`${name} の形：断られた ${(e as Error).message.slice(0, 400)}`); }
  }
  console.log(`料金の目安 $${total.toFixed(4)}`);
}
