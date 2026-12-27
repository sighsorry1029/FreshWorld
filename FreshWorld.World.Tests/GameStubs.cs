// Simulated engine boundaries. The actual native GameWorld and ResetZones implementations are source-linked.
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static readonly Dictionary<string, PluginInfo> PluginInfos = new();
        public sealed class PluginInfo { public object Instance = new PassiveTree.TestPlugin(); }
    }
}
namespace PassiveTree
{
    public sealed class TestPlugin { }
    public static class WorldKeys
    {
        public static bool Synced { get; set; }
        public static readonly List<string> Records = new();
        public static IReadOnlyList<string> Lines() => Records;
    }
}

public readonly record struct Vector2s(short x, short y) { public Vector2s(int x, int y) : this((short)x, (short)y) { } }
public readonly record struct ZDOID(long Id)
{
    public ZDOID(long user, uint id) : this(id) { }
    public static ZDOID None => new(0);
    public long UserID => 1;
    public uint ID => (uint)Id;
}
public static class HashExtensions
{
    public static int GetStableHashCode(this string value)
    {
        unchecked
        {
            var first = 5381; var second = 5381;
            for (var i = 0; i < value.Length; i += 2)
            {
                first = ((first << 5) + first) ^ value[i];
                if (i == value.Length - 1) break;
                second = ((second << 5) + second) ^ value[i + 1];
            }
            return first + second * 1566083941;
        }
    }
}
public static class ZDOExtraData { public enum ConnectionType { SyncTransform = 2, Spawned = 3 } }
public static class ZDOVars { public static readonly int s_creator = "creator".GetStableHashCode(); }
public class ZDO(long id, string prefab, Vector3 position)
{
    public enum ObjectType { Default, Prioritized }
    private int prefabHash = prefab.GetStableHashCode();
    public bool Persistent, Distant;
    public uint DataRevision;
    public ObjectType Type;
    public Quaternion Rotation = Quaternion.identity;
    public Quaternion GetRotation() => Rotation;
    public void SetPrefab(int value) { prefabHash = value; Valid = true; }
    public void SetRotation(Quaternion value) { ZDOMan.instance.OnRotate?.Invoke(this); Rotation = value; }
    public ZDOID m_uid = new(id);
    public bool Valid = true;
    public long Owner;
    public ushort OwnerRevision { get; set; }
    public Func<long, long>? RedirectOwner;
    public int InternalOwnershipAttempts;
    public bool RejectInternalOwner;
    public long Creator;
    public ZDOID Spawned, AttachedTo;
    public readonly Dictionary<int, string> Strings = new();
    public readonly Dictionary<int, int> Ints = new();
    public int GetInt(int key, int fallback = 0) => Ints.GetValueOrDefault(key, fallback);
    public void Set(int key, int value) { ZDOMan.instance.OnSet?.Invoke(this, key); Ints[key] = value; }
    public void Set(int key, string value) { ZDOMan.instance.OnSet?.Invoke(this, key); Strings[key] = value; }
    public readonly Dictionary<int, Vector3> Vectors = new();
    public Vector3 GetVec3(int key, Vector3 fallback) => Vectors.GetValueOrDefault(key, fallback);
    public readonly Dictionary<int, bool> Bools = new();
    public readonly Dictionary<int, byte[]> Bytes = new();
    public string GetString(int key) => Strings.GetValueOrDefault(key, "");
    public bool GetBool(int key) => Bools.GetValueOrDefault(key);
    public byte[]? GetByteArray(int key) => Bytes.GetValueOrDefault(key);
    public bool IsValid() => Valid;
    public bool IsOwner() => Owner == ZDOMan.GetSessionID();
    public int GetPrefab() => prefabHash;
    public long GetLong(int key) => key == ZDOVars.s_creator ? Creator : 0;
    public Vector3 GetPosition() => position;
    public void SetPosition(Vector3 value) => position = value;
    public void SetOwner(long owner) => Owner = RedirectOwner?.Invoke(owner) ?? owner;
    public void SetOwnerInternal(long owner)
    {
        InternalOwnershipAttempts++;
        if (!RejectInternalOwner) Owner = owner;
    }
    public long GetOwner() => Owner;
    public ZDOID GetConnectionZDOID(ZDOExtraData.ConnectionType kind) =>
        kind == ZDOExtraData.ConnectionType.SyncTransform ? AttachedTo : Spawned;
}
public readonly record struct SimulationDistance(int NearSimulationDistance, int DistantSimulationDistance);
public class ZDOMan
{
    public Action<ZDO, int>? OnSet;
    public static ZDOMan instance = new();
    private readonly Dictionary<ZDOID, ZDO> m_objectsByID = new();
    private readonly Dictionary<int, List<ZDO>> sectors = new();
    private readonly Dictionary<int, List<ZDO>> portals = new();
    private readonly List<ZDOID> m_destroySendList = new();
    public readonly List<ZDO> Destroyed = new();
    public readonly List<ZDO> Created = new();
    public readonly List<ZDO> Dirtied = new();
    public Action<ZDO>? OnRotate;
    public ZDO CreateNewZDO(Vector3 at, int hash)
    {
        if (ZNet.instance.SaveCalls == 0 || ZNet.instance.IsSaving()) throw new Exception("creation before save barrier");
        var obj = new ZDO(10000 + Created.Count, "", at) { Owner = GetSessionID(), Valid = false };
        Created.Add(obj); Add(obj); return obj;
    }
    public void SetDirtySector(ZDO zdo) => Dirtied.Add(zdo);
    public Action<ZDO>? AfterDestroy;
    public Func<ZDO, bool>? SuppressDestroy;
    public bool DeferDeletion;
    public int SectorReads;
    private static int SectorToIndex(Vector2s zone) =>
        zone.x < -256 || zone.x >= 256 || zone.y < -256 || zone.y >= 256 ? 0 : (zone.y + 256) * 512 + zone.x + 256;
    public void FindSectorObjects(Vector2s zone, SimulationDistance distance, List<ZDO> objects)
    {
        SectorReads++;
        if (distance != new SimulationDistance(0, 0)) throw new InvalidOperationException("Unexpected neighbor query.");
        var index = SectorToIndex(zone);
        if (sectors.TryGetValue(index, out var regular)) objects.AddRange(regular);
        if (portals.TryGetValue(index, out var portal)) objects.AddRange(portal);
    }
    public static long GetSessionID() => 987;
    public void DestroyZDO(ZDO zdo)
    {
        if (SuppressDestroy?.Invoke(zdo) == true) return;
        Destroyed.Add(zdo); m_destroySendList.Add(zdo.m_uid);
        if (!DeferDeletion) { zdo.Valid = false; AfterDestroy?.Invoke(zdo); }
    }
    private void HandleDestroyedZDO(ZDOID id)
    {
        if (!m_objectsByID.TryGetValue(id, out var zdo) || !zdo.Valid) return;
        zdo.Valid = false;
        AfterDestroy?.Invoke(zdo);
    }
    private void SendDestroyed() { }
    public void Add(ZDO zdo, Vector2s? sector = null, bool portal = false)
    {
        m_objectsByID[zdo.m_uid] = zdo;
        var zone = sector ?? ZoneSystem.GetZone(zdo.GetPosition());
        var target = portal ? portals : sectors;
        var index = SectorToIndex(zone);
        if (!target.TryGetValue(index, out var list)) target[index] = list = new();
        list.Add(zdo);
    }
    public void ClearObjects() { m_objectsByID.Clear(); sectors.Clear(); portals.Clear(); }
    public List<ZDOID> DestructionQueue => m_destroySendList;
}
public class ZNetView(ZDO zdo)
{
    public ZDO.ObjectType m_type = ZDO.ObjectType.Prioritized;
    public bool m_persistent = true;
    public GameObject gameObject = new();
    private ZDO? _zdo = zdo;
    public bool Reset;
    public ZDO? GetZDO() => _zdo;
    public void ResetZDO() { Reset = true; _zdo = null; }
}
public class ZNetScene
{
    public static ZNetScene instance = new();
    private readonly Dictionary<ZDO, ZNetView> m_instances = new();
    private readonly Dictionary<int, GameObject> prefabs = new();
    public readonly Dictionary<int, int> PrefabQueries = new();
    public void RegisterPrefab(string name, GameObject prefab) => prefabs[name.GetStableHashCode()] = prefab;
    public GameObject? GetPrefab(int hash)
    {
        PrefabQueries[hash] = PrefabQueries.GetValueOrDefault(hash) + 1;
        return prefabs.GetValueOrDefault(hash);
    }
    public int DestroyCalls;
    public void Add(ZDO zdo, ZNetView view)
    {
        view.gameObject.AddComponent(view);
        m_instances[zdo] = view;
    }
    public bool Has(ZDO zdo) => m_instances.ContainsKey(zdo);
    public ZNetView? FindInstance(ZDO zdo) => m_instances.GetValueOrDefault(zdo);
    public void Destroy(GameObject go)
    {
        DestroyCalls++;
        var entry = m_instances.Single(pair => ReferenceEquals(pair.Value.gameObject, go));
        if (ZDOMan.instance.DeferDeletion)
        {
            entry.Value.ResetZDO();
            if (entry.Key.IsOwner()) ZDOMan.instance.DestroyZDO(entry.Key);
        }
        else entry.Key.Valid = false;
        UnityEngine.Object.Destroy(go);
        m_instances.Remove(entry.Key);
    }
}
public class Piece : UnityEngine.Object { }
public class Player
{
    public static Player? m_localPlayer;
    public ZDOID Id;
    public Transform transform = new();
    public ZDOID GetZDOID() => Id;
}
public class PeerSocket
{
    public bool Connected = true;
    public bool IsConnected() => Connected;
}
public class ZNetPeer
{
    public long m_uid = 1;
    public bool m_server;
    public ZDOID m_characterID;
    public Vector3 m_refPos;
    public bool m_publicRefPos;
    public PeerSocket? m_socket = new();
    public bool IsReady() => m_uid != 0;
    public Vector3 GetRefPos() => m_refPos;
}
public class ZNet
{
    public static bool m_loadError;
    public static Action? WorldSaveStarted;
    public long Uid = 42;
    public long GetWorldUID() => Uid;
    public bool Saving, IgnoreSave, HoldSave;
    public string? SaveError;
    public Action? OnSave;
    public int SaveCalls;
    public float SaveDoneTime;
    public bool IsSaving() => Saving;
    public void Save(bool sync)
    {
        SaveCalls++;
        if (IgnoreSave) return;
        WorldSaveStarted?.Invoke(); Saving = true; OnSave?.Invoke();
        if (SaveError != null) Application.Emit(SaveError, LogType.Error);
        if (!HoldSave) { Saving = false; SaveDoneTime++; }
    }
    public static ZNet instance = new();
    public sealed class PlayerInfo { public ZDOID m_characterID; public Vector3 m_position; }
    public bool Server = true;
    public bool Dedicated;
    public bool HaveStopped;
    public bool IsServer() => Server;
    public bool IsDedicated() => Dedicated;
    public List<PlayerInfo> Players = new();
    public List<ZNetPeer> Peers = new();
    public List<PlayerInfo> GetPlayerList() => Players;
    public List<ZNetPeer> GetPeers() => Peers;
}
public class ZoneSystem
{
    public static Vector3 GetZonePos(Vector2s zone) => new(zone.x * 64, 0, zone.y * 64);
    public bool SkipSaving() => false;
    public static ZoneSystem instance = new();
    private sealed class ZoneData { public GameObject m_root = new(); }
    private Dictionary<Vector2s, ZoneData> m_zones = new();
    private HashSet<Vector2s> m_generatedZones = new();
    private Dictionary<Vector2s, List<ZDO>> m_loadingObjectsInZones = new();
    private readonly HashSet<Vector2s> _loaded = new();
    public Dictionary<Vector2s, LocationInstance> m_locationInstances = new();
    public Dictionary<int, List<LocationInstance>> m_locationIDCache = new();
    public Dictionary<string, List<LocationInstance>> m_locationGroupCache = new(), m_locationMaxGroupCache = new();
    private readonly Dictionary<int, ZoneLocation> m_locationsByHash = new();
    public void AddLocation(ZoneLocation definition)
    {
        m_locations.Add(definition);
        m_locationsByHash.Add(definition.m_prefab.name.GetStableHashCode(), definition);
    }
    public List<ZoneLocation> m_locations = new();
    public GameObject m_locationProxyPrefab = new() { name = "LocationProxy" };
    public int Pokes;
    public Action<Vector2s>? OnPoke;
    public class ZoneLocation { public LocationPrefab m_prefab = new(); public float m_exteriorRadius; }
    public class LocationPrefab
    {
        public string? CachedName { get; private set; }
        public string name
        {
            get => CachedName ?? (IsValid ? "test-location" : throw new KeyNotFoundException("Unknown asset ID."));
            set => CachedName = value;
        }
        public bool IsValid = true, IsLoaded = true;
        public GameObject Asset = new();
        public void LoadAsync() { }
        public void Release() { }
    }
    public struct LocationInstance { public bool m_placed; public Vector3 m_position; public ZoneLocation m_location; }
    public bool IsZoneLoaded(Vector2s zone) => m_zones.ContainsKey(zone) && _loaded.Contains(zone) &&
        !m_loadingObjectsInZones.ContainsKey(zone);
    public static Vector2s GetZone(Vector3 position) => new(
        (int)Math.Floor((float)(((double)position.x + 32.0) / 64.0)),
        (int)Math.Floor((float)(((double)position.z + 32.0) / 64.0)));
    private bool PokeLocalZone(Vector2s zone)
    {
        Pokes++;
        OnPoke?.Invoke(zone);
        if (!m_zones.ContainsKey(zone)) m_zones[zone] = new();
        _loaded.Add(zone);
        return true;
    }
    public GameObject AddRoot(Vector2s zone, bool loaded = true)
    {
        var data = new ZoneData(); m_zones[zone] = data;
        if (loaded) _loaded.Add(zone);
        return data.m_root;
    }
    public void SetLoadingInZone(ZDO zdo)
    {
        var zone = GetZone(zdo.GetPosition());
        if (m_loadingObjectsInZones.TryGetValue(zone, out var loading)) loading.Add(zdo);
        else m_loadingObjectsInZones.Add(zone, new() { zdo });
    }
    public void UnsetLoadingInZone(ZDO zdo)
    {
        // Match the game's strict indexing: the proxy that registered must retain its bucket.
        var zone = GetZone(zdo.GetPosition());
        m_loadingObjectsInZones[zone].Remove(zdo);
        if (m_loadingObjectsInZones[zone].Count == 0) m_loadingObjectsInZones.Remove(zone);
    }
    public void AddGenerated(Vector2s zone) => m_generatedZones.Add(zone);
    public bool HasRoot(Vector2s zone) => m_zones.ContainsKey(zone);
    public bool IsLoading(Vector2s zone) => m_loadingObjectsInZones.ContainsKey(zone);
}
public class DungeonDB
{
    public static DungeonDB instance = new();
    public bool SkipSaving() => false;
}
public class WorldGenerator
{
    public static WorldGenerator instance = new();
    public Action? OnHeight;
    public float Height = 77;
    public float GetHeight(float x, float z) { OnHeight?.Invoke(); return Height; }
}
public class ClutterSystem
{
    public static ClutterSystem instance = new();
    public int Cleared;
    public void ClearAll() => Cleared++;
}
public class Minimap
{
    public static Minimap instance = new();
    public int Refreshes;
    private void UpdateLocationPins(float dt) => Refreshes++;
}
public class Heightmap
{
    [Flags]
    public enum Biome
    {
        None = 0, Meadows = 1, Swamp = 2, Mountain = 4, BlackForest = 8,
        Plains = 16, AshLands = 32, DeepNorth = 64, Ocean = 256, Mistlands = 512
    }
    private static readonly List<Heightmap> s_heightmaps = new();
    private object? m_buildData = new();
    public int Pokes;
    public bool HasBuildData => m_buildData != null;
    public int LastDelay;
    public bool LastPaintOnly;
    public void Poke(int delayed = 0, bool paintOnly = false) { Pokes++; LastDelay = delayed; LastPaintOnly = paintOnly; }
    public static Heightmap Add() { var map = new Heightmap(); s_heightmaps.Add(map); return map; }
    public static void Reset() => s_heightmaps.Clear();
}
public class ZPackage
{
    public int Count;
    public List<ZDOID> Ids = new();
    public void Write(int count) => Count = count;
    public void Write(ZDOID id) => Ids.Add(id);
}
public class ZRoutedRpc
{
    public static ZRoutedRpc instance = new();
    public const long Everybody = 0;
    public List<ZPackage> Sent = new();
    public void InvokeRoutedRPC(long target, string method, params object[] args) => Sent.Add((ZPackage)args[0]);
}
namespace UnityEngine
{
    public static class Time { public static int frameCount; public static float timeScale = 1; }
    public readonly record struct Quaternion(float x, float y, float z, float w)
    {
        public static Quaternion identity => new(0, 0, 0, 1);
        private System.Numerics.Quaternion Native => new(x, y, z, w);
        private static Quaternion From(System.Numerics.Quaternion q) => new(q.X, q.Y, q.Z, q.W);
        public static Quaternion Euler(float x, float y, float z) => From(System.Numerics.Quaternion.CreateFromYawPitchRoll(y * MathF.PI / 180, x * MathF.PI / 180, z * MathF.PI / 180));
        public static Quaternion Inverse(Quaternion q) => From(System.Numerics.Quaternion.Inverse(q.Native));
        public static Quaternion operator *(Quaternion a, Quaternion b) => From(a.Native * b.Native);
        public static Vector3 operator *(Quaternion q, Vector3 v)
        { var p = System.Numerics.Vector3.Transform(new(v.x, v.y, v.z), q.Native); return new(p.X, p.Y, p.Z); }
    }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public static class Application
    {
        public delegate void LogCallback(string message, string trace, LogType type);
        public static event LogCallback? logMessageReceivedThreaded;
        public static int ListenerCount => logMessageReceivedThreaded?.GetInvocationList().Length ?? 0;
        public static void Emit(string message, LogType type) => logMessageReceivedThreaded?.Invoke(message, "", type);
        public static void Reset() => logMessageReceivedThreaded = null;
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new();
        public float magnitude => MathF.Sqrt(x*x+y*y+z*z);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new(a.x-b.x,a.y-b.y,a.z-b.z);
    }
    public struct Bounds
    {
        public Vector3 min, max;
        public Bounds(Vector3 center, Vector3 size)
        { min = center - new Vector3(size.x/2,size.y/2,size.z/2); max = center + new Vector3(size.x/2,size.y/2,size.z/2); }
        public void Encapsulate(Vector3 p)
        { min = new(Math.Min(min.x,p.x),Math.Min(min.y,p.y),Math.Min(min.z,p.z)); max = new(Math.Max(max.x,p.x),Math.Max(max.y,p.y),Math.Max(max.z,p.z)); }
    }
    public class Object
    {
        public bool Destroyed;
        public Action? OnDestroy;
        private static readonly Queue<Action> DeferredDestroyCallbacks = new();
        public static void Destroy(Object obj)
        {
            if (obj.Destroyed) return;
            obj.Destroyed = true;
            if (obj.OnDestroy != null) DeferredDestroyCallbacks.Enqueue(obj.OnDestroy);
        }
        public static void FlushDestroyCallbacks()
        {
            while (DeferredDestroyCallbacks.Count > 0) DeferredDestroyCallbacks.Dequeue()();
        }
        public static void ResetDestroyCallbacks() => DeferredDestroyCallbacks.Clear();
    }
    public class GameObject : Object
    {
        public string name = "test-prefab";
        private readonly Dictionary<Type, object> components = new();
        public int ComponentQueries;
        public void AddComponent<T>(T component) where T : class => components[typeof(T)] = component;
        public object? GetComponent(Type type) => components.GetValueOrDefault(type);
        public T? GetComponent<T>() where T : class
        {
            ComponentQueries++;
            return components.GetValueOrDefault(typeof(T)) as T;
        }
    }
    public class Transform { public Vector3 position; }
}
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch(Type type, string method) : Attribute
    {
        public Type Target = type;
        public string Method = method;
    }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class HarmonyPrefix : Attribute { }
    public static class AccessTools
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        public delegate ref F FieldRef<in T, F>(T instance);
        public static FieldRef<T, F> FieldRefAccess<T, F>(string name)
        {
            var field = Field(typeof(T), name);
            var method = new DynamicMethod("test_field_" + name, typeof(F).MakeByRefType(), [typeof(T)], true);
            var il = method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Ldflda, field); il.Emit(OpCodes.Ret);
            return (FieldRef<T, F>)method.CreateDelegate(typeof(FieldRef<T, F>));
        }
        public static FieldInfo Field(Type type, string name) => type.GetField(name, Flags) ?? throw new MissingFieldException(type.FullName, name);
        public static MethodInfo Method(Type type, string name) => type.GetMethod(name, Flags) ?? throw new MissingMethodException(type.FullName, name);
        public static T MethodDelegate<T>(MethodInfo method) where T : Delegate => (T)method.CreateDelegate(typeof(T));
    }
}
namespace FreshWorld.Engine
{
    internal static class NativePlacement
    {
        public static bool IsValidLocationPrefab(ZoneSystem.ZoneLocation location) =>
            location != null && (location.m_prefab.IsValid || !string.IsNullOrWhiteSpace(location.m_prefab.CachedName));
    }

    internal sealed class OperationParameters
    {
        public string RunId { get; set; } = "test";
        public Action<string>? Warn { get; set; }
        public bool ProtectEpicLoot { get; set; } = true;
        public bool ProtectEpicLootBounties { get; set; }
        public Func<Vector2s, bool>? CanResetTerrain { get; set; }
        public Func<ZDO, bool>? CanDeleteObject { get; set; }
        public Func<ZDO, bool>? RetainObject { get; set; }
        public Func<HashSet<Vector2s>, DungeonResetPlan>? PrepareDungeonReset { get; set; }
        public IReadOnlyDictionary<Vector2s, HashSet<Vector2s>>? ZoneGroups { get; set; }
        public AlwaysProtectedObjects? AlwaysProtected { get; set; }
    }
    internal abstract class ZoneOperation
    {
        protected Action<string> Log;
        protected int Failed;
        protected readonly OperationParameters Args;
        protected ZoneOperation(Action<string> log, OperationParameters args, HashSet<Vector2s>? candidates = null) { Log = log; Args = args; Failed = 0; }
        protected abstract bool ExecuteZone(Vector2s zone);
        protected abstract void OnEnd();
    }
    [Flags]
    internal enum BorderDirection { None, North = 1, East = 2, South = 4, West = 8, NorthEast = 16, SouthEast = 32, SouthWest = 64, NorthWest = 128 }
    internal static class TerrainResetter
    {
        public static Dictionary<Vector2s, BorderDirection>? Borders;
        public static void ResetBorders(IReadOnlyDictionary<Vector2s, BorderDirection> borders, Func<Vector2s, bool>? canResetZone = null) =>
            Borders = borders.Where(pair => canResetZone == null || canResetZone(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
    }
}
namespace FreshWorld.Engine
{

}
