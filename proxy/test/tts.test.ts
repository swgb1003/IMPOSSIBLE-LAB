import { test } from "node:test";
import assert from "node:assert/strict";
import { cleanSpeech, MAX_SPEECH_CHARS, synthesize } from "../src/tts.ts";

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
