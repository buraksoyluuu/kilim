"""Kilim · "3B gez" için gerçek oda modeli: el yapımı Blender sahnesini sade PBR'li, Draco sıkıştırmalı GLB'ye çevirir.

Düğüm adları (Unity bunlara göre gösterir/gizler):
  base               kabuk + sabit eşyalar + ağaç/çiçek (her zaman)
  T:<görev>:<stil>   görev eşyası (oyuncunun seçtiği stil görünür; yapılmadıysa gizli)
  B:<bölüm>:<kimlik> oda bonus süsleri (bonus / lv2 / lv3)
Prosedürel malzemeler dosyaya taşınmaz: her malzemenin _tag() karşılığı (renk / doku / pürüzlülük / metal / ışıma) kullanılır.

Kullanım: python3 Tools/blender/export_glb.py OUT_DIR oda [oda ...]   →  OUT_DIR/<oda>/room.glb
"""
import os, sys, math

HERE = os.path.dirname(os.path.abspath(__file__))
sys.argv = [sys.argv[0]] + sys.argv[1:]
import rooms_blender as R  # noqa: E402
import bpy  # noqa: E402
from mathutils import Matrix  # noqa: E402

G = R.G


def simple_material(m):
    """Prosedürel malzemeyi glTF'in anladığı sade Principled'a çevirir (yerinde)."""
    if m is None or m.get('g_simple'):
        return
    col = m.get('g_col') or '#B8B0A0'
    img = m.get('g_img') or ''
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(b.outputs['BSDF'], out.inputs['Surface'])
    b.inputs['Roughness'].default_value = float(m.get('g_rough', 0.7))
    b.inputs['Metallic'].default_value = float(m.get('g_metal', 0.0))
    if img and os.path.exists(img):
        tc = nt.nodes.new('ShaderNodeTexCoord')
        rep = list(m.get('g_rep', [1, 1]))
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = bpy.data.images.load(img, check_existing=True)
        if rep != [1, 1]:
            mp = nt.nodes.new('ShaderNodeMapping')
            mp.inputs['Scale'].default_value = (rep[0], rep[1], 1)
            nt.links.new(tc.outputs['UV'], mp.inputs['Vector'])
            nt.links.new(mp.outputs['Vector'], t.inputs['Vector'])
        else:
            nt.links.new(tc.outputs['UV'], t.inputs['Vector'])
        nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    else:
        b.inputs['Base Color'].default_value = R.HL.lin(col)
    e = float(m.get('g_emit', 0.0))
    if e > 0:
        b.inputs['Emission Color'].default_value = R.HL.lin(col)
        b.inputs['Emission Strength'].default_value = e
    a = float(m.get('g_alpha', 1.0))
    if a < 0.999:
        b.inputs['Alpha'].default_value = a
        m.surface_render_method = 'BLENDED'
    m['g_simple'] = 1


def bake_group(objs, name, parent):
    """Grubun modifier'larını uygular, sade malzemeye çevirir, tek düğüm altına toplar."""
    for o in objs:
        if o.type == 'MESH' and len(o.data.vertices) > 1500:   # yoğun ağlar (yaprak, çimen) mobil için seyreltilir
            nv = len(o.data.vertices)
            dm = o.modifiers.new('dec', 'DECIMATE')
            dm.ratio = max(0.2, 1200 / nv)
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    meshes = []
    empty = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(empty)
    empty.parent = parent
    for o in objs:
        if o.type == 'FONT':
            me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
            n = bpy.data.objects.new(o.name + '_m', me)
            bpy.context.scene.collection.objects.link(n)
            n.matrix_world = o.matrix_world.copy()
            for s in o.data.materials:
                pass
            bpy.data.objects.remove(o)
            o = n
        if o.type != 'MESH':
            continue
        if o.modifiers:
            me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
            o.modifiers.clear()
            old = o.data
            o.data = me
            if old.users == 0:
                bpy.data.meshes.remove(old)
        for ms in o.material_slots:
            simple_material(ms.material)
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
        meshes.append(o)
    # tek ağ: çizim çağrısı az olsun (malzeme yuvaları korunur)
    if len(meshes) > 1:
        with bpy.context.temp_override(active_object=meshes[0], selected_editable_objects=meshes, object=meshes[0]):
            bpy.ops.object.join()
    if meshes:
        j = meshes[0]
        j.name = name + '_mesh'
        mw = j.matrix_world.copy()
        j.parent = empty
        j.matrix_world = mw
    return empty


def bake_ao(meshes, samples=24):
    """Ortam gölgesini (köşe kararması, eşya altı gölge) köşe rengine pişirir: oyunda gerçek gölge maliyeti olmadan derinlik."""
    sc = bpy.context.scene
    sc.cycles.samples = samples
    sc.render.bake.target = 'VERTEX_COLORS'
    for o in meshes:
        me = o.data
        if 'ao' not in me.color_attributes:
            me.color_attributes.new('ao', 'BYTE_COLOR', 'POINT')
        me.color_attributes.active_color = me.color_attributes['ao']
        me.color_attributes.render_color_index = me.color_attributes.find('ao')
    try:
        sc.world.light_settings.distance = 0.8   # yalnız yakın köşe/eşya altı; odanın duvarları her şeyi karartmasın
    except Exception:
        pass
    import re as _re
    def tid_of(o):
        m = _re.match(r'T:([^:]+):(\d+)', o.name)
        return m.group(1) if m else None
    for o in meshes:
        # Aynı eşyanın diğer stilleri aynı yerde durur: pişirirken onları gizle (yoksa birbirini kapatıp simsiyah çıkıyordu)
        tid = tid_of(o)
        hidden = [x for x in meshes if x is not o and tid and tid_of(x) == tid]
        for x in hidden: x.hide_render = True
        try:
            with bpy.context.temp_override(active_object=o, selected_objects=[o], selected_editable_objects=[o], object=o):
                bpy.ops.object.bake(type='AO')
        except Exception as e:
            print('ao bake atlandı', o.name, e)
        finally:
            for x in hidden: x.hide_render = False


def export(key, out_root):
    shell, tasks, fixed = G.AREAS[key]
    cx = R.BCtx(old=False)
    shell(cx)
    if f'fixed_{key}' in R.HAND:
        cx.rec.append(('3d', 'hand', dict(fn=f'fixed_{key}', args=(), kw={}), None))
    elif fixed:
        R.call_fn(cx, fixed)
    for tid, (fn, anim) in tasks.items():
        for si in range(G.STYLES.get(tid, 1)):
            sub = R.BCtx(old=False)
            sub.grp = f'T:{tid}:{si}'
            R.call_fn(sub, fn, si)
            cx.rec += [(it[0], it[1], it[2], f'T:{tid}:{si}') if it[0] == '3d' else it for it in sub.rec]
            cx.pats.update(sub.pats)
    secs = {}
    if key in G.KAP_BONUS:
        secs['bonus'] = G.KAP_BONUS[key]
    if key in ('cesme', 'firin', 'degirmen', 'kahve', 'pazar', 'dugun'):
        secs.update(G.VILLAGE_LV)
    for sec, items in secs.items():
        for bid, fn in items.items():
            hk = next((h for h in (f'{sec}:{key}:{bid}', f'{sec}:*:{bid}') if h in R.HAND), None)
            if hk:
                cx.rec.append(('3d', 'hand', dict(fn=hk, args=(), kw={}), f'B:{sec}:{bid}'))
    objs = R.scene_for(cx, False, 64, 1, R.is_indoor(cx))
    # ışıklar oyunda shader'dan gelir: gruplardan çıkar, sonra sil
    objs = {g: [o for o in os_ if o.type not in ('LIGHT', 'CAMERA')] for g, os_ in objs.items()}
    for o in list(bpy.context.scene.objects):
        if o.type in ('LIGHT', 'CAMERA'):
            bpy.data.objects.remove(o)
    root = bpy.data.objects.new('room', None)
    bpy.context.scene.collection.objects.link(root)
    base = []
    groups = {}
    for g, os_ in objs.items():
        if not g or not (g.startswith('T:') or g.startswith('B:')):
            base += os_
        else:
            groups[g] = os_
    bake_group(base, 'base', root)
    for g, os_ in groups.items():
        bake_group(os_, g, root)
    bake_ao([o for o in bpy.context.scene.objects if o.type == 'MESH'])
    d = os.path.join(out_root, key)
    os.makedirs(d, exist_ok=True)
    path = os.path.join(d, 'room.glb')
    kw = dict(filepath=path, export_format='GLB', export_yup=True, export_apply=True, export_image_format='JPEG',
              export_draco_mesh_compression_enable=True, export_draco_mesh_compression_level=7,
              export_lights=False, export_cameras=False, export_vertex_color='ACTIVE')
    try:
        bpy.ops.export_scene.gltf(**kw)
    except TypeError:
        kw.pop('export_image_format')
        bpy.ops.export_scene.gltf(**kw)
    except Exception as e:   # Draco kütüphanesi yoksa sıkıştırmasız
        print('draco yok:', e)
        kw['export_draco_mesh_compression_enable'] = False
        bpy.ops.export_scene.gltf(**kw)
    print('glb', key, os.path.getsize(path) // 1024, 'KB', flush=True)


if __name__ == '__main__':
    out = sys.argv[1]
    for k in sys.argv[2:] or list(G.AREAS.keys()):
        export(k, out)
