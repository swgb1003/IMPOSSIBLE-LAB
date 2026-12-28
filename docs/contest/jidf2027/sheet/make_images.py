# 応募資料の画像を、録画のコマと撮り直した静止画から切り出す。
#   python make_images.py [出力フォルダ]
# 元の絵は Logs/record/（録画のコマ）にある。無いときは録画し直してから実行する。
import sys, os
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', 'images')
REC = os.environ.get('ILAB_RECORD', 'D:/IMPOSSIBLE_LAB/Logs/record')
LUT = [round(255 * (i / 255) ** 0.85) for i in range(256)] * 3  # アプリの画面は紙の上で沈むので少し明るくする
os.makedirs(OUT, exist_ok=True)

def cut(src, box, size, name, lab=True):
    im = Image.open(os.path.join(REC, src)).convert('RGB').crop(box)
    assert abs(im.size[0] / im.size[1] - size[0] / size[1]) < 0.01, (name, im.size)
    im = im.resize(size, Image.LANCZOS)
    if lab: im = im.point(LUT)
    im.save(os.path.join(OUT, name), quality=92)
    print(name, box, im.size)

# 小さい画像（幅 42.17mm・高さ 25mm）
A = 42.17 / 25
T = (900, round(900 / A))
def b(x, y, w): return (x, y, x + w, y + round(w / A))
cut('v6_final/lab/00/f_00234.jpg', b(480, 4, 1350), T, 'lab1_ask.jpg')
cut('v6_final/lab/00/f_00598.jpg', b(400, 16, 1300), T, 'lab2_build.jpg')
cut('v6_final/lab/02/f_00120.jpg', b(385, 8, 1400), T, 'lab3_edit.jpg')
cut('v6_final/lab/02/f_00900.jpg', b(480, 22, 1350), T, 'lab4_trial.jpg')
cut('v6_final/lab/03/f_00120.jpg', b(30, 34, 1350), T, 'lab6_fix.jpg')
cut('v6_final/lab/04/f_00425.jpg', b(230, 0, 1024), T, 'lab7_pub.jpg')
cut('v6_site/lib/00/f_00105.jpg', b(345, 50, 1250), T, 'lib1_find.jpg', lab=False)
cut('v6_site/lib/01/f_00064.jpg', b(1062, 23, 1000), T, 'lib2_check.jpg', lab=False)
cut('v6_site/lib/01/f_00576.jpg', b(20, 0, 1360), T, 'lib3_price.jpg', lab=False)
cut('v6_site/lib/03/f_00242.jpg', b(440, 52, 1216), T, 'lib4_adopt.jpg', lab=False)
# 大きい実験の画像（幅 134.5mm・高さ 65.6mm）
cut('v6_final/lab/03/f_00700.jpg', (67, 0, 1797, 844), (1730, 844), 'lab5_test.jpg')
# 表紙の縦長の絵（RecordRunner の -ilabRecordStills で撮った静止画。幅 169.6mm・高さ 210mm）
hero = os.path.join(REC, 'hero/v5b/t22_b39.png')
# 印刷の 300 dpi（幅 2003 px）まで縮める。PDF 全体を 3 MB に収めるため
Image.open(hero).convert('RGB').resize((2003, 2480), Image.LANCZOS).save(os.path.join(OUT, 'cover_hero.jpg'), quality=86)
print('cover_hero.jpg', Image.open(hero).size)
