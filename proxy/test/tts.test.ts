import { test } from "node:test";
import assert from "node:assert/strict";
import { cleanSpeech, createSynthesizer, MAX_SPEECH_CHARS, synthesize, TtsError } from "../src/tts.ts";

test("speech text is cleaned and clipped", () => {
  assert.equal(cleanSpeech("  設計が\nできました。 "), "設計が できました。");
  assert.equal(cleanSpeech(""), null);
  assert.equal(cleanSpeech(42), null);
  assert.equal([...(cleanSpeech("あ".repeat(500)) ?? "")].length, MAX_SPEECH_CHARS);
});

test("speech becomes a WAV file on Windows", { skip: process.platform !== "win32" }, async () => {
  const wav = await synthesize("保存しました。");
  assert.equal(wav.subarray(0, 4).toString("ascii"), "RIFF");
  assert.equal(wav.subarray(8, 12).toString("ascii"), "WAVE");
  assert.ok(wav.length > 10_000, "0.2 秒以上の声");
  assert.strictEqual(await synthesize("保存しました。"), wav, "同じ文は覚えた結果を返す");
});

// SERVICE_READINESS 117（2026-12-09）：同時に動かす数を区切り、作っている途中の同じ文は結果を共有する
test("speech runs at most maxRunning at once, queues the rest, and refuses when the queue is full", async () => {
  let now = 0, peak = 0, calls = 0;
  const gates: (() => void)[] = [];
  const run = async (text: string) => {
    calls++; now++; peak = Math.max(peak, now);
    await new Promise<void>((r) => gates.push(r));
    now--;
    return Buffer.from(text);
  };
  const say = createSynthesizer({ run, maxRunning: 2, maxWaiting: 2 });
  const jobs = ["一", "二", "三", "四"].map((t) => say(t));
  // 同じ文を作っている途中に頼まれたら、もう 1 つは起動しない
  const dup = say("一");
  await assert.rejects(say("五"), (e: unknown) => e instanceof TtsError && e.code === "tts_busy");
  await new Promise((r) => setImmediate(r));
  assert.equal(calls, 2, "最初は 2 本だけ動く");
  while (gates.length) { gates.shift()!(); await new Promise((r) => setImmediate(r)); }
  const out = await Promise.all([...jobs, dup]);
  assert.deepEqual(out.map(String), ["一", "二", "三", "四", "一"]);
  assert.equal(out[4], out[0], "同じ文は同じ結果");
  assert.equal(calls, 4);
  assert.equal(peak, 2, "同時に動いたのは 2 本まで");
  // 作り終えた文は覚えている（起動しない）。待ちが空いたので、また受け付ける
  assert.equal(String(await say("二")), "二");
  assert.equal(calls, 4);
  const next = say("五");
  await new Promise((r) => setImmediate(r));
  gates.shift()!();
  assert.equal(String(await next), "五");
});

test("a failed speech frees its slot and is not remembered", async () => {
  let fail = true, calls = 0;
  const say = createSynthesizer({ run: async (t) => { calls++; if (fail) throw new TtsError("tts_unavailable", "x"); return Buffer.from(t); }, maxRunning: 1, maxWaiting: 0 });
  await assert.rejects(say("あ"));
  fail = false;
  assert.equal(String(await say("あ")), "あ", "失敗は覚えず、枠も空く");
  assert.equal(calls, 2);
});
