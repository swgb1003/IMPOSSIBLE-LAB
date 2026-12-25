# 研究所（photo）と雨と風の実験場（rain）で変わる設定（2026-12-24）。環境変数 LAB で選ぶ。bpy を使わない（images.py・smooth.py も読む）
import os
ROOT = "D:/IMPOSSIBLE_LAB/"
HERE = ROOT + "ArtSource/blender/lab_photo/"
LAB = os.environ.get('LAB', 'photo')
RAIN = LAB == 'rain'
W = HERE + ('out_rain/' if RAIN else 'out/')                                # 途中の物
A = ROOT + "Assets/_ImpossibleLab/Art/" + ('RainPhoto/' if RAIN else 'LabPhoto/')      # Unity へ渡す物
NAME = 'RainPhoto' if RAIN else 'LabPhoto'
TEXDIR = HERE + 'out/tex/'                                                  # 質感の画像（textures.py。どちらも同じ所）
os.makedirs(W, exist_ok=True)

# 光の画像を分け合う組。残り（光る面・ガラス・植物と小物）は 1 つずつ
if RAIN:    # 床／建物／トンネル／床に立つ機械／頭上の物。動く物は無い
    MOVE = ()
    SETS = {'LM_floor': ['floor', 'paint.grate'], 'LM_room': ['concrete', 'slabtop', 'ceil', 'oak', 'paint.room'], 'LM_tun': ['paint.tun'], 'LM_dev': ['paint.dev'], 'LM_top': ['paint.top']}
    RES = {'LM_floor': 2048, 'LM_room': 4096, 'LM_tun': 4096, 'LM_dev': 4096, 'LM_top': 4096}
    GUESS = {'LM_room': 62, 'LM_tun': 90, 'LM_dev': 170, 'LM_top': 110}
    AXIS = ()                                           # 中央の軸のまわりに丸い物は無い
    FLOOR = (-11.0, -12.2, 22.0, 44.0)                  # 床の光の画像の範囲（左、手前、幅、奥行き）
    PANO = (0, -1.5, 1.7)
    SPP = {'LM_floor': 192, 'LM_dev': 112, 'LM_top': 96, 'LM_room': 112, 'LM_tun': 112, 'verts': 256}
else:       # 床／建物／発明台と家具／頭上の装置／アームの動く所／扉
    MOVE = ('LU', 'LF', 'RU', 'RF', 'DL', 'DR')         # 動く物：左右のアームの上腕・前腕、ゲートの左右の扉（別の物・別の光の画像にする）
    SETS = {'LM_floor': ['floor', 'paint.grate'], 'LM_room': ['concrete', 'slabtop', 'ceil', 'oak', 'paint.room'], 'LM_dev': ['paint.dev', 'paint.arm', 'paint.work'], 'LM_top': ['paint.top'],
            'LM_arm': ['paint.LU', 'paint.LF', 'paint.RU', 'paint.RF'], 'LM_door': ['paint.DL', 'paint.DR']}
    RES = {'LM_floor': 2048, 'LM_room': 4096, 'LM_dev': 4096, 'LM_top': 4096, 'LM_arm': 2048, 'LM_door': 1024}
    GUESS = {'LM_room': 78, 'LM_dev': 135, 'LM_top': 290, 'LM_arm': 400, 'LM_door': 250}      # おおよその細かさ（画素/m）。細長い面を太らせる目安
    AXIS = ('LM_dev', 'LM_top')
    FLOOR = (-11.72, -11.72, 23.44, 23.44)
    PANO = (0, -1.6, 1.9)
    SPP = {'LM_floor': 160, 'LM_dev': 128, 'LM_top': 128, 'LM_room': 112, 'LM_arm': 160, 'LM_door': 160, 'verts': 256}
