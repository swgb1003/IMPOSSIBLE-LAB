# 実験に出る人（男性）

2026-12-26 から、写真のような人（`photo/`、D-117）を使う。体の骨・動き・すその変形は、下の「前の人」のものをそのまま使う。

## 写真のような人

- 架空の 30 代の男性。写真は画像生成（stable-diffusion.cpp＋FLUX.2 klein 4B、PC の中だけで動く）で作った。実在の人の写真は使っていない。
- `photo/photos/`：元の写真 16 枚。`photo/src/`：写真から頭・髪・服・手・靴の形と画像を作る道具（靴は `shoe.py` のあと `shoetone.py` で明るさと線を整える）。`photo/LabHumanPhoto_mesh.npz`：できた形。
- 書き出し：`blender --background --factory-startup --python ArtSource/blender/lab_human.py -- photo`（`Assets/_ImpossibleLab/Art/Characters/LabHumanPhoto/` へ）。
- Unity の取り込みは前の人と同じメニュー。前の人へ戻すときは、`LabHumanSetup.Setup` で `SetupPhoto` の代わりに `SetupPrevious` を呼ぶようにして、取り込みのメニューを実行する。

## 前の人

2026-12-25 に 3D Builds の人（`ArtSource/cad/human/`）へ替えたが、同じ日に利用者の決定でこの人に戻した（D-114）。

- `human.ilab_test_man.json`：MPFB（Blender の MakeHuman）のプリセット。男性・若い成人（年齢 0.5）・筋肉 0.55・アジア系 0.8／白人系 0.2、骨は game_engine、服 male_casualsuit01、靴 shoes05、髪 short04、目 low-poly（brown）、眉 eyebrow001、まつげ eyelashes01、肌 young_asian_male（GAMEENGINE）。素材はすべて makehuman_system_assets（CC0）。
- `LabHuman_base.fbx`：上のプリセットから MPFB の書き出し用コピー（形の鍵を焼き込み、服の下の体を消し、細分化なし）を Unity 向けに書き出したもの。
- 仕上げ：`blender --background --factory-startup --python ArtSource/blender/lab_human.py`（靴底から頭のてっぺんまで 1.75 m、腕を水平にした T ポーズを休みの姿勢に、画像を縮めて `Assets/_ImpossibleLab/Art/Characters/LabHuman/` へ）。靴の部品をはくときのために、靴を左右に分け、素足（`LabPerson.fbx` の足。色はこの人の手に合わせる）と、すそを長ぐつに入れる変形（TuckL・TuckR）も足す。
- 持つ小物：`blender --background --factory-startup --python ArtSource/blender/lab_human_props.py`（スマホ・紙の手提げ袋）。
- Unity の取り込み：メニュー「IMPOSSIBLE LAB → 実験に出る人を取り込む」（`LabHumanSetup`）。姿勢の確認画像：`LabHumanPreview.Run`（`Logs/human/unity_*.png`）。スマホの持ち方の計算：`LabHumanPhoneGrip.Run`（`Logs/human/phone_grip.txt`。結果を `LabHuman.PhoneGrip` に写す）。
