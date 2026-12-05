"""Kilim 3D görsellerini Blender (bpy) ile baştan üretir ve oyuna kurar.

Kurulum: pip install bpy   (Blender 4.x/5.x Python modülü; ekran kartı gerekmez, Cycles CPU)
Çalıştır: python3 Tools/blender/render_all.py   (2 çekirdekte ~10 dk)

Üretilenler (aynı boyutlarla üzerine yazılır):
  art/nine.png            3D Nine, madalyon çerçeveli portre
  art/coin|ilmek|knot|moth.png   3D nesneler
  art/star.png, art/map_node.png beyaz 3D (oyun kodu renklendirir)
  art/medallion|logo.png  gerçek dokuma kumaş görünümlü kilim madalyonu
  art/map_kilim_0..4.png  döşenebilir dokuma harita zeminleri
  art/intro_1..4.png      tanıtım kareleri (3D Nine, tezgâh sahneleri, odalar)
  Art/icon_1024.png, Tools/store/icon_512.png  uygulama simgesi (dokuma)
Düz kaynak görseller (renk/desen) korunur: medallion/logo/map_kilim/icon kaynakları git geçmişindeki düz sürümlerdir;
yeniden üretmeden önce Tools/blender/src/ altındaki düz kopyalar kullanılır.
"""
import os, subprocess, sys, shutil
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from common import ART, ROOT, TMP

SRC = os.path.join(HERE, 'src')   # düz kaynaklar (3D'ye çevrilmeden önceki renk/desen görselleri)


def run(mod, *args):
    subprocess.check_call([sys.executable, os.path.join(HERE, mod), *args], cwd=HERE)


def main():
    for p in ('coin', 'ilmek', 'star', 'map_node', 'knot', 'moth'): run('props.py', p)
    run('nine.py')
    run('assets_fabric.py')
    run('scenes.py')
    A = ART
    for k in ['medallion', 'logo', 'coin', 'ilmek', 'star', 'map_node', 'knot', 'moth', 'nine']:
        s = Image.open(os.path.join(A, k + '.png')).size
        Image.open(os.path.join(TMP, k + '.png')).convert('RGBA').resize(s, Image.LANCZOS).save(os.path.join(A, k + '.png'), optimize=True)
    for i in range(5):
        Image.open(os.path.join(TMP, f'map_kilim_{i}.png')).convert('RGB').save(os.path.join(A, f'map_kilim_{i}.png'), optimize=True)
    for i in range(1, 5):
        Image.open(os.path.join(TMP, f'intro_{i}.png')).convert('RGB').resize((1024, 512), Image.LANCZOS).save(os.path.join(A, f'intro_{i}.png'), optimize=True)
    ic = Image.open(os.path.join(TMP, 'icon_1024.png')).convert('RGB')
    ic.save(os.path.join(ROOT, 'Unity', 'Kilim', 'Assets', 'Kilim', 'Art', 'icon_1024.png'), optimize=True)
    ic.resize((512, 512), Image.LANCZOS).save(os.path.join(ROOT, 'Tools', 'store', 'icon_512.png'), optimize=True)


if __name__ == '__main__':
    main()
