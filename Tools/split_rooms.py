"""Oda görsellerini uygulamadan ayırır (kurulum boyutu): ilk ev (nine) uygulamada kalır, diğer evlerin odaları
Backend/worker/public/rooms/<anahtar>/ altına taşınır ve her odaya index.json (dosya → sha256, bayt) yazılır.
İstemci (RoomAssets) evi açınca indirir, doğrular, cihazda saklar; çevrimdışıysa 2D çizimle devam eder.
Kullanım: python Tools/split_rooms.py"""
import hashlib, json, os, re, shutil
SRC = 'Unity/Kilim/Assets/Kilim/Resources/rooms'
DST = 'Backend/worker/public/rooms'
home = open('Core/Runtime/Home.cs', encoding='utf-8').read()
houses = re.findall(r'H\("(\w+)",[^\n]*\n\s*new\[\] \{[^}]*\},\s*\n\s*new\[\] \{([^}]*)\}', home)
keep = set()
remote = []
for i, (hid, arts) in enumerate(houses):
    keys = re.findall(r'"(\w+)"', arts)
    (keep if i == 0 else remote).__iter__
    if i == 0: keep.update(keys)
    else: remote += keys
os.makedirs(DST, exist_ok=True)
for key in remote:
    src = os.path.join(SRC, key)
    dst = os.path.join(DST, key)
    if os.path.isdir(src):
        if os.path.isdir(dst): shutil.rmtree(dst)
        shutil.move(src, dst)
        if os.path.exists(src + '.meta'): os.remove(src + '.meta')
    if not os.path.isdir(dst): continue
    files = {}
    for f in sorted(os.listdir(dst)):
        if f == 'index.json' or f.endswith('.meta'): continue
        b = open(os.path.join(dst, f), 'rb').read()
        files[f] = {'sha256': hashlib.sha256(b).hexdigest(), 'bytes': len(b)}
    json.dump({'key': key, 'files': files}, open(os.path.join(dst, 'index.json'), 'w'), ensure_ascii=False)
print('uygulamada:', sorted(keep))
print('uzakta:', remote)
