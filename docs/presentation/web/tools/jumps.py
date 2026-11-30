# 動画の、となりのコマとの差（画素の平均の差）を測り、急に大きく変わるコマ（切り替え・飛び）を出す。
import subprocess, sys, numpy as np
for path in sys.argv[1:]:
    w, h = 210, 84
    raw = subprocess.run(['ffmpeg', '-loglevel', 'error', '-i', path, '-vf', f'scale={w}:{h}', '-f', 'rawvideo', '-pix_fmt', 'gray', '-'], capture_output=True).stdout
    f = np.frombuffer(raw, np.uint8).reshape(-1, h, w).astype(np.float32)
    d = np.abs(np.diff(f, axis=0)).mean(axis=(1, 2))
    med = float(np.median(d))
    spikes = [(i + 1, round(float(v), 1)) for i, v in enumerate(d) if v > max(6.0, med * 6)]
    print(path.split('/')[-1], 'frames', len(f), 'median diff %.2f' % med, 'max %.1f' % d.max(), 'spikes(frame,diff):', spikes[:20])
