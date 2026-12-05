"""Nine (3D büst) — madalyon çerçeveli portre (art/nine.png, 512)."""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
from PIL import Image, ImageDraw, ImageFilter


def mat2(name,col,rough=0.6,sss=0.0,emit=None,metal=0.0,sheen=0.0):
    return mat(name, col, rough, metal=metal, sss=sss, sheen=sheen)


def obj_sphere(name,loc,scale,m,seg=64):
    o = sphere(loc, scale, m, seg); o.name = name; return o


def build_nine():
    SKIN=mat2('skin','#F1C29B',0.5,sss=0.15)
    RED=mat2('scarf','#B8382B',0.75,sheen=0.6)
    NAVY=mat2('vest','#26385F',0.8,sheen=0.5)
    GOLD=mat2('gold','#E2B04A',0.3,metal=0.8)
    DARK=mat2('dark','#3A2A22',0.4)
    PINK=mat2('cheek','#E88A7E',0.6)
    WHITE=mat2('white','#F6EFE3',0.7)
    # head
    head=obj_sphere('head',(0,0,1.55),(0.62,0.58,0.66),SKIN)
    # scarf: bigger sphere, remove front-face area via boolean with an ellipsoid cutter
    scarf=obj_sphere('scarf',(0,0.06,1.62),(0.74,0.72,0.80),RED)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=24,location=(0,-0.55,1.50));cut=bpy.context.object;cut.scale=(0.50,0.6,0.58)
    bo=scarf.modifiers.new('cut','BOOLEAN');bo.object=cut;bo.operation='DIFFERENCE';bo.solver='EXACT'
    bpy.context.view_layer.objects.active=scarf;bpy.ops.object.modifier_apply(modifier='cut');cut.hide_render=True;cut.hide_viewport=True
    sol=scarf.modifiers.new('sol','SOLIDIFY');sol.thickness=0.03
    # scarf drape under chin
    drape=obj_sphere('drape',(0,0.12,1.02),(0.70,0.56,0.30),RED)
    # gold coins (pullu) along the face opening rim
    import math
    for i in range(11):
        a=math.radians(-75+i*15)
        x=math.sin(a)*0.50; z=1.50+math.cos(a)*0.60
        if z<1.2: continue
        bpy.ops.mesh.primitive_cylinder_add(radius=0.055,depth=0.02,location=(x,-0.52+abs(x)*0.25,z),rotation=(math.radians(90),0,0))
        c=bpy.context.object;c.data.materials.append(GOLD);bpy.ops.object.shade_smooth()
    # body
    bpy.ops.mesh.primitive_cone_add(vertices=64,radius1=1.05,radius2=0.55,depth=1.1,location=(0,0.1,0.35))
    body=bpy.context.object;body.data.materials.append(NAVY);bpy.ops.object.shade_smooth()
    bv=body.modifiers.new('bv','BEVEL');bv.width=0.25;bv.segments=8
    # collar white
    obj_sphere('collar',(0,0.0,0.88),(0.42,0.3,0.12),WHITE)
    # gold diamonds on vest
    for i,x in enumerate([-0.6,-0.3,0,0.3,0.6]):
        bpy.ops.mesh.primitive_cube_add(size=0.13,location=(x,-0.86+abs(x)*0.25,0.45-abs(x)*0.05),rotation=(0,math.radians(45),0))
        d=bpy.context.object;d.scale=(1,0.25,1);d.data.materials.append(GOLD)
    # face: eyes (closed smile arcs) as torus segments
    def arc(name,loc,r,rot,m,thick=0.022):
        bpy.ops.mesh.primitive_torus_add(major_radius=r,minor_radius=thick,location=loc,rotation=rot,major_segments=48,minor_segments=12)
        t=bpy.context.object;t.name=name;t.data.materials.append(m);bpy.ops.object.shade_smooth()
        # cut lower half
        bpy.ops.mesh.primitive_cube_add(size=1,location=(loc[0],loc[1],loc[2]-0.5));cb=bpy.context.object
        b=t.modifiers.new('c','BOOLEAN');b.object=cb;b.operation='DIFFERENCE';bpy.context.view_layer.objects.active=t;bpy.ops.object.modifier_apply(modifier='c')
        bpy.data.objects.remove(cb);return t
    arc('eyeL',(-0.21,-0.555,1.62),0.075,(math.radians(90),0,0),DARK)
    arc('eyeR',(0.21,-0.555,1.62),0.075,(math.radians(90),0,0),DARK)
    # smile (upside-down arc)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.12,minor_radius=0.022,location=(0,-0.56,1.40),rotation=(math.radians(90),0,0),major_segments=48,minor_segments=12)
    sm=bpy.context.object;sm.data.materials.append(DARK);bpy.ops.object.shade_smooth()
    bpy.ops.mesh.primitive_cube_add(size=1,location=(0,-0.56,1.40+0.5));cb=bpy.context.object
    b=sm.modifiers.new('c','BOOLEAN');b.object=cb;b.operation='DIFFERENCE';bpy.context.view_layer.objects.active=sm;bpy.ops.object.modifier_apply(modifier='c');bpy.data.objects.remove(cb)
    obj_sphere('nose',(0,-0.6,1.50),(0.07,0.06,0.06),SKIN)
    for x in (-0.33,0.33): obj_sphere('cheek',(x,-0.47,1.47),(0.11,0.05,0.075),PINK)
    # glasses (thin gold rings)
    for x in (-0.21,0.21):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.13,minor_radius=0.012,location=(x,-0.6,1.60),rotation=(math.radians(90),0,0));g=bpy.context.object;g.data.materials.append(GOLD);bpy.ops.object.shade_smooth()
    bpy.ops.mesh.primitive_cylinder_add(radius=0.01,depth=0.16,location=(0,-0.61,1.62),rotation=(0,math.radians(90),0));bpy.context.object.data.materials.append(GOLD)


def portrait(out, size=512, samples=64):
    reset(samples, (size, size))
    build_nine()
    # çerçeve: krem disk (arka) + kırmızı halka
    cream = mat('cream', '#F6EADA', 0.8, sheen=0.4)
    cyl((0, 0.95, 1.30), 1.6, 0.1, cream, rot=(math.radians(90), 0, 0), verts=128)
    ring = mat('ringred', '#B23A2E', 0.45, coat=0.5)
    torus((0, -1.25, 1.30), 1.31, 0.07, ring, rot=(math.radians(90), 0, 0))
    gold = mat('ringgold', '#E2B04A', 0.3, metal=0.9)
    torus((0, -1.22, 1.30), 1.215, 0.02, gold, rot=(math.radians(90), 0, 0))
    camera((0.0, -14, 1.30), (0, 0, 1.30), lens=36 * 14 / 3.05)
    studio((0, 0, 1.2), 1.3)
    tmp = os.path.join(TMP, 'nine_raw.png'); render(tmp)
    im = Image.open(tmp).convert('RGBA')
    m = Image.new('L', (size * 4, size * 4), 0); ImageDraw.Draw(m).ellipse([size * 4 * 0.035, size * 4 * 0.035, size * 4 * 0.965, size * 4 * 0.965], fill=255)
    m = m.resize((size, size), Image.LANCZOS)
    a = Image.new('RGBA', im.size, (0, 0, 0, 0)); a.paste(im, (0, 0), m)
    a.save(out)
    return out


if __name__ == '__main__':
    portrait(os.path.join(TMP, 'nine.png'))
