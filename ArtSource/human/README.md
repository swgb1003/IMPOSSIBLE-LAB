# 実験に出る人（男性）

2026-12-25 に 3D Builds の人（`ArtSource/cad/human/`）へ替えたが、同じ日に利用者の決定でこの人に戻した（D-114）。

- `human.ilab_test_man.json`：MPFB（Blender の MakeHuman）のプリセット。男性・若い成人（年齢 0.5）・筋肉 0.55・アジア系 0.8／白人系 0.2、骨は game_engine、服 male_casualsuit01、靴 shoes05、髪 short04、目 low-poly（brown）、眉 eyebrow001、まつげ eyelashes01、肌 young_asian_male（GAMEENGINE）。素材はすべて makehuman_system_assets（CC0）。
- `LabHuman_base.fbx`：上のプリセットから MPFB の書き出し用コピー（形の鍵を焼き込み、服の下の体を消し、細分化なし）を Unity 向けに書き出したもの。
- 仕上げ：`blender --background --factory-startup --python ArtSource/blender/lab_human.py`（靴底から頭のてっぺんまで 1.75 m、腕を水平にした T ポーズを休みの姿勢に、画像を縮めて `Assets/_ImpossibleLab/Art/Characters/LabHuman/` へ）。靴の部品をはくときのために、靴を左右に分け、素足（`LabPerson.fbx` の足。色はこの人の手に合わせる）と、すそを長ぐつに入れる変形（TuckL・TuckR）も足す。
- 持つ小物：`blender --background --factory-startup --python ArtSource/blender/lab_human_props.py`（スマホ・紙の手提げ袋）。
- Unity の取り込み：メニュー「IMPOSSIBLE LAB → 実験に出る人を取り込む」（`LabHumanSetup`）。姿勢の確認画像：`LabHumanPreview.Run`（`Logs/human/unity_*.png`）。スマホの持ち方の計算：`LabHumanPhoneGrip.Run`（`Logs/human/phone_grip.txt`。結果を `LabHuman.PhoneGrip` に写す）。
