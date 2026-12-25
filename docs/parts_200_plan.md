## 増やす部品の提案（今の 90 種類に 110 種類を足して、200 種類にする）

今の一覧と重ならないものだけを選びました。分野ごとに、足りない「できること」と実験を 1 組にしています。

| 分野 | 増やす部品 | 作れるようになる発明の例 | 足す実験 |
|---|---|---|---|
| からくり（10） | カム、クランク、送りねじ、ラチェット、クラッチ、ダンパー、はずみ車、自在継手、軸受け、ぜんまい | 電池なしで動くおもちゃ、静かに閉まるふた | くり返し動かす（何回でこわれるか） |
| 体の補助（9） | 空気の人工筋肉、形状記憶ワイヤー、空気シリンダー、強いゴム、関節サポーター、体に沿う骨組み、腰ベルト、つえの先、肩当て | 立ち上がりを助けるズボン、腰が楽な荷物ベルト | 立つ・しゃがむ・持つ（体の負担） |
| 水（10） | 浮き、スクリュー、かじ・ひれ、いかり、水車、雨どい、浄水カートリッジ、蛇口アダプター、シャワーヘッド、吸水マット | 池のごみを集める船、雨水をためる装置 | 水に浮かべて進む、水をきれいにする |
| 空と風（9） | 翼、尾翼、パラシュート、帆、風車、プロペラガード、着陸脚、風向き板、風よけ | ゆっくり降りる荷物、風で光る街灯 | 空から降りる、風で発電する |
| 熱と料理（9） | 加熱プレート、電磁加熱コイル、蒸気発生器、かき混ぜ羽根、鍋・ボウル、温度調節器、蓄熱材、保冷剤、換気フード | こげない自動なべ、夏の冷たい弁当箱 | 温めて混ぜる（何分で何度か、むら） |
| 光と表示（9） | レンズ、鏡、拡散カバー、色フィルター、光ファイバー、点字表示器、調光フィルム、ランプシェード、標識板 | 小さい字を読む台、まぶしくない照明 | 文字を読む（読める距離、まぶしさ） |
| 電気と制御（10） | 制御基板、モータードライバー、リレー、ヒューズ、電線、電圧変換器、充電コントローラー、アンテナ、記録メモリー、非常停止ボタン | 本当に動く電気の構成 | 電気の余裕と非常停止 |
| しまう・開ける（9） | ふた、引き戸、シャッター、ファスナー、仕切り板、薬ケース、暗証キー、かご、IC タグ | 飲み忘れを防ぐ薬箱、置き配ボックス | 出し入れする（届くか、かかる時間） |
| 安全・防災（10） | 滑り止めシート、手すり、柵、安全ベルト、ひじ・ひざ当て、ゴーグル、耳当て、防音材、マスク、非常ベル | 転びにくいふみ台、静かな勉強スペース | すべる・寄りかかる、音をさえぎる |
| 洗う・乾かす（8） | スポンジ、粘着ローラー、ハンガー、物干し棒、回転ドラム、しぼり器、除湿剤、ごみ箱 | 部屋干しが早く乾くラック | 洗って乾かす（落ちる汚れ、乾く時間） |
| 庭とペット（9） | 支柱、温室カバー、土、種まき器、水耕トレイ、えさ皿、首輪、引きひも、止まり木 | 留守番ペットの見守りえさ台、窓辺の畑 | 留守のあいだの世話（水とえさが何日もつか） |
| 音楽と遊び（8） | 弦、鍵盤、太鼓の膜、鈴、組み立てブロック、ボール、ブランコの座、ジョイスティック | 歩くと鳴る靴、片手で弾ける楽器 | 鳴らす・遊ぶ（音の高さ、反応の速さ） |

- 実験は 18 → 33 種類になります。
- 部品 1 種類ごとに、大きさ・重さ・値段の違う品を 3 つ前後用意します（品番は 377 → 約 700）。
- 種類が増えると AI に渡す説明も長くなり、1 回の設計の料金と待ち時間が増えます。依頼に関係する分野だけを渡す形に変えて抑えます。
- 刃物・火・薬品は、安全のため入れていません。

---

# 実装の設計（2026-12-25、利用者の承認「そのまま進めて」）

進め方：①部品のデータ → ②3D Builds の形 → ③機能と実験の計算 → ④実験場での見せ方 → ⑤AI への渡し方 → ⑥検証と Quest。

## 部品のまとまり（新しい 12 個）と種類の ID

- mechanism からくり：cam crank lead_screw ratchet clutch damper flywheel universal_joint bearing mainspring
- assist 体の補助：air_muscle sma_wire air_cylinder power_band joint_brace exo_frame lumbar_belt cane_tip shoulder_pad
- water 水：float screw_prop rudder_fin anchor water_wheel rain_gutter water_filter faucet_adapter shower_head absorb_mat
- air 空と風：wing tail_fin parachute sail wind_turbine prop_guard landing_leg wind_vane windshield
- cooking 熱と料理：hot_plate induction_coil steam_maker stirrer pot thermostat heat_store ice_pack range_hood
- optics 光と表示：lens mirror diffuser color_filter optical_fiber braille_display dimming_film lampshade sign_plate
- control 電気と制御：control_board motor_driver relay fuse cable voltage_converter charge_controller antenna memory_card emergency_stop
- opening しまう・開ける：lid sliding_door shutter zipper divider pill_case code_lock basket ic_tag
- guard 安全・防災：anti_slip_sheet handrail fence safety_belt joint_pad goggles earmuff sound_panel face_mask emergency_bell
- laundry 洗う・乾かす：sponge sticky_roller hanger drying_rod rotary_drum wringer desiccant trash_bin
- garden 庭とペット：plant_stake greenhouse_cover potting_soil seeder hydro_tray pet_bowl pet_collar pet_leash perch
- play 音楽と遊び：music_string keyboard_keys drum_skin bell toy_block ball swing_seat joystick

## 足す機能（40 → 62）

spring_drive ぜんまいで動かす／soft_stop ゆっくり止める／assist_motion 体の動きを助ける／float_on_water 浮く／propel_water 水の上を進む／purify_water 水をきれいにする／glide_down ゆっくり降りる／heat_cook 温めて調理する／stir かき混ぜる／magnify 大きく見せる／soften_light まぶしさをおさえる／protect_circuit 電気を守る／store_sort しまって分ける／lock_access 鍵をかける／prevent_slip すべりを止める／support_lean 寄りかかりを支える／block_sound 音をさえぎる／wash 洗う／dry 乾かす／grow 育てる／play_tone 音を鳴らす／play_control 操作して遊ぶ。generate_power は風車・水車でも使えるようにする。

## 足す実験（18 → 33）

| ID | 名前 | 主な計測 |
|---|---|---|
| repeat_motion | くり返し動かす | 寿命の余裕、ぜんまいで動く時間、閉まる速さ |
| body_move | 立つ・しゃがむ・持つ | 腰の負担、ひざの負担 |
| water_surface | 水に浮かべて進む | 浮力の余裕、傾き、進む時間 |
| water_clean | 水をきれいにする | にごりの取れる割合、かかる時間、フィルターのもち |
| air_descent | 空から降りる | 着地の速さ、降りる時間、流される距離 |
| wind_generate | 風で発電する | 発電の電力、使う電気との比 |
| cook_food | 温めて混ぜる | 目標の温度までの時間、温度のむら、こげの余裕 |
| read_text | 文字を読む | 読める距離、まぶしさ |
| electric_check | 電気の余裕と非常停止 | 電流の余裕、電圧の下がり、止まるまでの時間 |
| put_take | 出し入れする | 手が届くか、取り出す時間、入る数、当てられる確率 |
| slip_lean | すべる・寄りかかる | すべりの余裕、支える力の余裕 |
| sound_block | 音をさえぎる | 中に届く音、減る量 |
| wash_dry | 洗って乾かす | 落ちる汚れ、乾く時間、使う水 |
| away_care | 留守のあいだの世話 | 水がもつ日数、えさがもつ日数 |
| play_sound | 鳴らす・遊ぶ | 音の高さのずれ、聞こえる大きさ、反応の遅れ |

## 進み具合

- [x] 「研究所の試作」を Quest から消した（データの写しは Builds/Android/installed/labtrial_files_2026-12-25）
- [x] ① 部品のデータ：110 種類・330 品番を足し、201 種類・711 品番にした（`Core/Catalog`、`ArtSource/data/parts_200*.py`）
- [x] ② 3D Builds の形：新しい部品の形と、実験の道具（水槽・送風機・電流計など）。形は全部で 577
- [x] ③ 機能 22・実験 15 の計算（式は `docs/blocks.md` 18 章）、標準の計画、改良の提案、見本の発明 15 件
- [x] ④ 実験場での見せ方（`docs/experiments.md` 5 章）
- [x] ⑤ AI への渡し方：依頼に関係する分野の品番だけを添える（D-111）。本物の AI で 15 件すべて設計できた（`docs/eval/README.md`）
- [x] ⑥-1 PC の検証：EditMode 537/537、通し検証 PASS 3,070・FAIL 0、文字の点検 0 件（2026-12-25）
- [x] ⑥-2 Quest：描く準備の記録を取り直し、約 72 fps・メモリ 約 1.54 GB を確かめて、本体のアプリを導入した（2026-12-25。詳しくは `docs/IMPLEMENTATION_STATUS.md` 8週目 97）
- [ ] かぶっての確認（新しい部品と実験の見え方・操作）
