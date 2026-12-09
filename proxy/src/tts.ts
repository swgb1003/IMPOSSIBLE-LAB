// 音声の読み上げ（PC の Windows に入っている日本語の声で WAV を作る）。文はどこにも送らず、記録にも残さない。
// Windows 以外では使えない（アプリは文字だけで進む）。
import { spawn } from "node:child_process";
import { createHash } from "node:crypto";
import { mkdtempSync, readFileSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";

export const MAX_SPEECH_CHARS = 120;
/** 同時に動かす PowerShell の数と、順番を待たせておく数（これより多いと混み合いとして断る）。SERVICE_READINESS 117（2026-12-09）。 */
export const MAX_RUNNING = 2;
export const MAX_WAITING = 8;

// 文は環境変数で渡す（コマンドの文字列に入れない）。声は日本語（ja-JP）があればそれを使う
const SCRIPT = `
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Speech
$s = New-Object System.Speech.Synthesis.SpeechSynthesizer
$ja = $s.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -eq 'ja-JP' } | Select-Object -First 1
if ($ja -eq $null) { Write-Error 'no_japanese_voice'; exit 3 }
$s.SelectVoice($ja.VoiceInfo.Name)
$s.Rate = 1
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$s.SetOutputToWaveFile($env:ILAB_TTS_OUT, $fmt)
$s.Speak($env:ILAB_TTS_TEXT)
$s.Dispose()
`;

type TtsCode = "tts_unavailable" | "tts_busy" | "bad_text";
export class TtsError extends Error {
  readonly code: TtsCode;
  constructor(code: TtsCode, message: string) { super(message); this.code = code; }
}

const CACHE_LIMIT = 64;

/** 読み上げる文を整える（改行・制御文字を空白に、長さを MAX_SPEECH_CHARS まで）。空なら null。 */
export function cleanSpeech(text: unknown): string | null {
  if (typeof text !== "string") return null;
  const t = [...text.replace(/[\u0000-\u001f\u007f]+/g, " ").replace(/\s+/g, " ").trim()].slice(0, MAX_SPEECH_CHARS).join("");
  return t.length > 0 ? t : null;
}

export interface SynthesizerOptions {
  /** 文から WAV を作る本体（テスト用。既定は Windows の声を PowerShell で動かす）。 */
  run?: (text: string) => Promise<Buffer>;
  maxRunning?: number;
  maxWaiting?: number;
}

/**
 * 読み上げの窓口を作る。同時に動かすのは maxRunning 本までで、残りは順番に待たせ、待ちが maxWaiting を超えたら断る（tts_busy）。
 * 同じ文は、作り終えた結果を覚えて返し、作っている途中なら同じ結果を待つ（PowerShell を 2 つ起動しない）。
 */
export function createSynthesizer(opts: SynthesizerOptions = {}): (text: string) => Promise<Buffer> {
  const run = opts.run ?? runWindowsVoice;
  const maxRunning = opts.maxRunning ?? MAX_RUNNING, maxWaiting = opts.maxWaiting ?? MAX_WAITING;
  const cache = new Map<string, Buffer>();
  const inflight = new Map<string, Promise<Buffer>>();
  const waiters: (() => void)[] = [];
  let running = 0;
  /** 動かす枠を取る（空きが無ければ待つ。待ちが多すぎれば断る）。 */
  const take = async () => {
    if (running < maxRunning) { running++; return; }
    if (waiters.length >= maxWaiting) throw new TtsError("tts_busy", "読み上げが混み合っています。少し待ってから試してください");
    await new Promise<void>((r) => waiters.push(r)); // 枠は終わった人から渡される（running は減らさない）
  };
  const give = () => { const next = waiters.shift(); if (next) next(); else running--; };
  return async (text) => {
    const key = createHash("sha256").update(text).digest("hex");
    const hit = cache.get(key);
    if (hit) return hit;
    const same = inflight.get(key);
    if (same) return same;
    const job = (async () => {
      await take();
      try {
        const wav = await run(text);
        if (cache.size >= CACHE_LIMIT) cache.delete(cache.keys().next().value as string);
        cache.set(key, wav);
        return wav;
      } finally { give(); }
    })();
    inflight.set(key, job);
    const forget = () => { inflight.delete(key); };
    job.then(forget, forget);
    return job;
  };
}

/** 文を WAV（22.05 kHz・16 bit・モノラル）にする。同時に動かす数を区切り、同じ文は覚えた結果を返す。 */
export const synthesize = createSynthesizer();

/** Windows の日本語の声で、文を WAV にする（PowerShell を 1 つ起動する）。 */
async function runWindowsVoice(text: string): Promise<Buffer> {
  if (process.platform !== "win32") throw new TtsError("tts_unavailable", "読み上げは Windows の PC でだけ使えます");
  const dir = mkdtempSync(path.join(tmpdir(), "ilab-tts-"));
  const out = path.join(dir, "speech.wav");
  try {
    await new Promise<void>((resolve, reject) => {
      const ps = spawn("powershell.exe", ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", "-"], {
        env: { ...process.env, ILAB_TTS_TEXT: text, ILAB_TTS_OUT: out },
        stdio: ["pipe", "ignore", "pipe"],
        windowsHide: true,
      });
      let err = "";
      ps.stderr.on("data", (d) => { err += String(d); });
      const timer = setTimeout(() => { ps.kill(); reject(new TtsError("tts_unavailable", "読み上げの声を作れませんでした（時間切れ）")); }, 20_000);
      ps.on("error", () => { clearTimeout(timer); reject(new TtsError("tts_unavailable", "読み上げを起動できませんでした")); });
      ps.on("exit", (code) => {
        clearTimeout(timer);
        if (code === 0) resolve();
        else reject(new TtsError("tts_unavailable", /no_japanese_voice/.test(err) ? "PC に日本語の声が入っていません" : "読み上げの声を作れませんでした"));
      });
      ps.stdin.end(SCRIPT);
    });
    return readFileSync(out);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}
