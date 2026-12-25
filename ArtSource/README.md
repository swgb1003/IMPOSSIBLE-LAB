# ArtSource — 研究室のモデルの制作元

Blender 5.2（MCP for Blender 2.0）で、スクリプトから作る。`blender/CentralLab.blend` は作業ファイル（リポジトリには入れない）。
各スクリプトを Blender で `exec(open(...).read())` すれば同じ形を作り直せる。書き出しは `blender/export_unity.py` の `export_all()`。

| スクリプト | 中身 | 書き出し先（Assets/_ImpossibleLab/Art/Models） |
|---|---|---|
| `lab_common.py` | 共通（マテリアル・円環/円柱/箱・面取り） | — |
| `central_device.py` | 発明台・ホログラム円筒・天井ユニット・床リング | CentralDevice.fbx |
| `robot_arm.py` | ロボットアーム（台座／肩／肘で分割） | RobotArm.fbx |
| `lab_room.py` | 床・壁・窓・天井・サインの背板 | LabRoom.fbx |
| `lab_props.py` | 作業台・展示ケース・実験ゲート（扉は別オブジェクト） | Workbench.fbx・GalleryCase.fbx・Gate.fbx |
| `plant.py` | 観葉植物（葉は Poly Haven、鉢は自作） | Plant.fbx |
| `lab_details.py` | 小物（配管・ケーブルトレイ・通気口・操作パネル・天井の点検口/スピーカー/ダクト・床の点検口/吹き出し口/注意帯） | LabDetails.fbx |
| `part_kit.py` | 発明の部品キット（`PartKit.blend`、Unity では bakeAxisConversion で取り込む） | PartKit.fbx |

座標：スクリプトは Unity の値で書き、Blender 座標へ直す（Unity (X,Y,Z) = (−bx, bz, −by)）。
マテリアル名 `MAT_*` は Unity の `ProjectSetup.ImportModel` で LabAssets のマテリアルに置き換える。

## 外部素材（すべて CC0、Poly Haven https://polyhaven.com）

| 素材 | 作者 | 使い方 |
|---|---|---|
| concrete_floor_worn_001（テクスチャ 1K） | Dimitrios Savva, Rico Cilliers | 床。色は明るさ・コントラストを調整した版（`_diff_1k_light.jpg`） |
| kloofendal_43d_clear（HDRI のトーンマップ済み JPG） | Greg Zaal | 窓の外の空。2048×1024 に縮小してスカイボックスに |
| potted_plant_02（モデル 1K） | Rico Cilliers | 葉だけ使用（色＋切り抜きを 1 枚に合成）。土・鉢は使わない |
| white_plaster_02（テクスチャ 1K） | Rob Tuytel | 壁の凹凸とつやむら。色は白に近づけた版（`textures/make_lab_textures.py` で加工） |

### 写真のような研究所（`blender/lab_photo/`、2026-12-24、D-104）で使っている素材

作り直し方：形は `cad/lab/designs/`（CAD）と `blender/lab_photo/room.py`、光は Blender の Cycles で計算する。`sh ArtSource/blender/lab_photo/make.sh` で Unity への書き出しまで行い（この PC で約 2 時間半）、その後 Unity で `SceneBuilder.Build` を実行する。形を変えたら、光も必ず計算し直す。

`python -I ArtSource/blender/fetch_polyhaven.py` で `ArtSource/polyhaven/` に取ってくる（リポジトリには入れない）。モデルは 1K、三角形を減らして使う。

| 素材 | 作者 | 使い方 |
|---|---|---|
| concrete_wall_008（テクスチャ 2K） | Dario Barresi, Charlotte Baglioni | 壁・柱・天井のコンクリート |
| painted_concrete_02（テクスチャ 2K） | Rob Tuytel | 床と 2 階の床 |
| oak_veneer_01（テクスチャ 1K） | Jenelle van Heerden | 階段の踏み板 |
| meadow_2（HDRI 4K・トーンマップ済み JPG） | Sergej Majboroda | 窓の外の景色と、部屋を照らす空 |
| mid_century_lounge_chair | Kuutti Siitonen | いす |
| modern_coffee_table_01 | Amin | 低い机 |
| pachira_aquatica_01・anthurium_botany_01 | Rob Tuytel, Rico Cilliers | 植物 |
| potted_plant_04 | James Ray Cock | 卓上の鉢植え |
| industrial_microscope | Lukas Walzer | 作業台の小物 |
| desk_lamp_arm_01 | Yann Kervran, Kuutti Siitonen | 作業台の小物 |
| circuit_board | Benny Weimer | 作業台の小物 |
| modified_thermos | Alex Weber | 作業台の小物 |
| office_notepads | Ulan Cabanilla | 作業台の小物 |
| retro_multimeter | elli moeller | 作業台の小物 |
| binder_notebook | DaDrood | 作業台と低い机の小物 |
| stationery_supplies | Mateusz Sadek | 作業台の小物 |

### 実験に出る人（`blender/lab_human.py`、D-72・D-114）

MPFB（MakeHuman）の素材（すべて CC0）で作った男性。元は `human/`（その README を参照）。`blender --background --factory-startup --python ArtSource/blender/lab_human.py` で `Art/Characters/LabHuman/` に書き出し、Unity で「実験に出る人を取り込む」。靴の部品をはくときの素足だけは、下の 3D Builds の人の形を使う（先に `LabPerson.fbx` が要る）。

### 使っていない人（`cad/human/`、2026-12-25、D-109。利用者の決定で前の人に戻した）

外部の素材は使っていない。作り直し方は `CAD_CLI=<3D Builds の cli.mjs> sh ArtSource/cad/human/all.sh full`（その後 Unity で「実験に出る人を取り込む」）。書き出し先は `Art/Characters/LabPerson/`。

1. 形：頭 `head.py`・髪 `hair.py`・手 `hand.py`・素足 `foot.py`・服 `cloth.py` を 3D Builds の sculpt で作る。靴は部品キットのスニーカーと同じ形。
2. 服のしわ：長めに作った服を `sim.py`（Blender の布の計算）で縮めて寄せる。
3. `prep.py`：Quest 用の軽い形（着ている状態で約 32,630 三角形、靴を脱いだときだけ使う素足が 2,274）・UV・焼き込み。髪は、かたまりの上に毛束の板を重ねる。
4. `paint.py`：肌・服・髪・靴・目の画像を計算で描く（写真や出来合いの画像は使わない）。
5. `assemble.py`・`rig.py`：1 体に並べ、骨と重みを付けて FBX にする。骨の名前と位置は上の人（`Art/Characters/LabHuman/`）と同じ。
- 確かめ：`see.sh 名前 [face body hand]` で描く。

### 写真のような雨と風の実験場（2026-12-24、D-105）で足した素材

作り直し方は研究所と同じで、`LAB=rain sh ArtSource/blender/lab_photo/make.sh`（形は `cad/lab/designs/g_rain.py`・`h_rain_gear.py` と `blender/lab_photo/rain.py`）。書き出し先は `Art/RainPhoto/`。壁・床・外の景色は研究所と同じ素材を使う。

| 素材 | 作者 | 使い方 |
|---|---|---|
| korean_fire_extinguisher_01 | UM JOORIN | 壁ぎわの消火器（表記は `signs_ja.py` で日本語に描き直した） |
| ladder_sectioned_01 | MP | はしご |
| metal_tool_chest | Yann Kervran, John Hutcheson | 工具箱（引き出し） |
| metal_toolbox | Mateusz Sadek | 工具箱 |
| WetFloorSign_01 | Fran Calvente | 床の注意の札 |
| cardboard_box_01 | Rahul Chaudhary | 段ボール箱 |
| fire_alarm | Slinc | 壁の非常ベル |
| security_camera_01 | Alexander Otterbeck, Yann Kervran | 壁のカメラ |
| hand_truck | Mutanzom3D | 台車 |
| utility_box_01 | James Ray Cock | 壁の配電箱 |
| power_box_01 | Rico Cilliers, Yann Kervran | 壁の配電箱 |
| metal_stool_02 | Ulan Cabanilla | 丸いす |
| shrub_03 | Rico Cilliers | 外の植え込み |

## 自作の質感の画像

`textures/make_lab_textures.py`（`python -I` で実行）が `Assets/_ImpossibleLab/Art/Textures/Lab/` に書き出す。金属のヘアライン・樹脂のつやむらは乱数の種を固定した自作。`textures/part_surfaces.py` は部品と実験の道具の表面の質感（樹脂の梨地・塗装・ヘアライン・布目・段ボールなど。D-106）を `Art/Textures/Parts/` に書き出す（木だけ Poly Haven の oak_veneer_01 を使う）。研究室のモデルの UV は `lab_common.box_uv`（面の向きごとの投影、1m = 1）。

## 描く準備の記録（D-107）

`Assets/_ImpossibleLab/Data/Draw/Resources/ImpossibleLabDraw/Quest.graphicsstate` は、Quest で描いた素材と形の組み合わせの記録。シェーダー・素材の種類・描画の設定を変えたら取り直す（古いままでも表示は正しい。初めて描くときに止まる時間が増えるだけ）。

1. 試作用のアプリ（`jp.impossiblelab.labtrial`、開発用のビルド）を Quest に入れる。発明の一覧に見本が残るので、本体のアプリでは取らない。
2. アプリの `files` フォルダーに空でない `trace.txt` を置いて起動する。起動時の準備をせずに、記録が始まる。
3. `cmd.txt` に 1 つずつ書いて進める：`flow request` → `flow approve` → `draw all`（全部の品番と見本を描く。約 1 分）→ `flow test` → `flow improve` → `draw save`。
4. `files/Quest.graphicsstate` を `adb pull` で取り、上の場所に置き換える。`trace.txt` を消してビルドし直す。
5. 起動したときの記録の行 `[ILAB_DRAW] 描く準備 ○/○` で、全部済んだことを確かめる。
