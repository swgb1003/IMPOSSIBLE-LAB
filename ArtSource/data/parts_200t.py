# parts_200*.py の表の入れ物。T(種類, 名前, まとまり, 形, 素材, 役割, [(品番, 名前, (幅, 高さ, 奥行き mm), 重さ g, 円, 性能, 言葉, 防水), …])
TYPES = []
GROUPS = {"mechanism": "からくり", "assist": "体の補助", "water": "水", "air": "空と風", "cooking": "熱と料理", "optics": "光と表示",
          "control": "電気と制御", "opening": "しまう・開ける", "guard": "安全・防災", "laundry": "洗う・乾かす", "garden": "庭とペット", "play": "音楽と遊び"}


def T(id, label, group, shape, mat, role, models):
    TYPES.append(dict(type=id, label=label, group=group, shape=shape, mat=mat, role=role,
                      models=[m if len(m) == 8 else m + (-1,) for m in models]))
