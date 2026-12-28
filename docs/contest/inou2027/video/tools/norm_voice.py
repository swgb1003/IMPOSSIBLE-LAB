"""声の行を2パスのloudnormで -16 LUFS・48kHz にそろえる。
使い方: python -I tools/norm_voice.py <voiceフォルダ> <voice_nフォルダ>
"""
import json, os, subprocess, sys
src, dst = sys.argv[1:3]
os.makedirs(dst, exist_ok=True)
for f in sorted(os.listdir(src)):
    if not f.endswith(".wav"):
        continue
    a = os.path.join(src, f)
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", a, "-af", "loudnorm=I=-16:TP=-1.5:LRA=11:print_format=json", "-f", "null", "-"], capture_output=True, text=True)
    m = json.loads(r.stderr[r.stderr.rindex("{"):r.stderr.rindex("}") + 1])
    af = (f"loudnorm=I=-16:TP=-1.5:LRA=11:measured_I={m['input_i']}:measured_TP={m['input_tp']}:"
          f"measured_LRA={m['input_lra']}:measured_thresh={m['input_thresh']}:offset={m['target_offset']}:linear=true")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", a, "-af", af, "-ar", "48000", "-ac", "1", os.path.join(dst, f)], check=True)
print("ok")
