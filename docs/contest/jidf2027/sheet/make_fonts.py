# 資料で使うフォントを fonts/ に用意する。  使い方: python make_fonts.py
#
# Chrome は太さを変えられるフォント（バリアブルフォント）を PDF に輪郭だけの字（Type3）で
# 埋め込む。太さを固定したファイルにしておくと、本来の形（TrueType）で埋め込まれる。
#   Noto Serif JP … Windows に入っている NotoSerifJP-VF.ttf から 500・700 を作る
#   Noto Sans JP  … ユーザーのフォントフォルダーにある太さごとのファイルを写す
#   Oxanium       … fonts/Oxanium-VF.ttf（Google Fonts の配布ファイル）から 500・600 を作る
# fonts/ はコミットしない（.gitignore 済み）。
import os
import shutil
import sys

from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "fonts")
WIN = os.path.join(os.environ.get("WINDIR", r"C:\Windows"), "Fonts")
USER = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "Windows", "Fonts")


def fixed(src, weight, name, family, style):
    dst = os.path.join(OUT, name)
    if os.path.exists(dst):
        return
    if not os.path.exists(src):
        sys.exit(f"元のフォントがありません：{src}")
    font = TTFont(src)
    instancer.instantiateVariableFont(font, {"wght": weight}, inplace=True)
    # 元のファイルの名前（ExtraLight）が残るので、作った太さの名前に書き換える
    ps = os.path.splitext(name)[0]
    for rec in font["name"].names:
        if rec.nameID in (1, 16):
            rec.string = family
        elif rec.nameID in (2, 17):
            rec.string = style
        elif rec.nameID == 4:
            rec.string = f"{family} {style}"
        elif rec.nameID == 6:
            rec.string = ps
        elif rec.nameID == 3:
            rec.string = f"{ps};fixed"
    font["OS/2"].usWeightClass = weight
    font.save(dst)
    print("作成：", name)


def copied(name):
    dst = os.path.join(OUT, name)
    if os.path.exists(dst):
        return
    for folder in (USER, WIN):
        src = os.path.join(folder, name)
        if os.path.exists(src):
            shutil.copyfile(src, dst)
            print("写し：", name)
            return
    sys.exit(f"元のフォントがありません：{name}")


os.makedirs(OUT, exist_ok=True)
serif = os.path.join(WIN, "NotoSerifJP-VF.ttf")
fixed(serif, 500, "NotoSerifJP-Medium.ttf", "Noto Serif JP", "Medium")
fixed(serif, 700, "NotoSerifJP-Bold.ttf", "Noto Serif JP", "Bold")
for n in ("NotoSansJP-Regular.ttf", "NotoSansJP-Medium.ttf", "NotoSansJP-Bold.ttf"):
    copied(n)
ox = os.path.join(OUT, "Oxanium-VF.ttf")
fixed(ox, 500, "Oxanium-Medium.ttf", "Oxanium", "Medium")
fixed(ox, 600, "Oxanium-SemiBold.ttf", "Oxanium", "SemiBold")
print("完了")
