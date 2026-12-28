# 各行の声のファイルを、書き出した動画の音と照らし合わせ、ずれと有無を調べる（アルビレックスプレイヤー列伝の qa_sync2.py と同じ方法）。
# 使い方: python -I tools/qa_sync.py <videoフォルダ> <16kHzモノラルの raw 音声>（先に tools/dump_timeline.mts で out/timeline.json を作る）
import json, subprocess, sys
import numpy as np
root, raw = sys.argv[1:3]
SR = 16000
x = np.fromfile(raw, dtype="<i2").astype(np.float32) / 32768
T = json.load(open(f"{root}/out/timeline.json", encoding="utf8"))["timed"]
bad = 0
for l in T:
    v = subprocess.run(["ffmpeg", "-v", "error", "-i", f"{root}/public/voice_n/{l['id']}.wav", "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"], capture_output=True).stdout
    v = (np.frombuffer(v, dtype="<i2").astype(np.float32) / 32768)[: SR * 2]
    a0 = max(0, int((l["start"] - 0.5) * SR))
    seg = x[a0 : a0 + len(v) + SR]
    n = len(seg) + len(v)
    c = np.fft.irfft(np.fft.rfft(seg, n) * np.conj(np.fft.rfft(v, n)), n)[: len(seg) - len(v) + 1]
    k = int(np.argmax(c))
    off = (a0 + k) / SR - l["start"]
    w = seg[k : k + len(v)]
    corr = float(np.dot(w, v) / (np.linalg.norm(w) * np.linalg.norm(v) + 1e-9))
    ok = abs(off) < 0.05 and corr > 0.8
    bad += not ok
    print(f"{l['id']:7s} start {l['start']:7.2f} off {off*1000:+6.0f} ms corr {corr:.2f} {'OK' if ok else 'NG'}")
print("NG", bad, "/", len(T))
