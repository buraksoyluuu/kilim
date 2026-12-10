using System;
using System.Collections.Generic;
using System.Text;
using Kilim.Core;
using UnityEngine;

namespace Kilim.Game
{
    /// <summary>
    /// Kilim'in kendi küçük GLB okuyucusu ("3B gez" oda modelleri için; Tools/blender/export_glb.py üretir).
    /// Paket bağımlılığı yok: düğüm ağacı, üçgen ağlar (konum/normal/uv/köşe rengi), sade PBR malzeme (renk, doku,
    /// doku tekrarı KHR_texture_transform, ışıma, saydamlık). glTF sağ el Y-yukarı → Unity sol el: X eksenini aynalar.
    /// Köşe rengi (COLOR_0) Blender'da pişirilmiş ortam gölgesidir; gölge hesabı olmadan derinlik verir.
    /// </summary>
    public sealed class GlbModel
    {
        public GameObject Root;
        public readonly List<Material> Materials = new List<Material>();
        public readonly List<Mesh> Meshes = new List<Mesh>();
        public readonly List<Texture2D> Textures = new List<Texture2D>();
        public readonly Dictionary<string, GameObject> Nodes = new Dictionary<string, GameObject>();

        public void Destroy()
        {
            foreach (var m in Materials) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (var m in Meshes) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (var t in Textures) if (t != null) UnityEngine.Object.Destroy(t);
            if (Root != null) UnityEngine.Object.Destroy(Root);
        }
    }

    public static class GlbLoader
    {
        private static Shader _lit;
        private static Shader Lit => _lit != null ? _lit : (_lit = Resources.Load<Shader>("shaders/KilimRoomLit") ?? Shader.Find("Sprites/Default"));

        public static GlbModel Load(byte[] glb, int layer, Transform parent)
        {
            if (glb == null || glb.Length < 20 || BitConverter.ToUInt32(glb, 0) != 0x46546C67) throw new Exception("GLB değil");
            int jsonLen = BitConverter.ToInt32(glb, 12);
            var json = Encoding.UTF8.GetString(glb, 20, jsonLen);
            int binStart = 20 + jsonLen + 8;
            var root = MiniJson.Parse(json) as Dictionary<string, object> ?? throw new Exception("GLB JSON okunamadı");
            var model = new GlbModel();
            var ctx = new Ctx { Glb = glb, Bin = binStart, J = root, Model = model, Layer = layer };

            var scenes = L(root, "scenes");
            int sceneIx = root.TryGetValue("scene", out var si) ? Convert.ToInt32(si) : 0;
            var sceneNodes = scenes.Count > 0 ? L(scenes[sceneIx] as Dictionary<string, object>, "nodes") : new List<object>();
            model.Root = new GameObject("glb");
            model.Root.layer = layer;
            model.Root.transform.SetParent(parent, false);
            foreach (var n in sceneNodes) BuildNode(ctx, Convert.ToInt32(n), model.Root.transform);
            return model;
        }

        private sealed class Ctx
        {
            public byte[] Glb;
            public int Bin;
            public Dictionary<string, object> J;
            public GlbModel Model;
            public int Layer;
            public readonly Dictionary<int, Material> Mats = new Dictionary<int, Material>();
            public readonly Dictionary<int, Texture2D> Texs = new Dictionary<int, Texture2D>();
        }

        private static List<object> L(Dictionary<string, object> d, string k) =>
            d != null && d.TryGetValue(k, out var o) && o is List<object> l ? l : new List<object>();

        private static Dictionary<string, object> D(Dictionary<string, object> d, string k) =>
            d != null && d.TryGetValue(k, out var o) ? o as Dictionary<string, object> : null;

        private static float Fl(object o) => Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture);

        private static void BuildNode(Ctx c, int ix, Transform parent)
        {
            var n = L(c.J, "nodes")[ix] as Dictionary<string, object>;
            string name = n.TryGetValue("name", out var nm) ? nm as string : "node" + ix;
            var go = new GameObject(name);
            go.layer = c.Layer;
            go.transform.SetParent(parent, false);
            var t = L(n, "translation");
            if (t.Count == 3) go.transform.localPosition = new Vector3(-Fl(t[0]), Fl(t[1]), Fl(t[2]));
            var r = L(n, "rotation");
            if (r.Count == 4) go.transform.localRotation = new Quaternion(Fl(r[0]), -Fl(r[1]), -Fl(r[2]), Fl(r[3]));
            var s = L(n, "scale");
            if (s.Count == 3) go.transform.localScale = new Vector3(Fl(s[0]), Fl(s[1]), Fl(s[2]));
            if (!c.Model.Nodes.ContainsKey(name)) c.Model.Nodes[name] = go;
            if (n.TryGetValue("mesh", out var mi)) BuildMesh(c, Convert.ToInt32(mi), go);
            foreach (var ch in L(n, "children")) BuildNode(c, Convert.ToInt32(ch), go.transform);
        }

        private static void BuildMesh(Ctx c, int ix, GameObject go)
        {
            var m = L(c.J, "meshes")[ix] as Dictionary<string, object>;
            var prims = L(m, "primitives");
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color32>();
            var subs = new List<int[]>();
            var mats = new List<Material>();
            foreach (var po in prims)
            {
                var p = po as Dictionary<string, object>;
                var at = D(p, "attributes");
                if (at == null || !at.ContainsKey("POSITION")) continue;
                int b = verts.Count;
                var pos = Floats(c, Convert.ToInt32(at["POSITION"]), out int pc);
                for (int i = 0; i < pc; i++) verts.Add(new Vector3(-pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]));
                if (at.TryGetValue("NORMAL", out var na))
                {
                    var nr = Floats(c, Convert.ToInt32(na), out _);
                    for (int i = 0; i < pc; i++) norms.Add(new Vector3(-nr[i * 3], nr[i * 3 + 1], nr[i * 3 + 2]));
                }
                else for (int i = 0; i < pc; i++) norms.Add(Vector3.up);
                // doku tekrarı (KHR_texture_transform) CPU'da uygulanır; glTF uv üstten → Unity alttan
                Vector2 off = Vector2.zero, sc = Vector2.one;
                int matIx = p.TryGetValue("material", out var mo) ? Convert.ToInt32(mo) : -1;
                if (matIx >= 0) TexTransform(c, matIx, out off, out sc);
                if (at.TryGetValue("TEXCOORD_0", out var ua))
                {
                    var uv = Floats(c, Convert.ToInt32(ua), out _);
                    for (int i = 0; i < pc; i++) uvs.Add(new Vector2(uv[i * 2] * sc.x + off.x, 1f - (uv[i * 2 + 1] * sc.y + off.y)));
                }
                else for (int i = 0; i < pc; i++) uvs.Add(Vector2.zero);
                if (at.TryGetValue("COLOR_0", out var ca))
                {
                    var cl = Floats(c, Convert.ToInt32(ca), out _, out int comps);
                    for (int i = 0; i < pc; i++)
                        cols.Add(new Color32((byte)(Mathf.Clamp01(cl[i * comps]) * 255), (byte)(Mathf.Clamp01(cl[i * comps + 1]) * 255),
                            (byte)(Mathf.Clamp01(cl[i * comps + 2]) * 255), 255));
                }
                else for (int i = 0; i < pc; i++) cols.Add(new Color32(255, 255, 255, 255));
                int[] idx;
                if (p.TryGetValue("indices", out var ia))
                {
                    var raw = Ints(c, Convert.ToInt32(ia));
                    idx = new int[raw.Length];
                    for (int i = 0; i + 2 < raw.Length; i += 3) { idx[i] = raw[i] + b; idx[i + 1] = raw[i + 2] + b; idx[i + 2] = raw[i + 1] + b; }
                }
                else
                {
                    idx = new int[pc];
                    for (int i = 0; i + 2 < pc; i += 3) { idx[i] = b + i; idx[i + 1] = b + i + 2; idx[i + 2] = b + i + 1; }
                }
                subs.Add(idx);
                mats.Add(Mat(c, matIx));
            }
            if (subs.Count == 0) return;
            var mesh = new Mesh { name = m.TryGetValue("name", out var mn) ? mn as string : "mesh" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
            mesh.RecalculateBounds();
            c.Model.Meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
        }

        private static void TexTransform(Ctx c, int matIx, out Vector2 off, out Vector2 sc)
        {
            off = Vector2.zero; sc = Vector2.one;
            var m = L(c.J, "materials")[matIx] as Dictionary<string, object>;
            var tex = D(D(m, "pbrMetallicRoughness"), "baseColorTexture");
            var tt = D(D(tex, "extensions"), "KHR_texture_transform");
            if (tt == null) return;
            var o = L(tt, "offset"); if (o.Count == 2) off = new Vector2(Fl(o[0]), Fl(o[1]));
            var s = L(tt, "scale"); if (s.Count == 2) sc = new Vector2(Fl(s[0]), Fl(s[1]));
        }

        private static Material Mat(Ctx c, int ix)
        {
            if (c.Mats.TryGetValue(ix, out var cached)) return cached;
            var mat = new Material(Lit);
            c.Model.Materials.Add(mat);
            c.Mats[ix] = mat;
            if (ix < 0) return mat;
            var m = L(c.J, "materials")[ix] as Dictionary<string, object>;
            var pbr = D(m, "pbrMetallicRoughness");
            var bc = L(pbr, "baseColorFactor");
            var col = bc.Count == 4 ? new Color(Fl(bc[0]), Fl(bc[1]), Fl(bc[2]), Fl(bc[3])) : Color.white;
            // glTF renkleri doğrusal; gösterim sRGB doku gibi olsun diye gama uygulanır (shader gama-uzayı)
            mat.color = new Color(Mathf.LinearToGammaSpace(col.r), Mathf.LinearToGammaSpace(col.g), Mathf.LinearToGammaSpace(col.b), col.a);
            var bt = D(pbr, "baseColorTexture");
            if (bt != null && bt.TryGetValue("index", out var ti)) mat.mainTexture = Tex(c, Convert.ToInt32(ti));
            float metal = pbr != null && pbr.TryGetValue("metallicFactor", out var mf) ? Fl(mf) : 1f;
            float rough = pbr != null && pbr.TryGetValue("roughnessFactor", out var rf) ? Fl(rf) : 1f;
            mat.SetFloat("_Gloss", Mathf.Clamp01((1f - rough) * (0.4f + metal * 0.6f)));
            var ef = L(m, "emissiveFactor");
            if (ef.Count == 3)
            {
                float k = 1f;
                var es = D(D(m, "extensions"), "KHR_materials_emissive_strength");
                if (es != null && es.TryGetValue("emissiveStrength", out var ev)) k = Fl(ev);
                mat.SetColor("_Emission", new Color(Fl(ef[0]), Fl(ef[1]), Fl(ef[2])) * Mathf.Min(1.5f, k * 0.5f));
            }
            bool blend = m.TryGetValue("alphaMode", out var am) && (am as string) == "BLEND";
            if (blend || col.a < 0.99f)
            {
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = 3000;
            }
            return mat;
        }

        private static Texture2D Tex(Ctx c, int ix)
        {
            if (c.Texs.TryGetValue(ix, out var t)) return t;
            var tex = L(c.J, "textures")[ix] as Dictionary<string, object>;
            int src = Convert.ToInt32(tex["source"]);
            var img = L(c.J, "images")[src] as Dictionary<string, object>;
            var bv = L(c.J, "bufferViews")[Convert.ToInt32(img["bufferView"])] as Dictionary<string, object>;
            int off = c.Bin + (bv.TryGetValue("byteOffset", out var bo) ? Convert.ToInt32(bo) : 0);
            int len = Convert.ToInt32(bv["byteLength"]);
            var bytes = new byte[len];
            Buffer.BlockCopy(c.Glb, off, bytes, 0, len);
            var t2 = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            t2.LoadImage(bytes, true);
            t2.wrapMode = TextureWrapMode.Repeat;
            t2.anisoLevel = 2;
            c.Model.Textures.Add(t2);
            c.Texs[ix] = t2;
            return t2;
        }

        private static float[] Floats(Ctx c, int accIx, out int count) => Floats(c, accIx, out count, out _);

        private static float[] Floats(Ctx c, int accIx, out int count, out int comps)
        {
            var a = L(c.J, "accessors")[accIx] as Dictionary<string, object>;
            count = Convert.ToInt32(a["count"]);
            string type = a["type"] as string;
            comps = type == "SCALAR" ? 1 : type == "VEC2" ? 2 : type == "VEC3" ? 3 : 4;
            int ct = Convert.ToInt32(a["componentType"]);
            bool norm = a.TryGetValue("normalized", out var nz) && nz is bool nb && nb;
            var bv = L(c.J, "bufferViews")[Convert.ToInt32(a["bufferView"])] as Dictionary<string, object>;
            int start = c.Bin + (bv.TryGetValue("byteOffset", out var bo) ? Convert.ToInt32(bo) : 0) + (a.TryGetValue("byteOffset", out var ao) ? Convert.ToInt32(ao) : 0);
            int csize = ct == 5126 || ct == 5125 ? 4 : ct == 5123 || ct == 5122 ? 2 : 1;
            int stride = bv.TryGetValue("byteStride", out var bs) ? Convert.ToInt32(bs) : comps * csize;
            var res = new float[count * comps];
            for (int i = 0; i < count; i++)
                for (int k = 0; k < comps; k++)
                {
                    int p = start + i * stride + k * csize;
                    float v;
                    switch (ct)
                    {
                        case 5126: v = BitConverter.ToSingle(c.Glb, p); break;
                        case 5123: v = BitConverter.ToUInt16(c.Glb, p); if (norm || type != "SCALAR") v /= 65535f; break;
                        case 5121: v = c.Glb[p]; if (norm || type != "SCALAR") v /= 255f; break;
                        case 5122: v = BitConverter.ToInt16(c.Glb, p) / 32767f; break;
                        default: v = BitConverter.ToUInt32(c.Glb, p); break;
                    }
                    res[i * comps + k] = v;
                }
            return res;
        }

        private static int[] Ints(Ctx c, int accIx)
        {
            var a = L(c.J, "accessors")[accIx] as Dictionary<string, object>;
            int count = Convert.ToInt32(a["count"]);
            int ct = Convert.ToInt32(a["componentType"]);
            var bv = L(c.J, "bufferViews")[Convert.ToInt32(a["bufferView"])] as Dictionary<string, object>;
            int start = c.Bin + (bv.TryGetValue("byteOffset", out var bo) ? Convert.ToInt32(bo) : 0) + (a.TryGetValue("byteOffset", out var ao) ? Convert.ToInt32(ao) : 0);
            var res = new int[count];
            for (int i = 0; i < count; i++)
                res[i] = ct == 5125 ? (int)BitConverter.ToUInt32(c.Glb, start + i * 4) : ct == 5123 ? BitConverter.ToUInt16(c.Glb, start + i * 2) : c.Glb[start + i];
            return res;
        }
    }
}
