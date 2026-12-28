"""台本.md から読み上げ行を取り出し、VOICEVOX で1行ずつ WAV にする（アルビレックスプレイヤー列伝の tools/tts.py と同じ流れ）。
使い方: python -I tools/tts.py <台本.md> <出力フォルダ> <lines.json> [--dry] [--only=id,id]
見出しは「## 番号. 名前（工程の名前）」、行は「- ナレーター：[@秒] 文」。@秒 はその工程の映像が始まってから話し始める秒。
"""
import json, re, sys, io, wave, urllib.parse, urllib.request

API = "http://127.0.0.1:50021"
VOICES = {"ナレーター": (13, 1.0)}  # 青山龍星ノーマル（アルビレックスプレイヤー列伝でユーザーが選んだナレーター）

# 字幕はそのまま、読み上げだけ置き換える
READINGS = [
    ("IMPOSSIBLE LIBRARY", "インポッシブル・ライブラリー"), ("IMPOSSIBLE LAB", "インポッシブル・ラボ"),
    ("Yahoo!ショッピング", "ヤフーショッピング"), ("VR", "ブイアール"), ("Web", "ウェブ"), ("AI", "エーアイ"),
    ("品番", "ひんばん"), ("1時間", "いちじかん"), ("1回目", "いっかいめ"), ("2つ", "ふたつ"), ("55.4", "ごじゅうごてんよん"), ("84.3", "はちじゅうよんてんさん"),
    ("20ミリ", "にじゅうミリ"), ("20秒", "にじゅうびょう"), ("そのまま依頼", "そのまま、依頼"),
]

def tts_text(t):
    for a, b in READINGS:
        t = t.replace(a, b)
    return t

def parse(path):
    lines, scene, key, n = [], 0, "", 0
    for raw in open(path, encoding="utf-8"):
        m = re.match(r"^## (\d+)\. .*（(\w+)）", raw)
        if m:
            scene, key, n = int(m.group(1)), m.group(2), 0; continue
        m = re.match(r"^- (" + "|".join(VOICES) + r")：(?:@([\d.]+)\s+)?(.+)$", raw.rstrip("\n"))
        if m and scene:
            l = {"scene": scene, "key": key, "speaker": m.group(1), "text": m.group(3).strip(), "id": f"s{scene:02d}_{n}"}
            if m.group(2): l["at"] = float(m.group(2))
            lines.append(l); n += 1
    return lines

def post(url, data=None):
    req = urllib.request.Request(url, data=data, method="POST", headers={"Content-Type": "application/json"} if data else {})
    return urllib.request.urlopen(req).read()

def main():
    script, outdir, manifest = sys.argv[1:4]
    dry = "--dry" in sys.argv
    only = [a.split("=", 1)[1].split(",") for a in sys.argv if a.startswith("--only=")]
    only = set(only[0]) if only else None
    lines = parse(script)
    prev = {l["id"]: l for l in json.load(open(manifest, encoding="utf-8"))} if only else {}
    for l in lines:
        if only and l["id"] not in only:
            l.update({k: prev[l["id"]][k] for k in ("kana", "duration") if k in prev.get(l["id"], {})})
            continue
        sid, speed = VOICES[l["speaker"]]
        q = json.loads(post(f"{API}/audio_query?text={urllib.parse.quote(tts_text(l['text']))}&speaker={sid}"))
        l["kana"] = q["kana"]
        if dry:
            continue
        q["speedScale"] = speed
        q["prePhonemeLength"] = 0.05
        q["postPhonemeLength"] = 0.1
        wav = post(f"{API}/synthesis?speaker={sid}", json.dumps(q).encode())
        open(f"{outdir}/{l['id']}.wav", "wb").write(wav)
        w = wave.open(io.BytesIO(wav))
        l["duration"] = round(w.getnframes() / w.getframerate(), 3)
    json.dump(lines, open(manifest, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(len(lines), "lines", round(sum(l.get("duration", 0) for l in lines), 1), "s")

main()
