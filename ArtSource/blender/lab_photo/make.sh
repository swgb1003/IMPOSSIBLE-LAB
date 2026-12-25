#!/bin/sh
# 研究所・実験場の形と光を作り直して、Unity へ渡すところまで（Git Bash で実行）：
#   sh make.sh          全部（この PC で約 2 時間半。光の計算が大半）
#   sh make.sh bake     形と UV はそのままで、光だけ計算し直す
#   sh make.sh export   形と画像の書き出しだけ
#   LAB=rain sh make.sh …   雨と風の実験場（省くと研究所）
# 先に：fetch_polyhaven.py（素材）、cad/part_kit/build.py --root ArtSource/cad/lab（CAD の形）、textures.py・textures_rain.py（質感と画面の画像）
# 後で：Unity で SceneBuilder.Build（LabHub の組み立て）
# 環境変数：BLENDER（blender.exe の場所）、PY（numpy と pillow の入った python）、SPP（光の計算の枚数。試しは 12〜24）
cd "$(dirname "$0")" || exit 1
BLENDER=${BLENDER:-"/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"}; PY=${PY:-python}; SPP=${SPP:-64}; DO=${1:-all}
export LAB=${LAB:-photo}
if [ "$LAB" = rain ]; then
  O=out_rain; BUILD=rain.py; FIRST=pano; NEXT=verts; SETS="floor dev top room tun"; EXTRA=
else
  O=out; BUILD=room.py; FIRST=pano,lut; NEXT=table,verts; SETS="floor dev top room arm door"; EXTRA="table sky_soft"
fi
ISLE=${SETS#floor }; LMS=$(for s in $SETS; do printf 'lm_%s ' "$s"; done); BK=$(for s in $SETS; do printf ',LM_%s' "$s"; done)
run() { echo "== $* $(date +%H:%M)"; "$BLENDER" -b "$@" </dev/null 2>&1 | grep --line-buffered "@@\|Error\|Traceback\|  File"; }
py() { echo "== $* $(date +%H:%M)"; "$PY" -X utf8 "$@" </dev/null; }
if [ "$DO" = all ]; then
  [ "$LAB" = rain ] && py wet.py
  run --factory-startup --python-exit-code 1 -P $BUILD
  run $O/room.blend --python-exit-code 1 -P seen.py                  # どこからも見えない面を探す（約 30 分）
  run $O/room.blend --python-exit-code 1 -P uv.py
  run $O/room_uv.blend --python-exit-code 1 -P fine.py
fi
if [ "$DO" != export ]; then
  rm -f $O/lmf_*.npy
  run $O/room_uv.blend --python-exit-code 1 -P bake.py -- $FIRST $SPP       # 単独で（研究所では、床に映る装置を外して写すため）
  run $O/room_uv.blend --python-exit-code 1 -P bake.py -- $NEXT$BK $SPP $SPP
  run $O/room_uv.blend --python-exit-code 1 -P uvdump.py
  run --factory-startup --python-exit-code 1 -P dump.py -- $LMS pano $EXTRA
  py smooth.py mask $ISLE
  run --factory-startup --python-exit-code 1 -P denoise.py -- $SETS
  py smooth.py finish $ISLE
  py images.py
fi
run $O/room_uv.blend --python-exit-code 1 -P export.py
[ "$LAB" = rain ] && py signs_ja.py             # 消火器の表記を日本語にする
echo "== 終わり $(date +%H:%M)"
