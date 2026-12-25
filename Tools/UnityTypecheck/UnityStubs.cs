// Unity API'sinin oyunda kullanılan alt kümesi için sahte (stub) tanımlar.
// Amaç: Unity Editor olmadan CI'da Kilim.Game kodunu tip kontrolünden geçirmek. Çalışma zamanı davranışı yoktur.
#pragma warning disable CS0067, CS0649, CS0414, CS1998
using System;
using System.Collections;

namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static void Destroy(Object o) { }
        public static void DontDestroyOnLoad(Object o) { }
        public static T FindObjectOfType<T>() where T : Object => null;
        public static implicit operator bool(Object o) => o != null;
    }
    public class Component : Object
    {
        public GameObject gameObject => null;
        public Transform transform => null;
        public T GetComponent<T>() => default;
        public T GetComponentInChildren<T>() => default;
        public T GetComponentInParent<T>() => default;
        public T[] GetComponentsInChildren<T>() => null;
    }
    public class Behaviour : Component { public bool enabled; }
    public sealed class CanvasGroup : Behaviour { public float alpha = 1; public bool interactable, blocksRaycasts; }
    public struct Quaternion { public Quaternion(float x, float y, float z, float w) { } public static Quaternion LookRotation(Vector3 f) => default; public static Quaternion Euler(float x, float y, float z) => default; public static Quaternion identity => default; }
    public static class Random { public static float Range(float a, float b) => a; public static int Range(int a, int b) => a; public static float value => 0; }
    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator r) => null;
    }
    public sealed class Coroutine { }
    public class YieldInstruction { }
    public static class AudioSettings { public static double dspTime => 0; }
    public sealed class WaitForEndOfFrame : YieldInstruction { }
    public sealed class WaitForSecondsRealtime : CustomYieldInstruction { public WaitForSecondsRealtime(float s) { } public override bool keepWaiting => false; }
    public abstract class CustomYieldInstruction : IEnumerator
    {
        public abstract bool keepWaiting { get; }
        public object Current => null; public bool MoveNext() => keepWaiting; public void Reset() { }
    }
    public sealed class GameObject : Object
    { public bool activeInHierarchy => true; public int layer;
        public GameObject(string name, params Type[] components) { }
        public Transform transform => null;
        public T AddComponent<T>() where T : Component => default;
        public T GetComponent<T>() => default;
        public void SetActive(bool v) { }
    }
    public class Transform : Component, IEnumerable
    {
        public Transform parent => null; public Vector3 position;
        public Vector3 TransformPoint(Vector3 p) => p; public Vector3 InverseTransformPoint(Vector3 p) => p;
        public int childCount => 0;
        public Transform Find(string n) => null;
        public Vector3 localScale; public Vector3 localPosition; public Vector3 localEulerAngles;
        public Quaternion localRotation, rotation; public Vector3 forward => default; public void LookAt(Vector3 p) { }
        public Transform GetChild(int i) => null;
        public void SetParent(Transform p, bool worldPositionStays) { }
        public void SetAsFirstSibling() { }
        public void SetAsLastSibling() { }
        public void SetSiblingIndex(int i) { }
        public int GetSiblingIndex() => 0;
        public IEnumerator GetEnumerator() => null;
    }
    public sealed class RectTransform : Transform
    { public void GetWorldCorners(Vector3[] c) { }
        public Vector2 anchorMin, anchorMax, offsetMin, offsetMax, sizeDelta, anchoredPosition, pivot;
        public Rect rect => default;
    }
    public struct Rect
    {
        public Rect(float x, float y, float w, float h) { xMin = x; yMin = y; xMax = x + w; yMax = y + h; }
        public float xMin, yMin, xMax, yMax; public Vector2 center => default;
        public Vector2 size => default; public float width => xMax - xMin; public float height => yMax - yMin;
        public static bool operator ==(Rect a, Rect b) => true;
        public static bool operator !=(Rect a, Rect b) => false;
        public override bool Equals(object o) => true;
        public override int GetHashCode() => 0;
    }
    public struct Vector2
    { public static Vector2 operator /(Vector2 a, float d) => a;
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 operator -(Vector2 a) => a;
        public static bool operator ==(Vector2 a, Vector2 b) => true; public static bool operator !=(Vector2 a, Vector2 b) => false;
        public override bool Equals(object o) => false; public override int GetHashCode() => 0;
        public static implicit operator Vector3(Vector2 v) => default; public static implicit operator Vector2(Vector3 v) => default;
        public static Vector2 zero => default; public static Vector2 one => default;
        public static Vector2 operator +(Vector2 a, Vector2 b) => default;
        public static Vector2 operator *(Vector2 a, float b) => default;
        public static Vector2 operator -(Vector2 a, Vector2 b) => default;
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => default;
        public static Vector2 LerpUnclamped(Vector2 a, Vector2 b, float t) => default;
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => default;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a;
        public static Vector3 one => default; public static Vector3 up => default;
        public static Vector3 operator +(Vector3 a, Vector3 b) => a; public static Vector3 operator -(Vector3 a, Vector3 b) => a;
        public static Vector3 operator *(float f, Vector3 a) => a; public static Vector3 operator *(Vector3 a, float f) => a;
        public float sqrMagnitude => 0; public Vector3 normalized => this;
    }
    public struct Color32 { public Color32(byte r, byte g, byte b, byte a) { } public static implicit operator Color32(Color c) => default; }
    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; } public static Color operator *(Color c, float f) => c;
        public static bool operator ==(Color a, Color b) => true; public static bool operator !=(Color a, Color b) => false;
        public override bool Equals(object o) => false; public override int GetHashCode() => 0;
        public static Color white => default; public static Color black => default; public static Color clear => default;
        public static Color Lerp(Color a, Color b, float t) => default;
    }
    public static class ColorUtility { public static bool TryParseHtmlString(string s, out Color c) { c = default; return true; } }
    public static class Mathf
    {
        public static float LinearToGammaSpace(float v) => v;
        public const float Deg2Rad = 0.0174533f; public static float MoveTowards(float a, float b, float d) => b;
        public static float PerlinNoise(float x, float y) => 0; public static float Exp(float x) => 0; public static int CeilToInt(float f) => 0;
        public static float Clamp01(float v) => v; public static float Min(float a, float b) => a; public static int Min(int a, int b) => a;
        public static float Max(float a, float b) => a; public static int Max(int a, int b) => a; public static int RoundToInt(float f) => 0;
        public static float Clamp(float v, float a, float b) => v;
        public static int Clamp(int v, int a, int b) => v;
        public const float PI = 3.14159265f;
        public static float Sin(float f) => 0; public static float Cos(float f) => 0; public static float Pow(float a, float b) => 0;
        public static float Abs(float f) => f; public static float Lerp(float a, float b, float t) => a; public static float LerpUnclamped(float a, float b, float t) => a; public static float InverseLerp(float a, float b, float v) => 0;
    }
    public static class Debug
    {
        public static bool isDebugBuild => false;
        public static void Log(object o) { } public static void LogWarning(object o) { } public static void LogError(object o) { } public static void LogException(System.Exception e) { }
    }
    public enum SystemLanguage { Turkish, English, Unknown }
    public struct Vector4 { public Vector4(float x, float y, float z, float w) { } public static implicit operator Vector4(Vector2 v) => default; }
    public enum TextureWrapMode { Repeat, Clamp, Mirror, MirrorOnce }
    public class Texture : Object { public int width => 0; public int height => 0; public TextureWrapMode wrapMode { get; set; } }
    public enum TextureFormat { RGBA32, ARGB32, RGB24 }
    public sealed class Texture2D : Texture { public int anisoLevel; public Texture2D(int w, int h, TextureFormat f, bool mip) { } public Texture2D() { } public Texture2D(int w, int h) { } public void ReadPixels(Rect r, int x, int y, bool m) { } public void Apply(bool m) { } public void Apply() { } public static Texture2D blackTexture => null; public static Texture2D whiteTexture => null; }
    public static class ImageConversion { public static byte[] EncodeToJPG(this Texture2D t, int q) => null; public static byte[] EncodeToPNG(this Texture2D t) => null; public static bool LoadImage(this Texture2D t, byte[] data) => true; public static bool LoadImage(this Texture2D t, byte[] data, bool markNonReadable) => true; }
    public enum SpriteMeshType { FullRect, Tight }
    public sealed class Sprite : Object
    {
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu, uint extrude, SpriteMeshType m, Vector4 border) => null;
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot) => null;
    }
    public sealed class AudioClip : Object { public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream) => null; public bool SetData(float[] data, int offset) => true; public float length => 0f; }
    public sealed class AudioSource : Behaviour
    { public void PlayScheduled(double t) { }
        public bool playOnAwake, loop; public float volume; public AudioClip clip; public bool isPlaying => false;
        public void Play() { } public void Stop() { } public void PlayOneShot(AudioClip c, float v) { }
    }
    public enum RuntimePlatform { IPhonePlayer, Android, WindowsEditor, OSXEditor }
    public static class Time { public static float realtimeSinceStartup => 0; public static float unscaledTime => 0; public static float unscaledDeltaTime => 0; public static int frameCount => 0; public static int captureFramerate; }
    public static class PlayerPrefs
    {
        public static string GetString(string k, string d) => d; public static void SetString(string k, string v) { }
        public static int GetInt(string k, int d) => d; public static void SetInt(string k, int v) { }
        public static void DeleteKey(string k) { } public static void Save() { }
    }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public static class Application
    { public static bool isBatchMode => false; public static void Quit() { } public delegate void LogCallback(string condition, string stackTrace, LogType type); public static event LogCallback logMessageReceived;
        public static RuntimePlatform platform => RuntimePlatform.Android;
        public static SystemLanguage systemLanguage => SystemLanguage.Turkish; public static bool isEditor => true; public static bool isFocused => true;
        public static string persistentDataPath => ""; public static string temporaryCachePath => ""; public static string identifier => ""; public static string version => "";
        public static int targetFrameRate; public static void OpenURL(string u) { }
    }
    public static class Screen
    {
        public static int width => 0; public static int height => 0; public static Rect safeArea => default; public static int sleepTimeout;
    }
    public static class SleepTimeout { public const int NeverSleep = -1; }
    public static class Handheld { public static void Vibrate() { } }
    public static class Input { public static bool GetKeyDown(KeyCode k) => false; }
    public enum KeyCode { Escape }
    public class TextAsset : Object { public string text => ""; }
    public class Font : Object { public int fontSize => 16; public int lineHeight => 24; }
    // KILIM_QA tip kontrolü için (dotnet build -p:DefineConstants="KILIM_QA;UNITY_ANDROID")
    public class AndroidJavaObject : System.IDisposable
    {
        public AndroidJavaObject() { }
        public AndroidJavaObject(string className, params object[] args) { }
        public T CallStatic<T>(string method, params object[] args) => default;
        public void CallStatic(string method, params object[] args) { }
        public T Call<T>(string method, params object[] args) => default;
        public void Call(string method, params object[] args) { }
        public T GetStatic<T>(string field) => default;
        public void Dispose() { }
    }
    public class AndroidJavaClass : AndroidJavaObject { public AndroidJavaClass(string name) : base() { } }
    public class AndroidJavaProxy { public AndroidJavaProxy(string javaInterface) { } }
    public static class Resources
    {
        public static T Load<T>(string path) where T : Object => null;
        public static T GetBuiltinResource<T>(string path) where T : Object => null;
    }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public sealed class Canvas : Behaviour { public RenderMode renderMode; public int sortingOrder; public Camera worldCamera; public float planeDistance; public static void ForceUpdateCanvases() { } }
    public enum CameraClearFlags { Skybox, SolidColor, Depth, Nothing }
    public sealed class Camera : Behaviour
    {
        public bool orthographic, allowHDR, allowMSAA; public CameraClearFlags clearFlags; public Color backgroundColor;
        public float nearClipPlane, farClipPlane, depth, fieldOfView; public int cullingMask; public RenderTexture targetTexture; public static Camera[] allCameras => null; public static Camera main => null;
    }
    [Flags] public enum HideFlags { None = 0, DontSave = 52 }
    public sealed class Shader : Object { public bool isSupported => true; public static int PropertyToID(string n) => 0; public static Shader Find(string n) => null; }
    public class Material : Object
    {
        public Material(Shader s) { } public HideFlags hideFlags;
        public void SetFloat(int id, float v) { } public void SetFloat(string n, float v) { } public void SetColor(string n, Color c) { } public void SetVector(int id, Vector4 v) { } public void SetColor(int id, Color c) { }
        public void SetTexture(int id, Texture t) { } public Texture mainTexture; public Color color; public int renderQueue;
    }
    public enum RenderTextureFormat { ARGB32, DefaultHDR, Default }
    public sealed class Mesh : Object { public Vector3[] vertices; public Vector2[] uv; public int[] triangles; public void RecalculateBounds() { }
        public string name; public UnityEngine.Rendering.IndexFormat indexFormat; public int subMeshCount;
        public void SetVertices(System.Collections.Generic.List<Vector3> v) { } public void SetNormals(System.Collections.Generic.List<Vector3> v) { }
        public void SetUVs(int ch, System.Collections.Generic.List<Vector2> v) { } public void SetColors(System.Collections.Generic.List<Color32> v) { }
        public void SetTriangles(int[] t, int sub, bool calc) { } }
    public sealed class MeshFilter : Component { public Mesh mesh; public Mesh sharedMesh; }
    public sealed class MeshRenderer : Component { public Material material; public Material[] sharedMaterials; }
    public sealed class RenderTexture : Texture
    {
        public RenderTextureFormat format => default; public RenderTexture(int w, int h, int d, RenderTextureFormat f) { } public int antiAliasing; public void Release() { }
        public static RenderTexture GetTemporary(int w, int h, int d, RenderTextureFormat f) => null; public static void ReleaseTemporary(RenderTexture t) { }
    }
    public static class Graphics { public static void Blit(Texture s, RenderTexture d) { } public static void Blit(Texture s, RenderTexture d, Material m, int pass) { } }
    public static class SystemInfo
    {
        public static int systemMemorySize => 4000; public static int graphicsShaderLevel => 45;
        public static bool SupportsRenderTextureFormat(RenderTextureFormat f) => true;
    }
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute { public RequireComponent(System.Type t) { } }
    public static class RectTransformUtility
    { public static Vector2 WorldToScreenPoint(Camera c, Vector3 p) => default;
        public static bool ScreenPointToLocalPointInRectangle(RectTransform r, Vector2 p, Camera c, out Vector2 local) { local = default; return true; }
    }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }
    public sealed class RectOffset { public RectOffset(int l, int r, int t, int b) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
}

namespace UnityEngine.Networking
{
    public class DownloadHandler : IDisposable { public string text => ""; public byte[] data => null; public void Dispose() { } }
    public sealed class DownloadHandlerBuffer : DownloadHandler { }
    public class UploadHandler : IDisposable { public void Dispose() { } }
    public sealed class UploadHandlerRaw : UploadHandler { public UploadHandlerRaw(byte[] b) { } }
    public sealed class UnityWebRequestAsyncOperation : UnityEngine.CustomYieldInstruction { public override bool keepWaiting => false; }
    public sealed class UnityWebRequest : IDisposable
    { public static UnityWebRequest Get(string url) => null;
        public enum Result { InProgress, Success, ConnectionError, ProtocolError, DataProcessingError }
        public UnityWebRequest(string url, string method) { }
        public DownloadHandler downloadHandler; public UploadHandler uploadHandler; public int timeout;
        public Result result => Result.Success; public long responseCode => 200; public string error => "";
        public void SetRequestHeader(string k, string v) { }
        public UnityWebRequestAsyncOperation SendWebRequest() => null;
        public void Dispose() { }
    }
}

namespace UnityEngine
{
    public sealed class TouchScreenKeyboard { public static Rect area => default; public static bool visible => false; }
    public enum TouchScreenKeyboardType { Default, ASCIICapable, NumbersAndPunctuation, URL, NumberPad, PhonePad, NamePhonePad, EmailAddress }
}

namespace UnityEngine.Events
{
    public sealed class UnityEvent { public void AddListener(Action a) { } public void RemoveAllListeners() { } }
    public class UnityEvent<T> { public void AddListener(Action<T> a) { } public void RemoveAllListeners() { } }
}

namespace UnityEngine.EventSystems
{
    public class UIBehaviour : MonoBehaviour { }
    public sealed class EventSystem : UIBehaviour { }
    public sealed class StandaloneInputModule : UIBehaviour { }
    public class BaseEventData { }
    public sealed class PointerEventData : BaseEventData { public Vector2 position, delta, pressPosition; public int pointerId; public Camera pressEventCamera; }
    public interface IPointerClickHandler { void OnPointerClick(PointerEventData e); }
    public interface IBeginDragHandler { void OnBeginDrag(PointerEventData e); }
    public interface IDragHandler { void OnDrag(PointerEventData e); }
    public interface IEndDragHandler { void OnEndDrag(PointerEventData e); }
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData e); }
    public interface IPointerUpHandler { void OnPointerUp(PointerEventData e); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData e); }
}

namespace UnityEngine.UI
{
    using UnityEngine.EventSystems;
    public abstract class Graphic : UIBehaviour
    {
        public Color color; public bool raycastTarget; public RectTransform rectTransform => null; public Material material;
        public virtual Texture mainTexture => null; protected static Texture2D s_WhiteTexture => null;
        public void SetVerticesDirty() { } protected virtual void OnPopulateMesh(VertexHelper vh) { }
    }
    public abstract class MaskableGraphic : Graphic { }
    public sealed class RawImage : MaskableGraphic { public Texture texture; public Rect uvRect; }
    public sealed class AspectRatioFitter : UIBehaviour
    {
        public enum AspectMode { None, WidthControlsHeight, HeightControlsWidth, FitInParent, EnvelopeParent }
        public AspectMode aspectMode; public float aspectRatio;
    }
    public struct UIVertex { public Vector3 position; public Color32 color; public Vector4 uv0; public static UIVertex simpleVert => default; }
    public sealed class VertexHelper
    {
        public int currentVertCount => 0; public void Clear() { } public void AddVert(UIVertex v) { } public void AddTriangle(int a, int b, int c) { }
    }
    public sealed class Image : MaskableGraphic
    {
        public enum Type { Simple, Sliced, Tiled, Filled }
        public enum FillMethod { Horizontal, Vertical, Radial90, Radial180, Radial360 }
        public enum OriginVertical { Bottom, Top }
        public Sprite sprite; public Type type; public float pixelsPerUnitMultiplier; public bool preserveAspect;
        public FillMethod fillMethod; public int fillOrigin; public float fillAmount;
    }
    public sealed class Text : MaskableGraphic
    { public float preferredWidth => 0; public float preferredHeight => 0;
        public string text; public Font font; public int fontSize; public TextAnchor alignment; public FontStyle fontStyle;
        public HorizontalWrapMode horizontalOverflow; public VerticalWrapMode verticalOverflow; public float lineSpacing;
        public bool resizeTextForBestFit; public int resizeTextMinSize, resizeTextMaxSize;
        public TextGenerator cachedTextGenerator; public float pixelsPerUnit; public bool supportRichText;
    }
    public struct UICharInfo { public Vector2 cursorPos; public float charWidth; }
    public struct UILineInfo { public int startCharIdx; public int height; public float topY; }
    public class TextGenerator
    {
        public int characterCount; public int fontSizeUsedForBestFit;
        public System.Collections.Generic.IList<UICharInfo> characters; public System.Collections.Generic.IList<UILineInfo> lines;
    }
    public struct ColorBlock { public Color normalColor, highlightedColor, pressedColor, selectedColor, disabledColor; public float fadeDuration, colorMultiplier; }
    public class Selectable : UIBehaviour { public bool interactable; public Graphic targetGraphic; public ColorBlock colors; }
    public static class LayoutRebuilder { public static void ForceRebuildLayoutImmediate(UnityEngine.RectTransform r) { } }
    public sealed class Button : Selectable { public UnityEngine.Events.UnityEvent onClick = new UnityEngine.Events.UnityEvent(); }
    public sealed class InputField : Selectable
    {
        public enum LineType { SingleLine, MultiLineSubmit, MultiLineNewline }
        public enum ContentType { Standard, Autocorrected, IntegerNumber, DecimalNumber, Alphanumeric, Name, EmailAddress, Password, Pin, Custom }
        public sealed class StringEvent : UnityEngine.Events.UnityEvent<string> { }
        public Text textComponent; public Graphic placeholder; public string text; public int characterLimit; public LineType lineType; public ContentType contentType;
        public bool shouldHideMobileInput; public bool isFocused => false; public UnityEngine.TouchScreenKeyboardType keyboardType;
        public StringEvent onValueChanged = new StringEvent(); public StringEvent onEndEdit = new StringEvent();
        public void ActivateInputField() { } public void DeactivateInputField() { }
    }
    public sealed class CanvasScaler : UIBehaviour
    {
        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize }
        public ScaleMode uiScaleMode; public Vector2 referenceResolution; public float matchWidthOrHeight;
    }
    public sealed class GraphicRaycaster : UIBehaviour { }
    public abstract class LayoutGroup : UIBehaviour { public RectOffset padding; public TextAnchor childAlignment; }
    public abstract class HorizontalOrVerticalLayoutGroup : LayoutGroup
    {
        public float spacing; public bool childControlWidth, childControlHeight, childForceExpandWidth, childForceExpandHeight, reverseArrangement;
    }
    public sealed class VerticalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public sealed class HorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public sealed class LayoutElement : UIBehaviour { public float preferredWidth, preferredHeight, flexibleWidth, flexibleHeight, minWidth, minHeight; public bool ignoreLayout; }
    public sealed class ContentSizeFitter : UIBehaviour
    {
        public enum FitMode { Unconstrained, MinSize, PreferredSize }
        public FitMode verticalFit, horizontalFit;
    }
    public sealed class RectMask2D : UIBehaviour { }
    public sealed class ScrollRect : UIBehaviour
    {
        public enum MovementType { Unrestricted, Elastic, Clamped }
        public bool horizontal, vertical, inertia; public float decelerationRate, elasticity, scrollSensitivity; public ScrollRectEvent onValueChanged = new ScrollRectEvent();
        public sealed class ScrollRectEvent { public void AddListener(System.Action<Vector2> a) { } } public MovementType movementType; public RectTransform content, viewport;
        public float verticalNormalizedPosition, horizontalNormalizedPosition;
        public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e) { } public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { } public void OnEndDrag(UnityEngine.EventSystems.PointerEventData e) { }
    }
    public abstract class BaseMeshEffect : UIBehaviour { }
    public class Shadow : BaseMeshEffect { public bool useGraphicAlpha { get; set; } public Color effectColor; public Vector2 effectDistance; }
    public sealed class Outline : Shadow { }
}
namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } public enum BlendMode { Zero, One, SrcAlpha = 5, OneMinusSrcAlpha = 10 } }

namespace UnityEngine.iOS
{
    public static class Device { public static void RequestStoreReview() { } }
}
