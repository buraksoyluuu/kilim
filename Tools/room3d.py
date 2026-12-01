#!/usr/bin/env python3
"""
3B oda verisi üretir (Sezon 3. aşama: evin içinde dönerek gezme).
İzometrik oda çizimini (base_new.jpg) afin dönüşümle düzleştirir: zemin + sol duvar + sağ duvar dokuları.
Eşyalar: duvara asılı olanlar duvar düzlemine düzleştirilir, yerde duranlar ayakta "billboard", halılar zemine,
asılı (lamba) tavandan sarkar. Çıktı: rooms/<oda>/3d/*.png + meta.json içinde "room3d".
Yalnızca iç mekân şablonundaki odalar (aynı geometri) desteklenir; dış alanlar 2.5B görünümde kalır.
Kullanım: python3 Tools/room3d.py <oda klasörü>...
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter

N = 1024
B = np.array([512, 385.]); R = np.array([996, 668.]); L = np.array([28, 668.])
WALL_PX = 305.0
UP = np.array([0, -WALL_PX])
FLOOR = 4.0                       # dünya birimi: zemin 4×4
PXU = np.linalg.norm(R - B) / FLOOR   # zemin kenarında birim başına piksel (~140)
WALL_H = WALL_PX / PXU            # duvar yüksekliği (dünya)
STAND_SCALE = 0.8                 # iso çizim derinliği de içerir: ayakta görsel biraz küçültülür
# İç mekân şablonundaki gömülü uzun eşyalar (sağ duvar dibindeki küp + saksı, ön köşedeki minder kutusu)
DEFAULT_INPAINT = [[0.84, 0.0, 1.0, 0.36, -0.3, 0.0], [0.87, 0.87, 1.0, 1.0, 0.0, -0.45]]

def affine(img, origin, ax, ay, size):
    W, H = size
    return img.transform(size, Image.AFFINE, (ax[0]/W, ay[0]/H, origin[0], ax[1]/W, ay[1]/H, origin[1]), resample=Image.BICUBIC)

def solve(p, o, a, b):
    m = np.array([[a[0], b[0]], [a[1], b[1]]])
    return np.linalg.solve(m, np.asarray(p, float) - o)

def inpaint_floor(fl, boxes):
    """Zemine gömülü uzun eşyaları (saksı, küp) temiz zemin parçasıyla örter (döndürünce yere yapışık leke gibi durmasın)."""
    a = np.array(fl).copy(); H, W = a.shape[:2]
    for (u0, v0, u1, v1, du, dv) in boxes:
        x0, x1 = int(u0*W), int(u1*W); y0, y1 = int(v0*H), int(v1*H)
        sx, sy = int(du*W), int(dv*H)
        a[y0:y1, x0:x1] = a[y0+sy:y1+sy, x0+sx:x1+sx]
    return Image.fromarray(a)

def layer(img_path, o):
    """Eşya görselini 1024'lük oda tuvaline yerleştirir (RoomView ile aynı yer: anchors, y aşağıdan)."""
    im = Image.open(img_path).convert('RGBA')
    w, h = int(o['w']*N), int(o['h']*N)
    im = im.resize((max(1, w), max(1, h)), Image.LANCZOS)
    can = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    can.alpha_composite(im, (int(o['x']*N), int((1-o['y']-o['h'])*N)))
    return can

def build(room_dir):
    meta_p = os.path.join(room_dir, 'meta.json')
    meta = json.load(open(meta_p))
    cfg = meta.get('room3d_cfg', {})
    out = os.path.join(room_dir, '3d'); os.makedirs(out, exist_ok=True)
    base = Image.open(os.path.join(room_dir, 'base_new.jpg')).convert('RGB')
    fl = affine(base, B, R-B, L-B, (768, 768))
    fl = inpaint_floor(fl, cfg.get('inpaint', DEFAULT_INPAINT))
    fl.save(os.path.join(out, 'floor.jpg'), quality=90)
    affine(base, B+UP, L-B, -UP, (768, 420)).save(os.path.join(out, 'wall_l.jpg'), quality=90)
    affine(base, B+UP, R-B, -UP, (768, 420)).save(os.path.join(out, 'wall_r.jpg'), quality=90)
    objs = {}
    for oid, o in meta['objects'].items():
        styles = int(o.get('styles', 1))
        files = [f'{oid}_{s}.png' for s in range(styles)] if styles > 1 else [f'{oid}.png']
        ov = cfg.get('objects', {}).get(oid, {})
        lay = layer(os.path.join(room_dir, files[0]), o)
        bb = lay.getbbox()
        if bb is None: continue
        x0, y0, x1, y1 = bb
        anim = o.get('anim', 'pop')
        mount = ov.get('mount') or ('wall' if anim in ('wall', 'swing') else 'floor' if anim == 'floor' else 'stand')
        rec = {'mount': mount, 'depth': o['depth']}
        if mount == 'none':            # 3B'de anlamsız duran çizim (ör. çatı makası): gösterilmez
            objs[oid] = rec; continue
        if mount == 'wall':
            cx = (x0+x1)/2
            side = ov.get('side') or ('l' if cx < 512 else 'r')
            ax = (L-B) if side == 'l' else (R-B)
            corners = [solve((x, y), B, ax, UP) for x, y in ((x0, y0), (x1, y0), (x0, y1), (x1, y1))]
            s0 = max(0, min(c[0] for c in corners)); s1 = min(1, max(c[0] for c in corners))
            t0 = max(0, min(c[1] for c in corners)); t1 = min(1.05, max(c[1] for c in corners))
            W = 512; H = max(16, int(W * (t1-t0)*WALL_PX / ((s1-s0)*np.linalg.norm(ax))))
            names = []
            for k, f in enumerate(files):
                lk = layer(os.path.join(room_dir, f), o)
                tex = affine(lk, B + s0*ax + t1*UP, (s1-s0)*ax, -(t1-t0)*UP, (W, min(H, 1024)))
                nm = f'{oid}_w{k}.png'; tex.save(os.path.join(out, nm)); names.append(nm[:-4])
            rec.update(side=side, s0=round(s0, 4), s1=round(s1, 4), t0=round(t0, 4), t1=round(t1, 4), tex=names)
        elif mount == 'floor':
            corners = [solve((x, y), B, R-B, L-B) for x, y in ((x0, y0), (x1, y0), (x0, y1), (x1, y1))]
            u0 = max(0, min(c[0] for c in corners)); u1 = min(1, max(c[0] for c in corners))
            v0 = max(0, min(c[1] for c in corners)); v1 = min(1, max(c[1] for c in corners))
            names = []
            for k, f in enumerate(files):
                lk = layer(os.path.join(room_dir, f), o)
                tex = affine(lk, B + u0*(R-B) + v0*(L-B), (u1-u0)*(R-B), (v1-v0)*(L-B), (512, 512))
                nm = f'{oid}_f{k}.png'; tex.save(os.path.join(out, nm)); names.append(nm[:-4])
            rec.update(u0=round(u0, 4), u1=round(u1, 4), v0=round(v0, 4), v1=round(v1, 4), tex=names)
        else:
            # ayakta / asılı: kırpılmış görsel, tabanın ortası zemine
            cut = (x0, y0, x1, y1)
            names = []
            for k, f in enumerate(files):
                lk = layer(os.path.join(room_dir, f), o).crop(cut)
                nm = f'{oid}_b{k}.png'; lk.save(os.path.join(out, nm)); names.append(nm[:-4])
            foot = ov.get('foot', 0.12)          # görselin alt %12'si: iso tabanın ön kısmı → biraz geride dur
            px = ((x0+x1)/2, y1 - foot*(y1-y0))
            uv = solve(px, B, R-B, L-B)
            if 'u' in ov: uv = np.array([ov['u'], ov['v']])
            uv = np.clip(uv, 0.04, 0.96)
            sc = ov.get('scale', STAND_SCALE)
            hw = (y1-y0)/PXU*sc; ww = (x1-x0)/PXU*sc
            rec.update(u=round(float(uv[0]), 4), v=round(float(uv[1]), 4), w=round(ww, 3), h=round(hw, 3), tex=names)
            if mount == 'hang': rec['top'] = round(ov.get('top', WALL_H*1.2), 3)
        objs[oid] = rec
    bonus = {}
    for bid, o in meta.get('bonus', {}).items():
        ov = cfg.get('objects', {}).get(bid, {})
        lay = layer(os.path.join(room_dir, bid+'.png'), o); bb = lay.getbbox()
        if not bb: continue
        x0, y0, x1, y1 = bb
        mount = ov.get('mount', 'stand')
        rec = {'mount': mount, 'depth': o['depth']}
        if mount == 'wall':
            side = ov.get('side') or ('l' if (x0+x1)/2 < 512 else 'r'); ax = (L-B) if side == 'l' else (R-B)
            corners = [solve((x, y), B, ax, UP) for x, y in ((x0, y0), (x1, y0), (x0, y1), (x1, y1))]
            s0 = min(c[0] for c in corners); s1 = max(c[0] for c in corners); t0 = min(c[1] for c in corners); t1 = max(c[1] for c in corners)
            if t1 > 0.97: t0, t1 = t0 - (t1 - 0.97), 0.97      # duvar üstünden taşmasın
            # duvar süsü düz çizildi (iso değil): olduğu gibi kullan, duvara yapıştır
            lay.crop(bb).save(os.path.join(out, bid+'_w0.png'))
            rec.update(side=side, s0=round(s0, 4), s1=round(s1, 4), t0=round(t0, 4), t1=round(t1, 4), tex=[bid+'_w0'])
        else:
            lay.crop(bb).save(os.path.join(out, bid+'_b0.png'))
            uv = np.clip(solve(((x0+x1)/2, y1-0.1*(y1-y0)), B, R-B, L-B), 0.04, 0.96)
            sc = ov.get('scale', STAND_SCALE)
            rec.update(u=round(float(uv[0]), 4), v=round(float(uv[1]), 4), w=round((x1-x0)/PXU*sc, 3), h=round((y1-y0)/PXU*sc, 3), tex=[bid+'_b0'])
        bonus[bid] = rec
    meta['room3d'] = {'floor': FLOOR, 'wallH': round(WALL_H, 3), 'objects': objs, 'bonus': bonus}
    json.dump(meta, open(meta_p, 'w'), indent=1, ensure_ascii=False)
    print(room_dir, 'ok', {k: v['mount'] for k, v in objs.items()})

if __name__ == '__main__':
    for d in sys.argv[1:]: build(d)
