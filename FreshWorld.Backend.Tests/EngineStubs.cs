// Deliberately small substitutes for the native engine boundary. Tests source-link the production pipeline,
// tracking wrappers, exclusivity gate, and coroutine runner; no Valheim process or world is loaded.
using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

public readonly record struct Vector2s(short x, short y) { public Vector2s(int x, int y) : this((short)x, (short)y) { } }
public class Terminal
{
    public class ConsoleEventArgs(string line, Terminal context)
    {
        public string Line = line;
        public Terminal Context = context;
    }
}
public class Console : Terminal { public static Console instance = new(); }
public class ZRpc { }
public static class HashExtensions { public static int GetStableHashCode(this string value) => StringComparer.Ordinal.GetHashCode(value); }
public readonly record struct ZDOID(long Id) { public long UserID => 1; public uint ID => (uint)Id; }
public static class ZDOVars { public static readonly int s_creator = "creator".GetStableHashCode(); }
public class ZDO
{
    private static long _nextId;
    public ZDOID m_uid = new(++_nextId);
    public string Prefab = "EL_SpawnController";
    public bool HasTreasure = true;
    public bool IsBounty;
    private static readonly byte[] TreasurePayload = [1];
    public bool Valid = true;
    public bool Deleting;
    public uint DataRevision;
    public Vector2s Zone;
    public bool IsValid() => Valid;
    public int GetPrefab() => Prefab.GetStableHashCode();
    public readonly Dictionary<int, string> Strings = new();
    public readonly Dictionary<int, int> Ints = new();
    public readonly Dictionary<int, bool> Bools = new();
    public int GetInt(int key, int fallback = 0) => Ints.GetValueOrDefault(key, fallback);
    public long GetLong(int key) => Ints.GetValueOrDefault(key);
    public readonly Dictionary<int, UnityEngine.Vector3> Vectors = new();
    public UnityEngine.Vector3 GetVec3(int key, UnityEngine.Vector3 fallback) => Vectors.GetValueOrDefault(key, fallback);
    public string GetString(int key) => Strings.TryGetValue(key, out var value) ? value :
        key == "BountyID".GetStableHashCode() && IsBounty && Prefab != "EL_SpawnController" ? "bounty" : "";
    public bool GetBool(int key) => Bools.GetValueOrDefault(key) || key == "isBounty".GetStableHashCode() && IsBounty;
    public byte[]? GetByteArray(int key) =>
        (key == "treasure_spawn".GetStableHashCode() && HasTreasure) ||
        (key == "bount_spawn".GetStableHashCode() && IsBounty) ? TreasurePayload : null;
    public UnityEngine.Vector3 GetPosition() => new(Zone.x * 64, 0, Zone.y * 64);
}
public class World { public long m_uid = 123; }
public class ZNet
{
    public static ZNet instance = new();
    public static World World = new();
    public static bool m_loadError;
    public static Action? WorldSaveStarted;
    public bool Saving;
    public bool HaveStopped;
    public float SaveDoneTime;
    public bool IsServer() => true;
    public long GetWorldUID() => World.m_uid;
    public bool IsSaving() => Saving;
    public void Save(bool sync)
    {
        if (Fake.IgnoreSave) return;
        WorldSaveStarted?.Invoke();
        Saving = true;
        Fake.Calls.Add("save.start");
        if (Fake.SaveError != null)
            UnityEngine.Application.Emit(Fake.SaveError, UnityEngine.LogType.Error);
        if (!Fake.HoldSave)
        {
            Saving = false;
            SaveDoneTime++;
        }
    }
}
public class ZNetScene { public static ZNetScene instance = new(); }
public class ZDOMan { public static ZDOMan instance = new(); public List<ZDO> Objects = new(); }
public class WorldGenerator { public static WorldGenerator instance = new(); }
public class DungeonDB
{
    public static DungeonDB instance = new();
    public bool SkipSaving() => false;
}
public sealed class Prefab(string id) { public string name = id; }
public readonly record struct LocationPrefab(string name)
{
    public bool IsValid => !Fake.NamedMetadata;
    public bool IsLoaded { get { Fake.OnMetadataReady?.Invoke(); return Fake.MetadataReady; } }
    public void LoadAsync() { Fake.LoadingMetadata = name; Fake.MetadataReferences++; Fake.OnMetadataLoad?.Invoke(); }
    public void Release() { Fake.MetadataReferences--; Fake.OnMetadataRelease?.Invoke(); }
    public UnityEngine.GameObject Asset
    {
        get
        {
            var prefabName = name;
            var definition = ZoneSystem.instance.m_locationInstances.Values.First(location => location.m_location.m_prefab.name == prefabName).m_location;
            Fake.OnResolve?.Invoke(definition);
            return new();
        }
    }
}
public class ZoneSystem
{
    public static ZoneSystem instance = new();
    public HashSet<Vector2s> m_generatedZones = new();
    public HashSet<Vector2s> Loaded = new();
    public List<ZoneVegetation> m_vegetation = new();
    public List<ZoneLocation> m_locations = new();
    public Dictionary<Vector2s, LocationInstance> m_locationInstances = new();
    public List<UnityEngine.GameObject> m_tempSpawnedObjects = new();
    public bool IsZoneLoaded(Vector2s zone) => Loaded.Contains(zone);
    public bool SkipSaving() => false;
    public static Vector2s GetZone(UnityEngine.Vector3 position) => new((int)Math.Floor((position.x + 32) / 64), (int)Math.Floor((position.z + 32) / 64));
    public class ZoneVegetation(string id) { public Prefab m_prefab = new(id); public float m_groupRadius; }
    public class ZoneLocation(string id) { public LocationPrefab m_prefab = new(id); public float m_exteriorRadius; public float m_interiorRadius; }
    public struct LocationInstance
    {
        public UnityEngine.Vector3 m_position;
        public bool m_placed;
        public ZoneLocation m_location;
    }
}

internal static class Fake
{
    public sealed record VegetationPass(string[] Ids, FreshWorld.Engine.OperationParameters Arguments)
    {
        public List<int> ChangedZones { get; } = new();
    }
    public static List<string> Calls = new();
    public static List<VegetationPass> VegetationPasses = new();
    public static Dictionary<string, FreshWorld.Engine.OperationParameters> Arguments = new();
    public static Dictionary<string, HashSet<Vector2s>> Candidates = new();
    public static HashSet<Vector2s> MarkerZones = new();
    public static HashSet<Vector2s> PlayerZones = new();
    public static Action<string>? OnStart;
    public static Action<ZoneSystem.ZoneLocation>? OnResolve;
    public static Action? OnMetadataLoad;
    public static Action? OnMetadataReady;
    public static Action? OnMetadataRelease;
    public static bool NamedMetadata;
    public static bool MetadataReady = true;
    public static int MetadataReferences;
    public static string LoadingMetadata = "";
    public static readonly HashSet<string> TrustedMetadata = new();
    public static Action? OnMetadataDiagnostics;
    public static int MetadataDiagnosticSamples;
    public static bool? MetadataLoading;
    public static float? MetadataProgress;
    public static float? ResetGroundHeight;
    public static Action<Vector2s>? OnLocationPlaced;
    public static string? ThrowOnZone;
    public static Vector2s? ResidualZone;
    public static bool OwnershipRefused;
    public static string? ThrowOnStart;
    public static bool LoadOnPoke = true;
    public static bool HoldSave;
    public static bool IgnoreSave;
    public static string? SaveError;
    public static int BorderRepairs;
    public static int LoadReleases;
    public static HashSet<Vector2s> ReleaseFailures = new();
    public static List<Exception> UnexpectedErrors = new();
    public static HashSet<UnityEngine.GameObject> DestroyedGhosts = new();

    public static void Reset()
    {
        FreshWorld.Engine.RunicVeinGeneration.Renewing = false;
        Calls = new(); Arguments = new(); Candidates = new(); MarkerZones = new(); PlayerZones = new(); VegetationPasses = new();
        BepInEx.Bootstrap.Chainloader.PluginInfos.Clear();
        FreshWorld.Engine.OdinsHollowDungeons.Initializations = 0;
        OnStart = null; OnResolve = null; MetadataReady = true; MetadataReferences = 0; OnMetadataLoad = null; ThrowOnZone = null; ThrowOnStart = null;
        OnMetadataReady = null; OnMetadataRelease = null; NamedMetadata = false;
        TrustedMetadata.Clear();
        OnMetadataDiagnostics = null; MetadataDiagnosticSamples = 0; MetadataLoading = null; MetadataProgress = null;
        ResetGroundHeight = null; OnLocationPlaced = null;
        ResidualZone = null;
        OwnershipRefused = false;
        LoadOnPoke = true; HoldSave = false; IgnoreSave = false; SaveError = null;
        BorderRepairs = 0; LoadReleases = 0;
        ReleaseFailures = new();
        UnexpectedErrors = new(); DestroyedGhosts = new();
        ZoneSystem.instance = new(); ZNet.instance = new(); ZNet.World = new();
        ZNet.m_loadError = false; ZNet.WorldSaveStarted = null;
        ZNetScene.instance = new(); ZDOMan.instance = new(); WorldGenerator.instance = new();
        PersistentEventSystem.instance = new();
        UnityEngine.Application.Reset();
        UnityEngine.Time.timeScale = 1;
        
        
        
        
        FreshWorld.Engine.TerrainResetter.Active = false;
        FreshWorld.Engine.GameWorld.Pending.Clear();
        FreshWorld.Engine.GameWorld.RootlessLoads.Clear();
    }

    public static void AddZone(int x, bool marker = false, string? location = "cave")
    {
        var zone = new Vector2s(x, 0);
        ZoneSystem.instance.m_generatedZones.Add(zone);
        if (marker) MarkerZones.Add(zone);
        if (location == null) return;
        var prefab = new ZoneSystem.ZoneLocation(location);
        if (!ZoneSystem.instance.m_locations.Any(loc => loc.m_prefab.name == location))
            ZoneSystem.instance.m_locations.Add(prefab);
        ZoneSystem.instance.m_locationInstances[zone] = new()
        {
            m_location = prefab,
            m_position = new(x * 64, 0, 0),
            m_placed = true
        };
    }
}

namespace UnityEngine
{
    public readonly record struct Vector3(float x, float y, float z);
    public class Object
    {
        public static void Destroy(GameObject obj) => Fake.DestroyedGhosts.Add(obj);
    }
    public class GameObject : Object { }
    public static class Time { public static float timeScale = 1; public static int frameCount; }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public static class Application
    {
        public delegate void LogCallback(string message, string trace, LogType type);
        public static event LogCallback? logMessageReceivedThreaded;
        public static int ListenerCount => logMessageReceivedThreaded?.GetInvocationList().Length ?? 0;
        public static void Emit(string message, LogType type) => logMessageReceivedThreaded?.Invoke(message, "", type);
        public static void Reset() => logMessageReceivedThreaded = null;
    }
}

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyPatch : Attribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type type, string name) { }
    }
    [AttributeUsage(AttributeTargets.Method)]
    public class HarmonyPrefix : Attribute { }
    public static class AccessTools
    {
        public delegate ref F FieldRef<in T, F>(T instance);
        public static FieldRef<T, F> FieldRefAccess<T, F>(string name)
        {
            if (name == "m_generatedZones")
                return (T instance) => ref Unsafe.As<HashSet<Vector2s>, F>(ref ((ZoneSystem)(object)instance!).m_generatedZones);
            if (name == "m_tempSpawnedObjects")
                return (T instance) => ref Unsafe.As<List<UnityEngine.GameObject>, F>(ref ((ZoneSystem)(object)instance!).m_tempSpawnedObjects);
            throw new MissingFieldException(name);
        }
        public static FieldInfo? Field(Type type, string name) => type.GetField(name,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
        public static MethodInfo Method(Type type, string name) => type.GetMethod(name,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
            ?? throw new MissingMethodException(type.FullName, name);
    }
}

namespace FreshWorld.Configuration
{
    public sealed class RunOptions
    {
        public bool ZonesEnabled { get; set; } = true;
        public int ZoneSafeZones { get; set; } = 1;
        public string[] PieceBlacklist { get; set; } = [];
        public string[] ProtectedObjects { get; set; } = [];
        public string[] AlwaysProtectedPrefabs { get; set; } = ["Player_tombstone"];
        public bool VegetationEnabled { get; set; } = true;
        public string[] TerrainVegetationIds { get; set; } = ["copper"];
        public string[] VegetationIds { get; set; } = [];
        public float VegetationTerrainRadius { get; set; } = 20;
        public int VegetationSafeZones { get; set; }
        public (short X, short Z)[] ResourceExcludedZones { get; set; } = [];
        public bool LocationsEnabled { get; set; } = true;
        public bool SitesEnabled { get; set; }
        public string[] SiteIds { get; set; } = [];
        public string[] LocationIds { get; set; } = ["cave"];
        public IReadOnlyDictionary<string, float> LocationResetRadii { get; set; } = new Dictionary<string, float>();
        public int LocationSafeZones { get; set; }
        public bool EpicLootProtectionEnabled { get; set; } = true;
        public bool EpicLootBountyProtectionEnabled { get; set; }
        public bool PathOfValheimAltarProtectionEnabled { get; set; } = true;
        public bool PathOfValheimBlightProtectionEnabled { get; set; } = true;
        public bool PathOfValheimDungeonProtectionEnabled { get; set; } = true;
        public bool PathOfValheimMerchantProtectionEnabled { get; set; } = true;
        public bool PathOfValheimTreasureProtectionEnabled { get; set; } = true;
        public int MaxZonesPerFrame { get; set; } = 1;
        public double FrameBudgetMilliseconds { get; set; } = 8;
        public float SaveTimeoutSeconds { get; set; } = 180;
    }
}

// Simulated low-level game operations. The production orchestration and operation lifecycle are source-linked.
namespace FreshWorld.Engine
{
    internal sealed class LocationMetadataFallback
    {
        private readonly ZoneSystem.ZoneLocation definition;
        private readonly string id;
        private readonly float radius;
        private LocationMetadataFallback(ZoneSystem.ZoneLocation value) { definition = value; id = value.m_prefab.name; radius = value.m_exteriorRadius; }
        internal bool IsCurrent() => definition.m_prefab.name == id && definition.m_exteriorRadius == radius;
        internal bool Revalidate() => IsCurrent();
        internal static void ReadLoadState(ZoneSystem.ZoneLocation definition, out bool? isLoading, out float? progress)
        {
            Fake.MetadataDiagnosticSamples++;
            Fake.OnMetadataDiagnostics?.Invoke();
            isLoading = Fake.MetadataLoading;
            progress = Fake.MetadataProgress;
        }
        internal static bool TryCapture(ZoneSystem zones, ZoneSystem.ZoneLocation value, float beforeLoad,
            out LocationMetadataFallback? bounds, out string reason)
        {
            reason = "unverified fixture metadata";
            bounds = Fake.TrustedMetadata.Contains(value.m_prefab.name) && beforeLoad > 0 &&
                value.m_exteriorRadius == beforeLoad ? new(value) : null;
            return bounds != null;
        }
    }
    public static class NativePlacement
    {
        public static bool CanSpawnLocation(ZoneSystem zones, ZoneSystem.ZoneLocation location) { Fake.OnMetadataReady?.Invoke(); Fake.OnResolve?.Invoke(location); return Fake.MetadataReady; }
        public static bool IsValidLocationPrefab(ZoneSystem.ZoneLocation location) => !string.IsNullOrWhiteSpace(location.m_prefab.name);
        public static List<UnityEngine.GameObject> TemporaryObjects(ZoneSystem zones) => zones.m_tempSpawnedObjects;
    }
    public static class GameWorld
    {
        internal static bool IsQueuedForDeletion(ZDO zdo) => zdo.Deleting;
        internal static string? DeletionProtectionReason(ZDO zdo, bool treasure, bool bounties, AlwaysProtectedObjects? always) =>
            zdo.Prefab == "Player" || always?.IsProtectedObject(zdo) == true || EpicLootProtection.IsProtectedObject(zdo, treasure, bounties) ||
            JotunInvasionProtection.IsProtectedObject(zdo) ? "protected" : null;
        public static int AllSnapshotCount;
        public static IEnumerable<ZDO> AllZDOs() { AllSnapshotCount++; return ZDOMan.instance.Objects.ToArray(); }
        public static List<ZDO> GetZDOs(Vector2s zone) => ZDOMan.instance.Objects.Where(zdo => zdo.Valid && zdo.Zone == zone).ToList();
        public static readonly HashSet<Vector2s> Pending = new();
        public static readonly HashSet<Vector2s> RootlessLoads = new();
        public static bool HasPendingZoneLoad(Vector2s zone) => RootlessLoads.Contains(zone);
        public static Vector2s[] GeneratedSnapshot(HashSet<Vector2s>? candidates = null) =>
            ZoneSystem.instance.m_generatedZones.Where(zone => candidates == null || candidates.Contains(zone)).OrderBy(z => z.x).ToArray();
        public static HashSet<Vector2s> GeneratedSetSnapshot() => new(ZoneSystem.instance.m_generatedZones);
        public static void CollectPlayerZones(HashSet<Vector2s> zones) => zones.UnionWith(Fake.PlayerZones);
        public static bool IsGenerated(Vector2s zone) => ZoneSystem.instance.m_generatedZones.Contains(zone);
        public static bool TryGetRoot(Vector2s zone, out UnityEngine.GameObject root)
        { root = new(); return Pending.Contains(zone); }
        public static string DescribeZoneLoad(Vector2s zone) =>
            $"root={Pending.Contains(zone)}, loaded={ZoneSystem.instance.IsZoneLoaded(zone)}, loadingObjects=0";
        public static void RecalculateTerrain() => Fake.Calls.Add("terrain.refresh");
        public static void PokeZone(Vector2s zone)
        {
            Pending.Add(zone);
            if (Fake.LoadOnPoke) ZoneSystem.instance.Loaded.Add(zone);
        }
        public static void ReleaseZone(Vector2s zone, Func<ZDO, bool>? retainObject = null)
        {
            if (!Pending.Remove(zone)) return;
            ZoneSystem.instance.Loaded.Remove(zone);
            Fake.LoadReleases++;
            if (Fake.ReleaseFailures.Contains(zone)) throw new InvalidOperationException("injected release failure");
        }
    }
    public static class BaseProtection
    {
        public static void Configure(IEnumerable<string> placed, IEnumerable<string> always) { }
        public static void InvalidateCache() { }
        public static HashSet<Vector2s> GetExcluded(int size) => size > 0 ? new(Fake.MarkerZones) : new();
    }
    public static class TerrainResetter
    {
        public static bool Active;
        public static void InvalidateCache() { }
    }
    internal abstract class FakeZoneOperation : ZoneOperation
    {
        protected readonly string Kind;
        protected HashSet<string>? LocationIds;
        protected FakeZoneOperation(string kind, Action<string> log, OperationParameters args, HashSet<Vector2s>? candidates) : base(log, args, candidates)
        {
            Kind = kind;
            Fake.Arguments[kind] = args;
            Fake.Candidates[kind] = candidates == null ? new() : new(candidates);
            Fake.Calls.Add(kind + ".create");
        }
        protected override string OnInit()
        {
            if (LocationIds != null)
                ZonesToUpgrade = ZonesToUpgrade.Where(zone => ZoneSystem.instance.m_locationInstances.TryGetValue(zone, out var location) &&
                    LocationIds.Contains(location.m_location.m_prefab.name)).ToArray();
            return base.OnInit();
        }
        protected override void OnStart()
        {
            Fake.Calls.Add(Kind + ".start");
            Fake.OnStart?.Invoke(Kind);
            if (Fake.ThrowOnStart == Kind) throw new InvalidOperationException("injected startup failure");
        }
        protected override void OnEnd() => Fake.Calls.Add(Kind + ".end");
    }
    internal class ResetZones(Action<string> log, OperationParameters args, HashSet<Vector2s>? candidates = null) : FakeZoneOperation("zones", log, args, candidates)
    {
        protected virtual void OnMutationStarting() { }
        protected override bool ExecuteZone(Vector2s zone)
        {
            OnMutationStarting();
            if (Fake.ThrowOnZone == Kind) throw new InvalidOperationException("injected reset failure");
            var sectors = Args.ZoneGroups != null && Args.ZoneGroups.TryGetValue(zone, out var group) ? group : new HashSet<Vector2s> { zone };
            if (Fake.ResidualZone == zone)
            {
                Fake.Calls.Add($"zones.residual:{zone.x}");
                throw new ZoneResetResidualException(this, sectors, new InvalidOperationException("not queued"), Fake.OwnershipRefused);
            }
            Fake.Calls.Add($"zones.change:{zone.x}");
            foreach (var sector in sectors)
            {
                ZoneSystem.instance.m_generatedZones.Remove(sector);
                if (!ZoneSystem.instance.m_locationInstances.TryGetValue(sector, out var location)) continue;
                location.m_placed = false;
                if (Fake.ResetGroundHeight is { } height) location.m_position = new(location.m_position.x, height, location.m_position.z);
                ZoneSystem.instance.m_locationInstances[sector] = location;
            }
            return true;
        }
        protected override void OnEnd() { Fake.BorderRepairs++; base.OnEnd(); }
    }
    internal class ResetVegetation : FakeZoneOperation
    {
        public HashSet<string> VegetationIds;
        private readonly Fake.VegetationPass pass;
        public ResetVegetation(Action<string> log, HashSet<string> ids, OperationParameters args, HashSet<Vector2s>? candidates = null) : base("vegetation", log, args, candidates)
        {
            VegetationIds = ids;
            pass = new(ids.OrderBy(id => id).ToArray(), args);
            Fake.VegetationPasses.Add(pass);
            Fake.Calls.Add("vegetation.ids:" + string.Join(",", pass.Ids));
        }
        protected override bool ExecuteZone(Vector2s zone)
        {
            if (!ZoneSystem.instance.IsZoneLoaded(zone)) { GameWorld.PokeZone(zone); return false; }
            if (Fake.ThrowOnZone == Kind)
            {
                ZoneSystem.instance.m_vegetation = new();
                TerrainResetter.Active = true;
                ZoneSystem.instance.m_tempSpawnedObjects.Clear();
                ZoneSystem.instance.m_tempSpawnedObjects.Add(new());
                throw new InvalidOperationException("injected vegetation generation failure");
            }
            Fake.Calls.Add($"vegetation.change:{zone.x}");
            pass.ChangedZones.Add(zone.x);
            GameWorld.ReleaseZone(zone);
            return true;
        }
    }
    internal class RegenerateLocations : FakeZoneOperation
    {
        public RegenerateLocations(Action<string> log, HashSet<string> ids, OperationParameters args, HashSet<Vector2s>? candidates = null) : base("locations", log, args, candidates)
        { LocationIds = ids; }
        protected override bool ExecuteZone(Vector2s zone)
        {
            if (!ZoneSystem.instance.IsZoneLoaded(zone)) { GameWorld.PokeZone(zone); return false; }
            if (ZoneSystem.instance.m_locationInstances.TryGetValue(zone, out var location)) ExecuteLocation(zone, location);
            GameWorld.ReleaseZone(zone);
            return true;
        }
        protected virtual bool ExecuteLocation(Vector2s zone, ZoneSystem.LocationInstance location)
        {
            if (Fake.ThrowOnZone == Kind)
            {
                ZoneSystem.instance.m_tempSpawnedObjects.Clear();
                ZoneSystem.instance.m_tempSpawnedObjects.Add(new());
                throw new InvalidOperationException("injected location failure");
            }
            Fake.Calls.Add($"locations.change:{zone.x}");
            Fake.OnLocationPlaced?.Invoke(zone);
            return true;
        }
    }
}

namespace FreshWorld.Engine
{
    internal sealed class OdinsHollowDungeons
    {
        public static int Initializations;
        public static bool IsInstalled => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("org.bepinex.plugins.odinshollow");
        public static void CheckMissingOwner(ZoneSystem world) { }
        public static bool HasSavedData(ZDO zdo) => zdo.GetInt("OH_DG_Id".GetStableHashCode()) != 0;
        public bool IsAvailable { get; private set; }
        public System.Collections.IEnumerator Initialize(Action require) { Initializations++; yield break; }
        public void Capture(IEnumerable<ZDO> objects) => IsAvailable = IsInstalled || objects.Any(HasSavedData);
        public bool IsRetainedObject(ZDO zdo) => HasSavedData(zdo);
        public DungeonResetPlan Prepare(HashSet<Vector2s> anchors, Func<Vector2s, bool> allow, Func<ZDO, bool>? retain) =>
            new(zdo => IsRetainedObject(zdo) || retain?.Invoke(zdo) == true, Array.Empty<ZDO>(), () => {});
    }
}
namespace FreshWorld.Engine { internal static class RunicVeinGeneration { internal static bool Renewing { get; set; } } }
