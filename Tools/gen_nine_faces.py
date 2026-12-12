"""Nine'nin ifadeleri (12.12): nine.png'den göz ve ağız silinir (OpenCV inpaint), yeni ifade cairo ile çizilir.
Çıktı: nine_wow, nine_think, nine_proud, nine_worried, nine_wink (Resources/art). nine.png (gülen) olduğu gibi kalır.
Çalıştır: python3 Tools/gen_nine_faces.py"""
import os, math
import numpy as np, cv2, cairocffi as cairo

ART = os.path.join(os.path.dirname(__file__), '..', 'Unity', 'Kilim', 'Assets', 'Kilim', 'Resources', 'art')
INK = (0.23, 0.15, 0.13)
LE, RE, MO = (219, 196), (293, 196), (256, 249)

src = cv2.imread(os.path.join(ART, 'nine.png'), cv2.IMREAD_UNCHANGED)
bgr, alpha = src[:, :, :3].copy(), src[:, :, 3]
# Koyu yüz çizgilerini maskele (göz yayları ve ağız), gözlük altını ve yanakları koru
hsv = cv2.cvtColor(bgr, cv2.COLOR_BGR2HSV)
dark = (hsv[:, :, 2] < 120).astype(np.uint8) * 255
zone = np.zeros_like(dark)
for c in (LE, RE): cv2.ellipse(zone, c, (18, 12), 0, 0, 360, 255, -1)
cv2.ellipse(zone, MO, (27, 15), 0, 0, 360, 255, -1)
mask = cv2.dilate(cv2.bitwise_and(dark, zone), np.ones((5, 5), np.uint8), iterations=2)
clean = cv2.inpaint(bgr, mask, 7, cv2.INPAINT_TELEA)
base = np.dstack([clean, alpha])


def draw(name, fn):
    rgba = cv2.cvtColor(base, cv2.COLOR_BGRA2RGBA)
    # cairo ARGB32 = önceden çarpılmış BGRA
    a = rgba[:, :, 3:4].astype(np.float32) / 255
    pre = (rgba[:, :, :3].astype(np.float32) * a).astype(np.uint8)
    buf = np.ascontiguousarray(np.dstack([pre[:, :, 2], pre[:, :, 1], pre[:, :, 0], rgba[:, :, 3]]))
    s = cairo.ImageSurface.create_for_data(bytearray(buf.tobytes()), cairo.FORMAT_ARGB32, 512, 512, 512 * 4)
    c = cairo.Context(s)
    c.set_source_rgb(*INK); c.set_line_cap(cairo.LINE_CAP_ROUND); c.set_line_join(cairo.LINE_JOIN_ROUND)
    fn(c)
    s.flush()
    out = np.frombuffer(s.get_data(), np.uint8).reshape(512, 512, 4).astype(np.float32)
    al = out[:, :, 3:4] / 255
    rgb = np.where(al > 0, out[:, :, :3] / np.maximum(al, 1e-6), 0)
    res = np.dstack([rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2], out[:, :, 3]]).clip(0, 255).astype(np.uint8)   # BGRA
    cv2.imwrite(os.path.join(ART, name + '.png'), res)


def arc_eye(c, ctr, up=True, w=13, lw=5.5):
    x, y = ctr
    c.set_line_width(lw)
    if up: c.arc(x, y + 5, w, math.pi * 1.1, math.pi * 1.9)
    else: c.arc(x, y - 5, w, math.pi * 0.1, math.pi * 0.9)
    c.stroke()


def dot_eye(c, ctr, r=6.5):
    x, y = ctr
    c.arc(x, y + 1, r, 0, 2 * math.pi); c.fill()
    c.set_source_rgb(1, 1, 1); c.arc(x + 2.2, y - 1.5, 2, 0, 2 * math.pi); c.fill(); c.set_source_rgb(*INK)


def brow(c, ctr, tilt):
    x, y = ctr
    c.set_line_width(4.5); c.move_to(x - 10, y - 17 + tilt); c.line_to(x + 10, y - 17 - tilt); c.stroke()


def wow(c):
    for e in (LE, RE): dot_eye(c, e, 7)
    x, y = MO; c.save(); c.translate(x, y + 2); c.scale(1, 1.25); c.arc(0, 0, 8, 0, 2 * math.pi); c.restore(); c.fill()


def think(c):
    dot_eye(c, LE); dot_eye(c, (RE[0] + 3, RE[1] - 2))
    brow(c, RE, -3)
    c.set_line_width(5.5); x, y = MO; c.move_to(x - 12, y + 2); c.curve_to(x - 4, y - 2, x + 6, y + 4, x + 14, y - 3); c.stroke()


def proud(c):
    for e in (LE, RE): arc_eye(c, e, True)
    x, y = MO
    c.move_to(x - 22, y - 6); c.curve_to(x - 14, y + 18, x + 14, y + 18, x + 22, y - 6); c.close_path(); c.fill()
    c.set_source_rgb(0.85, 0.36, 0.36); c.arc(x, y + 7, 7, 0, math.pi); c.fill()


def worried(c):
    for e in (LE, RE): dot_eye(c, e, 6)
    brow(c, LE, 3); brow(c, RE, -3)
    c.set_line_width(5.5); x, y = MO; c.arc(x, y + 14, 13, math.pi * 1.2, math.pi * 1.8); c.stroke()


def wink(c):
    dot_eye(c, LE, 7); arc_eye(c, RE, True)
    c.set_line_width(6); x, y = MO; c.arc(x, y - 8, 20, math.pi * 0.2, math.pi * 0.8); c.stroke()


for n, f in (('nine_wow', wow), ('nine_think', think), ('nine_proud', proud), ('nine_worried', worried), ('nine_wink', wink)):
    draw(n, f)
print('ok')
