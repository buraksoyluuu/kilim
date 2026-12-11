using System;
using System.Collections.Generic;
using Kilim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kilim.Game
{
    /// <summary>
    /// 3B oda gezintisi (ev 3. aşama). İzometrik oda çizimi Tools/room3d.py ile düzleştirilir: zemin + iki duvar dokusu,
    /// duvara asılı eşyalar duvar düzleminde, yerdekiler kameraya dönen "billboard", lamba tavandan sarkar.
    /// Sahne ayrı bir katmanda (30), uzakta kurulur; kendi kamerası bir RenderTexture'a çizer, RawImage'da gösterilir.
    /// Parmakla sağa-sola sürükleyince oda gerçekten döner (±40°), yukarı-aşağı eğim değişir, iki parmakla yakınlaşır.
    /// </summary>
    public sealed class Room3D : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public const int Layer = 30;
        private static readonly Vector3 Origin = new Vector3(0, -10000, 0);
        private static Shader _shader;

        private GameObject _world;
        private Camera _cam;
        private RenderTexture _rt;
        private readonly List<Transform> _billboards = new List<Transform>();
        private readonly List<Material> _mats = new List<Material>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private float _floor = 4f, _wallH = 2.2f;
        private float _yaw, _yawT, _pitch = 32f, _pitchT = 32f, _dist = 9.5f, _distT = 9.5f;
        private bool _dragging;
        private RawImage _img;

        /// <summary>Oda için 3B veri var mı: gerçek model (meta.json → glb) ya da eski görsel maketi (room3d).</summary>
        public static bool Has(string key) => Glb(key) != null || Data3D(key) != null;

        /// <summary>Gerçek 3B model bilgisi (meta.json → glb: {bytes, sha256}); model sunucudadır, açılınca iner.</summary>
        public static Dictionary<string, object> Glb(string key)
        {
            var ta = Resources.Load<TextAsset>($"rooms/{key}/meta");
            var text = ta != null ? ta.text : RoomAssets.CachedMeta(key);
            if (text == null) return null;
            return MiniJson.Parse(text) is Dictionary<string, object> root && root.TryGetValue("glb", out var g) ? g as Dictionary<string, object> : null;
        }

        /// <summary>Gerçek model ile kurulum (GLB baytları indirildikten sonra).</summary>
        public static Room3D CreateGlb(RectTransform parent, byte[] glb, Func<string, int> styleOf, bool withBonus)
        {
            var holder = Ui.Rect(parent, "Room3D").Stretch();
            var img = holder.gameObject.AddComponent<RawImage>();
            var v = holder.gameObject.AddComponent<Room3D>();
            v._img = img;
            v.BuildGlb(glb, styleOf, withBonus);
            return v;
        }

        private GlbModel _model;

        private void BuildGlb(byte[] glb, Func<string, int> styleOf, bool withBonus)
        {
            _floor = 4f; _wallH = 2.4f;
            _world = new GameObject("Room3DWorld");
            _world.layer = Layer;
            var holder = new GameObject("model");
            holder.layer = Layer;
            holder.transform.SetParent(_world.transform, false);
            // Blender odası 10×10 birim, duvarlar 6: 0,4 ölçek → eski maketle aynı kamera; 180° → duvarlar x=0 / z=0 düzleminde
            holder.transform.position = Origin;
            holder.transform.rotation = Quaternion.Euler(0, 180f, 0);
            holder.transform.localScale = Vector3.one * 0.4f;
            _model = GlbLoader.Load(glb, Layer, holder.transform);
            foreach (var kv in _model.Nodes)
            {
                string n = kv.Key;
                if (n.StartsWith("T:"))
                {
                    var parts = n.Split(':');
                    int st = parts.Length >= 3 ? styleOf(parts[1]) : -1;
                    int want = parts.Length >= 3 && int.TryParse(parts[2], out var w) ? w : 0;
                    kv.Value.SetActive(st >= 0 && Mathf.Max(0, st) == want);
                }
                else if (n.StartsWith("B:")) kv.Value.SetActive(withBonus);
            }
            SetLayer(holder.transform);
            MakeCamera();
            _pitch = _pitchT = 30f;
        }

        private static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            foreach (Transform c in t) SetLayer(c);
        }

        private static Dictionary<string, object> Data3D(string key)
        {
            var ta = Resources.Load<TextAsset>($"rooms/{key}/meta");
            var text = ta != null ? ta.text : RoomAssets.CachedMeta(key);
            if (text == null) return null;
            return MiniJson.Parse(text) is Dictionary<string, object> root && root.TryGetValue("room3d", out var r) ? r as Dictionary<string, object> : null;
        }

        /// <param name="styleOf">Eşyanın seçili stil indeksi (varyant); bitmemiş eşya için -1 → gösterilmez.</param>
        public static Room3D Create(RectTransform parent, string key, Func<string, int> styleOf, bool withBonus)
        {
            var d = Data3D(key);
            if (d == null) return null;
            var holder = Ui.Rect(parent, "Room3D").Stretch();
            var img = holder.gameObject.AddComponent<RawImage>();
            var v = holder.gameObject.AddComponent<Room3D>();
            v._img = img;
            v.Build(key, d, styleOf, withBonus);
            return v;
        }

        private static Shader Sh => _shader != null ? _shader : (_shader = Resources.Load<Shader>("shaders/KilimRoom3D") ?? Shader.Find("Sprites/Default"));

        private Material Mat(Texture tex, int queue, Color? tint = null)
        {
            var m = new Material(Sh);
            m.mainTexture = tex;
            m.color = tint ?? Color.white;
            m.renderQueue = queue;
            _mats.Add(m);
            return m;
        }

        // Python önizlemesi ile aynı eksenler: u (B→sağ duvar) ve v (B→sol duvar). Unity sol-el olduğundan
        // ayna görüntü olmasın diye dünya X = v, Z = u alınır.
        private Vector3 W(float u, float y, float v) => Origin + new Vector3(v, y, u);

        private GameObject Quad(string name, Texture tex, Vector3 tl, Vector3 tr, Vector3 br, Vector3 bl, int queue, Color? tint = null)
        {
            var go = new GameObject(name);
            go.layer = Layer;
            go.transform.SetParent(_world.transform, false);
            var mesh = new Mesh();
            mesh.vertices = new[] { tl, tr, br, bl };
            mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            go.AddComponent<MeshFilter>().mesh = mesh;
            go.AddComponent<MeshRenderer>().material = Mat(tex, queue, tint);
            return go;
        }

        private static Texture2D Tex(string key, string name)
        {
            var t = RoomView.Tex($"rooms/{key}/3d/{name}");
            if (t != null) t.wrapMode = TextureWrapMode.Clamp;   // kenarlarda karşı taraftan renk sızmasın
            return t;
        }

        private static float F(Dictionary<string, object> d, string k, float def = 0)
        {
            if (d == null || !d.TryGetValue(k, out var o) || o == null) return def;
            try { return Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture); } catch { return def; }
        }

        private void Build(string key, Dictionary<string, object> d, Func<string, int> styleOf, bool withBonus)
        {
            _floor = F(d, "floor", 4f);
            _wallH = F(d, "wallH", 2.2f);
            float Fz = _floor, H = _wallH;
            _world = new GameObject("Room3DWorld");
            _world.layer = Layer;

            // Kabuk: zemin, sol duvar (v ekseni), sağ duvar (u ekseni) + diorama tabanı
            Quad("Floor", Tex(key, "floor"), W(0, 0, 0), W(Fz, 0, 0), W(Fz, 0, Fz), W(0, 0, Fz), 1000);
            Quad("WallL", Tex(key, "wall_l"), W(0, H, 0), W(0, H, Fz), W(0, 0, Fz), W(0, 0, 0), 1001);
            Quad("WallR", Tex(key, "wall_r"), W(0, H, 0), W(Fz, H, 0), W(Fz, 0, 0), W(0, 0, 0), 1001);
            var slab = new Color(0.42f, 0.26f, 0.15f);
            Quad("SlabU", Texture2D.whiteTexture, W(Fz, 0, 0), W(Fz, 0, Fz), W(Fz, -0.22f, Fz), W(Fz, -0.22f, 0), 1002, slab);
            Quad("SlabV", Texture2D.whiteTexture, W(0, 0, Fz), W(Fz, 0, Fz), W(Fz, -0.22f, Fz), W(0, -0.22f, Fz), 1002, slab * 0.85f);

            void Items(Dictionary<string, object> items, bool bonus)
            {
                if (items == null) return;
                foreach (var kv in items)
                {
                    if (!(kv.Value is Dictionary<string, object> o)) continue;
                    int style = bonus ? 0 : styleOf(kv.Key);
                    if (style < 0) continue;
                    var texs = o.TryGetValue("tex", out var tl) ? tl as List<object> : null;
                    if (texs == null || texs.Count == 0) continue;
                    var tex = Tex(key, texs[Mathf.Clamp(style, 0, texs.Count - 1)] as string);
                    if (tex == null) continue;
                    string mount = o.TryGetValue("mount", out var mo) ? mo as string : "stand";
                    if (mount == "wall")
                    {
                        bool left = (o.TryGetValue("side", out var sd) ? sd as string : "l") == "l";
                        float s0 = F(o, "s0") * Fz, s1 = F(o, "s1") * Fz, t0 = F(o, "t0") * H, t1 = F(o, "t1") * H, e = 0.015f;
                        if (left) Quad(kv.Key, tex, W(e, t1, s0), W(e, t1, s1), W(e, t0, s1), W(e, t0, s0), 1500);
                        else Quad(kv.Key, tex, W(s0, t1, e), W(s1, t1, e), W(s1, t0, e), W(s0, t0, e), 1500);
                    }
                    else if (mount == "floor")
                    {
                        float u0 = F(o, "u0") * Fz, u1 = F(o, "u1") * Fz, v0 = F(o, "v0") * Fz, v1 = F(o, "v1") * Fz;
                        Quad(kv.Key, tex, W(u0, 0.01f, v0), W(u1, 0.01f, v0), W(u1, 0.01f, v1), W(u0, 0.01f, v1), 1400);
                    }
                    else
                    {
                        float w = F(o, "w", 1), h = F(o, "h", 1);
                        float y0 = mount == "hang" ? F(o, "top", H * 1.2f) - h : 0;
                        var go = Quad(kv.Key, tex, new Vector3(-w / 2, h, 0), new Vector3(w / 2, h, 0), new Vector3(w / 2, 0, 0), new Vector3(-w / 2, 0, 0), 3000);
                        go.transform.position = W(F(o, "u") * Fz, y0, F(o, "v") * Fz);
                        _billboards.Add(go.transform);
                    }
                }
            }
            Items(d.TryGetValue("objects", out var ob) ? ob as Dictionary<string, object> : null, false);
            if (withBonus) Items(d.TryGetValue("bonus", out var bo) ? bo as Dictionary<string, object> : null, true);

            MakeCamera();
            Place();
        }

        private void MakeCamera()
        {
            // Kamera → RenderTexture
            var camGo = new GameObject("Room3DCam");
            camGo.transform.SetParent(_world.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.orthographic = false;
            _cam.fieldOfView = 34f;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 60f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Theme.Bg;
            _cam.cullingMask = 1 << Layer;
            _cam.depth = -5;
            _rt = new RenderTexture(1024, 1024, 16, RenderTextureFormat.ARGB32);
            _rt.antiAliasing = 2;
            _cam.targetTexture = _rt;
            _img.texture = _rt;
            var fit = gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            // UI kamerası bu katmanı görmesin (sahne zaten çok uzakta; çift güvenlik)
            if (App.I != null && App.I.UiCamera != null) App.I.UiCamera.cullingMask &= ~(1 << Layer);
            Place();
        }

        private void Place()
        {
            var c = Origin + new Vector3(_floor / 2, 0.85f, _floor / 2);
            float a = (45f + _yaw) * Mathf.Deg2Rad, p = _pitch * Mathf.Deg2Rad;
            var eye = c + _dist * new Vector3(Mathf.Cos(p) * Mathf.Cos(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Sin(a));
            _cam.transform.position = eye;
            _cam.transform.LookAt(c);
            var f = _cam.transform.forward; f.y = 0;
            if (f.sqrMagnitude > 0.0001f)
            {
                var rot = Quaternion.LookRotation(f.normalized);
                foreach (var b in _billboards) if (b != null) b.rotation = rot;
            }
        }

        private void Update()
        {
            if (_cam == null) return;
            float dt = Tm.Dt;
            if (Tm.Capture && !_dragging)   // QA tanıtım videosu: yavaş, sinematik gezinti (sağa-sola süzülme + hafif yaklaşma)
            {
                float t = Tm.Now;
                _yawT = 36f * Mathf.Sin(t * 0.32f);
                _pitchT = 30f + 7f * Mathf.Sin(t * 0.21f + 1f);
                _distT = 9.2f - 1.6f * Mathf.Clamp01(t / 30f);
            }
            _yaw = Mathf.Lerp(_yaw, _yawT, 1 - Mathf.Exp(-10f * dt));
            _pitch = Mathf.Lerp(_pitch, _pitchT, 1 - Mathf.Exp(-10f * dt));
            _dist = Mathf.Lerp(_dist, _distT, 1 - Mathf.Exp(-10f * dt));
            Place();
        }

        public void OnBeginDrag(PointerEventData e) { _dragging = true; }

        public void OnDrag(PointerEventData e)
        {
            float w = Mathf.Max(300f, ((RectTransform)transform).rect.width);
            _yawT = Mathf.Clamp(_yawT - e.delta.x / w * 90f, -40f, 40f);
            _pitchT = Mathf.Clamp(_pitchT + e.delta.y / w * 50f, 14f, 55f);
        }

        public void OnEndDrag(PointerEventData e) { _dragging = false; }

        /// <summary>Çift dokunuş: yakınlaş/uzaklaş (iki kademe).</summary>
        private float _lastTap;
        public void OnPointerClick(PointerEventData e)
        {
            if (Tm.Now - _lastTap < 0.3f) _distT = _distT > 8f ? 6.6f : 9.5f;
            _lastTap = Tm.Now;
        }

        /// <summary>Düğmelerden: sola/sağa 40° döndür, ortala.</summary>
        public void Turn(float deg) { _yawT = Mathf.Clamp(deg == 0 ? 0 : _yawT + deg, -40f, 40f); if (deg == 0) { _pitchT = 32f; _distT = 9.5f; } }

        private void OnDestroy()
        {
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            foreach (var m in _mats) if (m != null) Destroy(m);
            foreach (var m in _meshes) if (m != null) Destroy(m);
            _model?.Destroy();
            if (_world != null) Destroy(_world);
        }
    }
}

namespace Kilim.Game
{
    using Kilim.Core;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>Tam ekran 3B oda gezintisi: sürükle-döndür, ◀ ▶ ile 40°, ortala, kapat.</summary>
    public static class Room3DModal
    {
        public static void Show(App app, House house, int area)
        {
            string key = house.AreaArt[Mathf.Clamp(area, 0, house.AreaArt.Length - 1)];
            var card = app.Nav.Modal(dimTapCloses: false);
            Ui.Label(card, $"{house.Areas[area]}", 48, Theme.Ink, TextAnchor.MiddleCenter, true);
            Ui.Label(card, "Parmağınla sağa-sola çevir, yukarı-aşağı eğ; çift dokun: yakınlaş.", 28, Theme.Muted);
            var holder = Ui.Rect(card, "View");
            Ui.Size(holder.gameObject, -1, 900);
            bool done = Home.DoneInArea(app.Profile, house, area) >= 4;
            var styles = RoomView.StyleLookup(house, app.Profile, false);
            Room3D v = null;
            var glb = Room3D.Glb(key);
            if (glb != null)
            {
                var wait = Ui.Label(holder, Loc.T("Oda hazırlanıyor…"), 34, Theme.Muted);
                ((RectTransform)wait.transform).Stretch();
                Room3DFiles.Get(app, key, Data.Str(glb, "sha256", ""), bytes =>
                {
                    if (holder == null) return;
                    if (bytes == null) { wait.text = Loc.T("Oda indirilemedi. İnternet bağlantını kontrol et."); return; }
                    try
                    {
                        UnityEngine.Object.Destroy(wait.gameObject);
                        v = Room3D.CreateGlb(holder, bytes, styles, done);
                        app.Analytics.Track("room3d_open", ("room", key), ("kind", "glb"));
                    }
                    catch (System.Exception e) { Debug.LogWarning("[Kilim][3B] " + e.Message); wait.text = Loc.T("Oda açılamadı."); }
                });
            }
            else
            {
                v = Room3D.Create(holder, key, styles, done);
                if (v == null) { app.Nav.Close(card); return; }
            }
            if (glb == null) app.Analytics.Track("room3d_open", ("room", key));
            var row = Ui.HStack(card, 14, 0, TextAnchor.MiddleCenter, 100);
            // Ok karakterleri yazı tipinde olmayabilir (iOS'ta ● gibi kayboluyordu): düz yazı
            Ui.Button(row, "Sola dön", () => v?.Turn(-40f), Theme.Panel, Theme.Ink, 90, 32);
            Ui.Button(row, "Ortala", () => v?.Turn(0f), Theme.Panel, Theme.Ink, 90, 32);
            Ui.Button(row, "Sağa dön", () => v?.Turn(40f), Theme.Panel, Theme.Ink, 90, 32);
            Ui.Button(card, "Kapat", () => app.Nav.Close(card), Theme.Primary, Theme.OnAccent, 100, 36);
        }
    }
}

namespace Kilim.Game
{
    using System;
    using System.Collections;
    using Kilim.Core;
    using UnityEngine;
    using UnityEngine.Networking;

    /// <summary>Oda modelleri (GLB) uygulamaya gömülmez: sunucudan (rooms6/&lt;oda&gt;/3d/room.glb) ilk açılışta iner, sha256 ile
    /// doğrulanır, cihazda saklanır. Uygulama boyutu büyümez; yalnız açılan odanın modeli iner (~2–4 MB).</summary>
    public static class Room3DFiles
    {
        private static string PathOf(string key) => System.IO.Path.Combine(Application.persistentDataPath, "rooms3d", key + ".glb");

        public static void Get(App app, string key, string sha, Action<byte[]> done)
        {
            var path = PathOf(key);
            try
            {
                if (System.IO.File.Exists(path))
                {
                    var b = System.IO.File.ReadAllBytes(path);
                    if (string.IsNullOrEmpty(sha) || Sha(b) == sha) { done(b); return; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Kilim][3B] önbellek: " + e.Message); }
            if (app.Backend == null || string.IsNullOrEmpty(app.Backend.BaseUrl)) { done(null); return; }
            app.StartCoroutine(Download(app.Backend.BaseUrl + "/rooms6/" + key + "/3d/room.glb", path, sha, done));
        }

        private static IEnumerator Download(string url, string path, string sha, Action<byte[]> done)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 60;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Debug.LogWarning("[Kilim][3B] indirme: " + req.error); done(null); yield break; }
                var b = req.downloadHandler.data;
                if (!string.IsNullOrEmpty(sha) && Sha(b) != sha) { Debug.LogWarning("[Kilim][3B] sha uyuşmadı"); done(null); yield break; }
                try
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    System.IO.File.WriteAllBytes(path, b);
                }
                catch (Exception e) { Debug.LogWarning("[Kilim][3B] yazma: " + e.Message); }
                done(b);
            }
        }

        private static string Sha(byte[] b)
        {
            using (var h = System.Security.Cryptography.SHA256.Create())
            {
                var d = h.ComputeHash(b);
                var sb = new System.Text.StringBuilder(d.Length * 2);
                foreach (var x in d) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
