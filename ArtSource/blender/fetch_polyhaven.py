# 研究所の部屋で使う Poly Haven の素材（すべて CC0）を ArtSource/polyhaven/ に取ってくる。すでにある物は取らない。
# 実行：python -I ArtSource/blender/fetch_polyhaven.py
import json, os, urllib.request, hashlib
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'polyhaven')
UA = {'User-Agent': 'asset-fetch/1.0'}
TEX = {'concrete_wall_008': '2k', 'concrete_wall_009': '2k', 'painted_concrete_02': '2k', 'oak_veneer_01': '1k', 'poly_wool_herringbone': '1k'}
MODELS = ['mid_century_lounge_chair', 'modern_coffee_table_01', 'pachira_aquatica_01', 'potted_plant_02', 'potted_plant_04', 'anthurium_botany_01',
          'industrial_microscope', 'desk_lamp_arm_01', 'circuit_board', 'modified_thermos', 'office_notepads', 'retro_multimeter', 'binder_notebook', 'stationery_supplies',
          # 雨と風の実験場（2026-12-24）
          'korean_fire_extinguisher_01', 'ladder_sectioned_01', 'metal_tool_chest', 'metal_toolbox', 'WetFloorSign_01', 'cardboard_box_01', 'fire_alarm', 'security_camera_01',
          'hand_truck', 'utility_box_01', 'power_box_01', 'metal_stool_02', 'grass_bermuda_01', 'weed_plant_02', 'shrub_03']
HDRI = {'meadow_2': '4k'}


def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120).read()


def save(info, path):
    if os.path.exists(path):
        return
    d = get(info['url'])
    if hashlib.md5(d).hexdigest() != info['md5']:
        raise SystemExit('中身が違います：' + path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(d)
    print(os.path.relpath(path, ROOT), len(d) // 1000, 'KB')


def files(i):
    return json.loads(get('https://api.polyhaven.com/files/' + i))


for i, r in TEX.items():
    f = files(i)
    for m, short in (('Diffuse', 'diff'), ('nor_gl', 'nor_gl'), ('Rough', 'rough')):
        save(f[m][r]['jpg'], f'{ROOT}/textures/{i}/{i}_{short}_{r}.jpg')
for i, r in HDRI.items():
    f = files(i)
    save(f['hdri'][r]['hdr'], f'{ROOT}/hdri/{i}_{r}.hdr')
    save(f['tonemapped'], f'{ROOT}/hdri/{i}_tonemapped.jpg')
for i in MODELS:
    g = files(i)['gltf']['1k']['gltf']
    d = f'{ROOT}/models/{i}/'
    save(g, d + os.path.basename(g['url']))
    for p, info in g['include'].items():
        if '..' in p:
            raise SystemExit(p)
        save(info, d + p)
