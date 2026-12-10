"""Blender oda çıktısını yerine koyar (render-rooms.yml son adımı).
ilk ev (nine) odaları → Unity/Kilim/Assets/Kilim/Resources/rooms/<oda>/
diğerleri → Backend/worker/public/rooms6/<oda>/ + index.json (sha256, bayt). Eski rooms/ yayındaki sürüm için kalır.
3B gezinti verisi olan iç mekânlarda Tools/room3d.py yeniden çalışır.
Kullanım: python3 Tools/blender/install_rooms.py <çıktı klasörü>
"""
import hashlib, json, os, re, shutil, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
LOCAL = os.path.join(ROOT, 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'rooms')
REMOTE = os.path.join(ROOT, 'Backend', 'worker', 'public', 'rooms6')
OLD_REMOTE = os.path.join(ROOT, 'Backend', 'worker', 'public', 'rooms')


def first_house_keys():
    home = open(os.path.join(ROOT, 'Core', 'Runtime', 'Home.cs'), encoding='utf-8').read()
    m = re.search(r'H\("nine",[^\n]*\n\s*new\[\] \{[^}]*\},\s*\n\s*new\[\] \{([^}]*)\}', home)
    return set(re.findall(r'"(\w+)"', m.group(1))) if m else {'oda', 'mutfak', 'avlu', 'tezgah', 'bahce'}


def index(dst, key):
    files = {}
    for root, _, names in os.walk(dst):
        for f in sorted(names):
            rel = os.path.relpath(os.path.join(root, f), dst).replace(os.sep, '/')
            if rel == 'index.json' or f.endswith('.meta') or f.endswith('.glb'):
                continue
            b = open(os.path.join(root, f), 'rb').read()
            files[rel] = {'sha256': hashlib.sha256(b).hexdigest(), 'bytes': len(b)}
    json.dump({'key': key, 'files': files}, open(os.path.join(dst, 'index.json'), 'w'), ensure_ascii=False)


def main(src):
    local = first_house_keys()
    for key in sorted(os.listdir(src)):
        s = os.path.join(src, key)
        if not os.path.isfile(os.path.join(s, 'meta.json')):
            continue
        dst = os.path.join(LOCAL if key in local else REMOTE, key)
        if os.path.isdir(dst):
            shutil.rmtree(dst)
        shutil.copytree(s, dst, ignore=shutil.ignore_patterns('3d'))
        # Gerçek 3B model (GLB) her oda için sunucuda: uygulamaya gömülmez, "3B gez" açılınca iner
        glb = os.path.join(s, '3d', 'room.glb')
        had3d = False
        if os.path.isfile(glb):
            gdst = os.path.join(REMOTE, key, '3d')
            os.makedirs(gdst, exist_ok=True)
            shutil.copy(glb, os.path.join(gdst, 'room.glb'))
            b = open(glb, 'rb').read()
            mp = os.path.join(dst, 'meta.json')
            meta = json.load(open(mp))
            meta.pop('room3d', None)   # eski görsel maket kalktı
            meta['glb'] = {'sha256': hashlib.sha256(b).hexdigest(), 'bytes': len(b)}
            json.dump(meta, open(mp, 'w'), indent=1)
            had3d = True
        if key not in local:
            index(dst, key)
        print('kuruldu', key, '→', os.path.relpath(dst, ROOT), '(3B gezinti)' if had3d else '')


if __name__ == '__main__':
    main(sys.argv[1])
