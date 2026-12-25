#!/bin/sh
# all.sh [full | 焼き直す部位…]：人を作り直して、Unity の置き場所へ写す
#   full … 形（3D Builds）→ 布の計算 → 全部。部位（skin cloth hair cards shoes）… 軽い形と焼き込みから。何も無ければ画像と骨付けだけ
#   3D Builds の道具の場所は環境変数 CAD_CLI（cli.mjs）で渡す。靴は、部品キットのスニーカー（part_kit/build.py KIT_shoe_box）の形を使う
cd "$(dirname "$0")" || exit 1; export PYTHONUTF8=1; B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.2/blender.exe}"; D=../../../Assets/_ImpossibleLab/Art/Characters/LabPerson
bl() { "$B" -b --factory-startup -P "$@" 2>&1 | grep -E "Error:|Traceback|low |毛束|終わり|三角形|重み|書き出し|えり|そで"; }
if [ "$1" = full ]; then
  python head.py out/head 1.1; python hair.py; python hand.py; python foot.py; python cloth.py out; ./make.sh head hair hand foot shirt pants under
  bl sim.py -- shirt .011 80 35; bl sim.py -- pants .011 80 90; set -- skin cloth hair cards shoes
fi
[ $# -gt 0 ] && bl prep.py -- "$@"
python paint.py | wc -l; bl rig.py
for f in Skin Skin_n Clothes Clothes_n Hair Hair_n Shoes Shoes_n Eye; do cp out/tex/$f.png $D/$f.png; done
