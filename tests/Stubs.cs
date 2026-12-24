// Minimal stand-ins for the KSP / Unity / BDArmory APIs used by the mod, for compile + geometry testing only.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0, 0); } }
        public float magnitude { get { return (float)Math.Sqrt(x * x + y * y); } }
        public float sqrMagnitude { get { return x * x + y * y; } }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
        public static Vector2 operator *(Vector2 a, float f) { return new Vector2(a.x * f, a.y * f); }
        public static Vector2 operator /(Vector2 a, float f) { return new Vector2(a.x / f, a.y / f); }
        public static Vector2 operator *(float f, Vector2 a) { return new Vector2(a.x * f, a.y * f); }
        public static float Dot(Vector2 a, Vector2 b) { return a.x * b.x + a.y * b.y; }
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero { get { return new Vector3(0, 0, 0); } }
        public static Vector3 one { get { return new Vector3(1, 1, 1); } }
        public static Vector3 up { get { return new Vector3(0, 1, 0); } }
        public static Vector3 right { get { return new Vector3(1, 0, 0); } }
        public static Vector3 down { get { return new Vector3(0, -1, 0); } }
        public float magnitude { get { return (float)Math.Sqrt(x * x + y * y + z * z); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public Vector3 normalized { get { float m = magnitude; return new Vector3(x / m, y / m, z / m); } }
        public static Vector3 Min(Vector3 a, Vector3 b) { return new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z)); }
        public static Vector3 Max(Vector3 a, Vector3 b) { return new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z)); }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static bool operator ==(Vector3 a, Vector3 b) { return (a-b).magnitude < 1e-9f; }
        public static bool operator !=(Vector3 a, Vector3 b) { return !(a==b); }
        public override bool Equals(object o) { return o is Vector3 && this==(Vector3)o; }
        public override int GetHashCode() { return 0; }
        public static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static float Distance(Vector3 a, Vector3 b) { return (a-b).magnitude; }
        public static Vector3 operator *(Vector3 a, float f) { return new Vector3(a.x*f,a.y*f,a.z*f); }
        public static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public override string ToString() { return "(" + x + "," + y + "," + z + ")"; }
    }
    public struct Quaternion
    {
        public float x, y, z, w; // all zero behaves as no rotation
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b) { return new Quaternion(); }
        public static Quaternion identity { get { return new Quaternion(0, 0, 0, 1); } }
        public static Quaternion Inverse(Quaternion q) { float m = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w; return new Quaternion(-q.x / m, -q.y / m, -q.z / m, q.w / m); }
        public static Vector3 operator *(Quaternion q, Vector3 v) { Vector3 u = new Vector3(q.x, q.y, q.z), t = Vector3.Cross(u, v) * 2f; return v + t * q.w + Vector3.Cross(u, t); }
        public static Quaternion operator *(Quaternion a, Quaternion b) { return new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z); }
    }
    public struct Color { public float r,g,b; public Color(float r,float g,float b){this.r=r;this.g=g;this.b=b;} public static Color yellow { get { return new Color(); } } }
    public enum KeyCode { LeftShift, RightShift, Escape, LeftAlt, RightAlt, LeftControl, RightControl }
    public static class Input { public static Vector3 mousePosition; public static bool GetMouseButtonDown(int b){return false;} public static bool GetMouseButton(int b){return false;} public static bool GetKey(KeyCode k){return false;} public static bool GetKeyDown(KeyCode k){return false;} }
    public struct Ray { public Vector3 origin, direction; }
    public class Camera : Behaviour { public static Camera main; public Vector3 WorldToScreenPoint(Vector3 v){return v;} public Ray ScreenPointToRay(Vector3 v){return new Ray();} }
    public class Shader : Object { public static Shader Find(string n) { return null; } }
    public enum PrimitiveType { Cube, Sphere, Cylinder }
    public static class Mathf
    {
        public const float PI = (float)Math.PI, Deg2Rad = PI / 180f;
        public static float Cos(float a) { return (float)Math.Cos(a); }
        public static float Sin(float a) { return (float)Math.Sin(a); }
        public static float Abs(float a) { return Math.Abs(a); }
        public static float Sqrt(float a) { return (float)Math.Sqrt(a); }
        public static float Atan2(float y, float x) { return (float)Math.Atan2(y, x); }
        public static float Acos(float x) { return (float)Math.Acos(x); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        public static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }
        public static float Round(float v) { return (float)Math.Round(v); }
        public static int RoundToInt(float v) { return (int)Math.Round(v); }
        public static int CeilToInt(float v) { return (int)Math.Ceiling(v); }
        public static float Repeat(float t, float l) { return t - (float)Math.Floor(t / l) * l; }
        public static bool Approximately(float a, float b) { return Math.Abs(a - b) < 1e-6f; }
    }
    public static class Debug { public static void LogWarning(object o) { Console.WriteLine(o); } public static void Log(object o) { Console.WriteLine(o); } }
    public class Object
    {
        public string name; public int GetInstanceID() { return 1; }
        public static void Destroy(Object o) { }
        public static void DestroyImmediate(Object o) { }
        public static implicit operator bool(Object o) { return !ReferenceEquals(o, null); }
    }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform;
        public T GetComponent<T>() where T : Component { return null; }
        public T[] GetComponentsInChildren<T>(bool inc) where T : Component { return new T[0]; }
    }
    public class Behaviour : Component { public bool enabled = true; public bool isActiveAndEnabled { get { return false; } } }
    public class MonoBehaviour : Behaviour { public Coroutine StartCoroutine(IEnumerator e) { return null; } }
    public class Coroutine { }
    public class Transform : Component
    {
        public Vector3 position, localPosition, localScale; public Quaternion localRotation;
        public Transform Find(string n) { return null; }
        public Quaternion localRotation2;
        public void SetParent(Transform t, bool b) { }
        public Vector3 TransformVector(Vector3 v) { return v; }
        public Vector3 TransformPoint(Vector3 v) { return v; } public Vector3 InverseTransformPoint(Vector3 v) { return v; }
        public Vector3 TransformDirection(Vector3 v) { return v; } public Vector3 InverseTransformVector(Vector3 v) { return v; }
        public Quaternion rotation;
    }
    public class GameObject : Object
    {
        public int layer; public Transform transform = new Transform();
        public GameObject(string n) { name = n; }
        public T GetComponent<T>() where T : Component { return null; }
        public T AddComponent<T>() where T : Component, new() { T t = new T(); t.gameObject = this; return t; }
        public bool activeSelf; public void SetActive(bool b) { activeSelf = b; }
        public static GameObject CreatePrimitive(PrimitiveType t) { return new GameObject("p"); }
        public T[] GetComponentsInChildren<T>(bool inc) where T : Component { return new T[0]; }
    }
    public static class Time { public static float realtimeSinceStartup; }
    public enum MeshTopology { Triangles, Lines }
    public struct Bounds { public Vector3 min, max; public Bounds(Vector3 c, Vector3 s) { min = c - s * 0.5f; max = c + s * 0.5f; } }
    public class Mesh : Object
    {
        public List<Vector3> V, N; public List<int> T; public UnityEngine.Rendering.IndexFormat indexFormat;
        public void SetVertices(List<Vector3> v) { V = v; }
        public void SetNormals(List<Vector3> n) { N = n; }
        public void SetUVs(int c, List<Vector2> u) { }
        public void SetTriangles(List<int> t, int s) { T = t; }
        public void RecalculateBounds() { } public void SetIndices(int[] i, MeshTopology t, int s) { }
        public void RecalculateTangents() { }
    }
    public class Material : Object { public Shader shader; public Material(Shader s) { } public Color color; public bool HasProperty(string n) { return false; } public void SetColor(string n, Color c) { } }
    public class Renderer : Component { public Bounds bounds; public bool enabled; public Material sharedMaterial; }
    public class MeshRenderer : Renderer { }
    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Collider : Component { public bool enabled; }
    public class MeshCollider : Collider { public bool convex; public Mesh sharedMesh; }
}

// ---------------- KSP ----------------
public enum GameScenes { LOADING, EDITOR, FLIGHT }
public static class HighLogic { public static GameScenes LoadedScene; public static bool LoadedSceneIsEditor, LoadedSceneIsFlight; }
[Flags] public enum UI_Scene { None = 0, Flight = 1, Editor = 2, All = 3 }
public class UI_Control : Attribute { public UI_Scene scene; public UI_Scene affectSymCounterparts; }
public class UI_FloatEdit : UI_Control { public float minValue, maxValue, incrementLarge, incrementSmall, incrementSlide; public int sigFigs; public string unit; }
public class UI_FloatRange : UI_Control { public float minValue, maxValue, stepIncrement; }
public class UI_Toggle : UI_Control { public string disabledText, enabledText; }
public class KSPField : Attribute { public bool isPersistant, guiActive, guiActiveEditor; public string guiName, guiUnits, guiFormat; }
public class BaseField { public bool guiActiveEditor; public string guiName; public UI_Control uiControlEditor; }
public class BaseEvent { public bool guiActiveEditor; public string guiName = ""; }
public class BaseEventList { public BaseEvent this[string n] { get { return new BaseEvent(); } } }
public class KSPEvent : Attribute { public bool guiActiveEditor; public string guiName; }
public enum ScreenMessageStyle { UPPER_CENTER }
public static class ScreenMessages { public static void PostScreenMessage(string m, float t, ScreenMessageStyle s) { Console.WriteLine("SCREEN: " + m); } }
public static class MonoUtilities { public static void RefreshContextWindows(Part p) { } public static void RefreshPartContextWindow(Part p) { } }
[Flags] public enum ControlTypes : ulong { EDITOR_PAD_PICK_PLACE = 1, EDITOR_PAD_PICK_COPY = 2 }
public static class InputLockManager { public static ControlTypes SetControlLock(ControlTypes c, string id){return c;} public static void RemoveControlLock(string id){} }
public class BaseFieldList { public BaseField this[string n] { get { return new BaseField(); } } }
public class ConfigNode
{
    public class Value { public string name, value; }
    public string name; public List<Value> values = new List<Value>(); public List<ConfigNode> nodes = new List<ConfigNode>();
    public ConfigNode(string n) { name = n; }
    public void AddValue(string n, string v) { values.Add(new Value { name = n, value = v }); }
    public string GetValue(string n) { Value v = values.Find(x => x.name == n); return v != null ? v.value : null; }
    public string[] GetValues(string n) { return values.FindAll(x => x.name == n).ConvertAll(x => x.value).ToArray(); }
    public bool SetValue(string n, string v) { Value o = values.Find(x => x.name == n); if (o != null) o.value = v; return o != null; }
    public void RemoveValues(string n) { values.RemoveAll(x => x.name == n); }
    public ConfigNode[] GetNodes(string n) { return nodes.FindAll(x => x.name == n).ToArray(); }
    public void RemoveNodes(string n) { nodes.RemoveAll(x => x.name == n); }
    public ConfigNode AddNode(ConfigNode n) { nodes.Add(n); return n; }
}
public static class KSPUtil
{
    static float F(string s) { return float.Parse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture); }
    static string S(float f) { return f.ToString("G9", System.Globalization.CultureInfo.InvariantCulture); }
    public static UnityEngine.Vector3 ParseVector3(string s) { string[] t = s.Split(','); return new UnityEngine.Vector3(F(t[0]), F(t[1]), F(t[2])); }
    public static UnityEngine.Quaternion ParseQuaternion(string s) { string[] t = s.Split(','); return new UnityEngine.Quaternion(F(t[0]), F(t[1]), F(t[2]), F(t[3])); }
    public static string WriteVector(UnityEngine.Vector3 v) { return S(v.x) + "," + S(v.y) + "," + S(v.z); }
    public static string WriteQuaternion(UnityEngine.Quaternion q) { return S(q.x) + "," + S(q.y) + "," + S(q.z) + "," + S(q.w); }
}
public class PartVariant { }
public class ShipConstruct { public List<Part> parts = new List<Part>(); }
public class AttachNode
{
    public Vector3Wrapper dummy;
    public UnityEngine.Vector3 position, originalPosition; public int size; public float breakingForce, breakingTorque; public Part attachedPart;
}
public struct Vector3Wrapper { }
public class Part : UnityEngine.MonoBehaviour
{
    public UnityEngine.GameObject surfaceAttachGO;
    public float breakingForce, breakingTorque; public UnityEngine.Collider collider; public Part parent;
    public List<Part> symmetryCounterparts = new List<Part>();
    public DragCubeList DragCubes = new DragCubeList();
    public T FindModuleImplementing<T>() where T : class { return null; }
    public AttachNode FindAttachNode(string id) { return null; }
}
public class DragCube { }
public class DragCubeList
{
    public List<DragCube> Cubes = new List<DragCube>();
    public void ClearCubes() { } public void ResetCubeWeights() { } public void SetDragWeights() { }
    public void ForceUpdate(bool a, bool b, bool c) { }
}
public class DragCubeSystem { public static DragCubeSystem Instance; public DragCube RenderProceduralDragCube(Part p) { return null; } }
public class EditorLogic { public static EditorLogic fetch; public ShipConstruct ship; public UnityEngine.Camera editorCamera; public static Part SelectedPart; }
public class EventData<A> { public void Add(Action<A> a) { } public void Remove(Action<A> a) { } public void Fire(A a) { } }
public class EventData<A, B> { public void Add(Action<A, B> a) { } public void Remove(Action<A, B> a) { } }
public static class GameEvents
{
    public static EventData<Part, PartVariant> onVariantApplied = new EventData<Part, PartVariant>();
    public static EventData<ShipConstruct> onEditorShipModified = new EventData<ShipConstruct>();
}
public class PartModule : UnityEngine.MonoBehaviour
{
    public enum StartState { None, Editor, Flying }
    public Part part = new Part(); public BaseFieldList Fields = new BaseFieldList(); public BaseEventList Events = new BaseEventList();
    public virtual void OnLoad(ConfigNode n) { } public virtual void OnStart(StartState s) { } public virtual string GetInfo() { return ""; }
}

namespace BDArmory.Damage
{
    public class HitpointTracker : PartModule
    {
        public float Armor = -1f, armorVolume = -1, maxSupportedArmor = -1;
        public void ArmorSetup(BaseField field, object obj) { }
    }
}

namespace UnityEngine.EventSystems { public class EventSystem { public static EventSystem current; public bool IsPointerOverGameObject(){return false;} } }
namespace BDArmoryProcPanels { public class UI_FloatStepLogRange : UI_FloatRange { public bool signed, withZero; } }

namespace BDArmory.Armor { public class BDAdjustableArmor : PartModule { public float Width = 1, Length = 1; public bool isTriangularPanel; } }
namespace BDArmoryProcPanels { public static class OverlayMaterial { public static UnityEngine.Material Make(UnityEngine.Color c) { return null; } } }
public static class GameSettings { public static bool VAB_USE_ANGLE_SNAP = true; }
namespace BDArmoryProcPanels
{
    public interface IVertexEditable { bool VertexEditing { get; set; } Part EditedPart { get; } bool WantsFaceKey { get; } int FaceAt(UnityEngine.Ray r, out float d); void SelectFace(int f, bool add); int PointAt(UnityEngine.Vector2 m, UnityEngine.Camera c, ref float px); void SelectPoint(int v, bool add); void SelectKindChanged(); UnityEngine.Bounds PlateBounds { get; } bool Covers(UnityEngine.Vector3 eye, UnityEngine.Vector3 p); }
    public static class VertexMode
    {
        public static bool CanEdit { get { return false; } } public static bool Wireframe { get { return false; } } public static bool SnapOn { get { return GameSettings.VAB_USE_ANGLE_SNAP; } }
        public static void Register(IVertexEditable p) { } public static void Unregister(IVertexEditable p) { } public static void Toggled(IVertexEditable p) { }
        public static void HandleHovered() { } public static SelectKind Kind; public static void StartCovers(IVertexEditable p, UnityEngine.Vector3 e) { } public static bool Covered(UnityEngine.Vector3 p) { return false; }
        public static UnityEngine.Vector3 ArrowDirection(UnityEngine.Transform t, int a) { return UnityEngine.Vector3.up; } public static UnityEngine.Quaternion ArrowRotation(UnityEngine.Transform t) { return UnityEngine.Quaternion.identity; }
    }
    public class MoveGizmo
    {
        public const int X = 0, Y = 1, Z = 2, Centre = 3, None = -1;
        public MoveGizmo(UnityEngine.Camera c) { }
        public void Show(UnityEngine.Vector3 p, UnityEngine.Quaternion r, UnityEngine.Camera c, bool[] axes) { } public void Hide() { } public void Destroy() { }
        public int Pick(UnityEngine.Vector2 m, UnityEngine.Camera c, float px) { return None; } public void Colour(int hot, bool drag) { }
    }
}
namespace BDArmoryProcPanels { public static class WeldMode { public static bool CursorOver { get { return false; } } } }
namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } }
