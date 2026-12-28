"""録画のコマを動画にし、工程の区切りの秒と、工程の終わりの絵（止める間に出す）を用意する。
使い方: python -I tools/prep.py <LAB の録画フォルダ> <LIBRARY の録画フォルダ>
  → public/lab.mp4・lib.mp4（2100×844、docs/presentation/web/tools/encode.py で作る）、src/chapters.json、public/freeze/<工程>.jpg
"""
import json, os, subprocess, sys
HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENC = os.path.join(HERE, "..", "..", "..", "presentation", "web", "tools", "encode.py")
lab_src, lib_src = sys.argv[1:3]
pub = os.path.join(HERE, "public")
os.makedirs(os.path.join(pub, "freeze"), exist_ok=True)
out = {}
for name, src in (("lab", lab_src), ("lib", lib_src)):
    if "--chapters-only" not in sys.argv:
        subprocess.run([sys.executable, "-I", ENC, src, pub, name], check=True)
    else:
        subprocess.run([sys.executable, "-I", ENC, src, pub, name, "--chapters-only"], check=True)
    ch = json.load(open(os.path.join(pub, name + ".chapters.json"), encoding="utf-8"))
    out[name] = ch
    for c in ch["chapters"]:
        n = round(c["end"] * 30)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", os.path.join(pub, name + ".mp4"), "-vf", f"select=eq(n\,{n})", "-frames:v", "1", "-q:v", "2",
                        os.path.join(pub, "freeze", c["key"] + ".jpg")], check=True)
json.dump(out, open(os.path.join(HERE, "src", "chapters.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(json.dumps(out, ensure_ascii=False))
