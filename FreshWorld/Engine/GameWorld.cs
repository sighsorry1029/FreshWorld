using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FreshWorld.Engine;

/// <summary>Small game boundary shared by the native reset operations. No publicized game DLL is required.</summary>
internal static class GameWorld
{
    private static readonly AccessTools.FieldRef<ZoneSystem, HashSet<Vector2s>> GeneratedZones =
        AccessTools.FieldRefAccess<ZoneSystem, HashSet<Vector2s>>("m_generatedZones");
    private static readonly AccessTools.FieldRef<ZDOMan, Dictionary<ZDOID, ZDO>> ObjectsById =
        AccessTools.FieldRefAccess<ZDOMan, Dictionary<ZDOID, ZDO>>("m_objectsByID");
    private static readonly AccessTools.FieldRef<ZDOMan, List<ZDOID>> PendingDestruction =
        AccessTools.FieldRefAccess<ZDOMan, List<ZDOID>>("m_destroySendList");
    private static readonly Action<ZDOMan, ZDOID> HandleDestroyed =
        AccessTools.MethodDelegate<Action<ZDOMan, ZDOID>>(AccessTools.Method(typeof(ZDOMan), "HandleDestroyedZDO"));
    private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>> SceneInstances =
        AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances");
    private static readonly AccessTools.FieldRef<ZoneSystem, Dictionary<Vector2s, List<ZDO>>> LoadingObjects =
        AccessTools.FieldRefAccess<ZoneSystem, Dictionary<Vector2s, List<ZDO>>>("m_loadingObjectsInZones");
    private static readonly Func<ZoneSystem, Vector2s, bool> PokeLocalZone =
        AccessTools.MethodDelegate<Func<ZoneSystem, Vector2s, bool>>(AccessTools.Method(typeof(ZoneSystem), "PokeLocalZone"));

    // ZoneData is a private nested game type; retain that boundary behind non-generic dictionary access.
    private static readonly FieldInfo ZoneRoots = AccessTools.Field(typeof(ZoneSystem), "m_zones")
        ?? throw new MissingFieldException(typeof(ZoneSystem).FullName, "m_zones");
    private static readonly FieldInfo RootObject = AccessTools.Field(ZoneRoots.FieldType.GetGenericArguments()[1], "m_root")
        ?? throw new MissingFieldException("ZoneSystem.ZoneData", "m_root");
    private static readonly FieldInfo Heightmaps = AccessTools.Field(typeof(Heightmap), "s_heightmaps")
        ?? throw new MissingFieldException(typeof(Heightmap).FullName, "s_heightmaps");
    private static readonly FieldInfo HeightmapBuildData = AccessTools.Field(typeof(Heightmap), "m_buildData")
        ?? throw new MissingFieldException(typeof(Heightmap).FullName, "m_buildData");
    private static readonly int PlayerPrefab = "Player".GetStableHashCode();
    private static readonly Dictionary<Vector2s, GameObject> OwnedLoads = new();
    private static readonly HashSet<Vector2s> DeferredReleases = new();
    private static ZoneSystem? _loadWorld;

    public static Vector2s[] GeneratedSnapshot(HashSet<Vector2s>? candidates = null)
    {
        IEnumerable<Vector2s> zones = GeneratedZones(ZoneSystem.instance);
        if (candidates != null) zones = zones.Where(candidates.Contains);
        // Filter the native enumeration before its stable sort to preserve equal-distance ordering.
        return zones.OrderBy(zone => (long)zone.x * zone.x + (long)zone.y * zone.y).ToArray();
    }

    public static HashSet<Vector2s> GeneratedSetSnapshot() => new(GeneratedZones(ZoneSystem.instance));

    public static bool IsGenerated(Vector2s zone) => GeneratedZones(ZoneSystem.instance).Contains(zone);

    public static bool HasPendingZoneLoad(Vector2s zone) => LoadingObjects(ZoneSystem.instance).ContainsKey(zone);

    /// <summary>Returns a copy: deletion must not invalidate the live sector enumeration.</summary>
    public static List<ZDO> GetZDOs(Vector2s zone) => ReadSector(zone, new List<ZDO>());

    internal static List<ZDO> ReadSector(Vector2s zone, List<ZDO> objects)
    {
        objects.Clear();
        // 1.0 stores portals separately and shares sector 0 between out-of-map coordinates.
        // The public API includes both registries; filter its snapshot to the requested zone.
        ZDOMan.instance.FindSectorObjects(zone, new SimulationDistance(0, 0), objects);
        objects.RemoveAll(zdo => zdo == null || !zdo.IsValid() || ZoneSystem.GetZone(zdo.GetPosition()) != zone);
        return objects;
    }

    internal static bool IsQueuedForDeletion(ZDO zdo) => PendingDestruction(ZDOMan.instance).Contains(zdo.m_uid);

    public static IEnumerable<ZDO> AllZDOs() => ObjectsById(ZDOMan.instance).Values.ToArray();

    // Entrance identity is world-wide. Snapshot only matches, never the whole world per repair.
    internal static List<ZDO> SavedByPrefab(int prefab) =>
        ObjectsById(ZDOMan.instance).Values.Where(obj => obj != null && obj.IsValid() && obj.GetPrefab() == prefab).ToList();

    // Local saved-sector lookup, including unloaded sectors. Queued deletions are being replaced
    // by this reset and must not suppress their replacements. No whole-world cache or scan.
    internal static bool HasRemainingPrefabNearZone(Vector2s zone, int prefab, float border)
    {
        HashSet<ZDOID>? pending = null;
        var center = ZoneSystem.GetZonePos(zone);
        for (var x = -1; x <= 1; ++x)
        for (var z = -1; z <= 1; ++z)
        {
            var zx = (int)zone.x + x;
            var zz = (int)zone.y + z;
            if (zx < short.MinValue || zx > short.MaxValue || zz < short.MinValue || zz > short.MaxValue) continue;
            foreach (var item in GetZDOs(new Vector2s(zx, zz)))
            {
                if (item.GetPrefab() != prefab) continue;
                var position = item.GetPosition();
                var dx = Math.Max(0, Math.Abs(position.x - center.x) - 32);
                var dz = Math.Max(0, Math.Abs(position.z - center.z) - 32);
                if (dx * dx + dz * dz > border * border) continue;
                pending ??= new HashSet<ZDOID>(PendingDestruction(ZDOMan.instance));
                if (!pending.Contains(item.m_uid)) return true;
            }
        }
        return false;
    }

    // DestroyZDO only queues IDs. Finish the group's queued deletions on the host before
    // releasing generation state; leave notifications queued for the normal bounded sender.
    public static void CompleteZoneDeletions(HashSet<Vector2s> zones, bool protectEpicLoot,
        bool protectEpicLootBounties, AlwaysProtectedObjects? alwaysProtected, ZoneDeletionPlan? plan = null)
    {
        var manager = ZDOMan.instance;
        var pending = new HashSet<ZDOID>(PendingDestruction(manager));
        var objects = zones.SelectMany(GetZDOs).Concat(plan?.Remaining() ?? Enumerable.Empty<ZDO>()).Distinct().ToArray();
        if (objects.Any(zdo => DeletionProtectionReason(zdo, protectEpicLoot, protectEpicLootBounties, alwaysProtected) != null))
            throw new InvalidOperationException("A protected object remains in a location zone group; regeneration was not enabled.");
        if (plan != null && objects.Any(zdo => !plan.Matches(zdo)))
            throw new InvalidOperationException("An unplanned or changed object remains in a location zone group; regeneration was not enabled.");
        var remaining = objects.Where(zdo => plan?.IsRetained(zdo) != true).Select(zdo => zdo.m_uid).Distinct().ToArray();
        // Validate the complete snapshot before native callbacks can run or pool ZDO objects.
        if (remaining.Any(id => !pending.Contains(id) || (plan != null && !plan.Contains(id))))
        {
            var error = new InvalidOperationException("Objects remain outside the native deletion queue; regeneration was not enabled.");
            plan?.RecordQueueFailure(error, remaining, pending);
            throw error;
        }
        foreach (var id in plan?.CompletionOrder(remaining) ?? remaining)
        {
            // A prior native callback may move or protect a later object in this snapshot.
            plan?.ValidateAttachmentForCompletion(id);
            if (ObjectsById(manager).TryGetValue(id, out var current) && current.IsValid() &&
                (!(plan?.InScope(current) ?? zones.Contains(ZoneSystem.GetZone(current.GetPosition()))) ||
                 (plan != null && !plan.Matches(current)) ||
                  plan?.MustRetain(current) == true ||
                 DeletionProtectionReason(current, protectEpicLoot, protectEpicLootBounties, alwaysProtected) != null))
                throw new InvalidOperationException("An object changed during location zone group deletion; regeneration was not enabled.");
            HandleDestroyed(manager, id);
        }
        if (zones.Any(zone => GetZDOs(zone).Any(zdo => plan?.IsRetained(zdo) != true || !plan.Matches(zdo)) || HasPendingZoneLoad(zone)) ||
            plan?.Remaining().Any(zdo => !plan.IsRetained(zdo) || !plan.Matches(zdo)) == true)
            throw new InvalidOperationException("Objects or pending loads appeared during location zone group deletion; regeneration was not enabled.");
        plan?.ValidateRetained();
    }

    // Group-local snapshot only. No persistent cache, global scan, forced deletion or generation release.
    internal sealed class ZoneDeletionPlan
    {
        // Only storage is reused within a ResetZones operation. Each unit captures its own
        // object identities, protection decisions, native queue and session.
        internal sealed class Workspace
        {
            private const int MaxReusableEntries = 2048;
            internal readonly List<ZDO> Sector = new();
            internal readonly Dictionary<ZDOID, Entry> Entries = new();
            internal readonly Stack<Entry> Free = new();

            internal Workspace? Release()
            {
                // A large group must not leave a large dictionary to clear for every later zone.
                if (Entries.Count > MaxReusableEntries || Sector.Capacity > MaxReusableEntries) return null;
                Sector.Clear();
                foreach (var entry in Entries.Values)
                {
                    entry.Object = null!;
                    entry.View = null;
                    Free.Push(entry);
                }
                Entries.Clear();
                return this;
            }
        }

        internal sealed class Entry
        {
            internal ZDO Object = null!;
            internal ZNetView? View;
            internal ZDOID Id, Spawned, AttachedTo;
            internal int Prefab;
            internal Vector3 Position;
            internal bool PendingBefore, Retained;
            internal string DeletePath = "not-attempted";
            internal int AttachmentDepth;
            internal bool DeletionStarted;
            internal void Initialize(ZDO zdo, HashSet<ZDOID>? pending, bool retained, bool zoneReset)
            {
                DeletePath = "not-attempted"; AttachmentDepth = 0; DeletionStarted = false;
                Object = zdo; Id = zdo.m_uid; Prefab = zdo.GetPrefab(); Position = zdo.GetPosition();
                if (zoneReset) SceneInstances(ZNetScene.instance).TryGetValue(zdo, out View);
                else View = null;
                Spawned = zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.Spawned);
                AttachedTo = zoneReset ? zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) : ZDOID.None;
                PendingBefore = pending?.Contains(Id) == true; Retained = retained;
            }
            internal bool Matches(ZDO zdo) => ReferenceEquals(Object, zdo) && zdo.m_uid == Id &&
                zdo.GetPrefab() == Prefab && zdo.GetPosition().Equals(Position) &&
                zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.Spawned) == Spawned;
        }

        private readonly HashSet<Vector2s> zones;
        private readonly bool epicLoot, bounties;
        private readonly AlwaysProtectedObjects? absolute;
        private readonly Dictionary<ZDOID, Entry> entries;
        private readonly Workspace? workspace;
        private readonly Func<ZDO, bool>? retain;
        private readonly HashSet<ZDO> additional;
        private readonly Func<ZDO, bool>? selection;
        private List<Entry>? attachments;
        private Func<ZDO, bool>? zoneFilter;
        private bool single, claimed;
        private Exception? ownershipFailure;
        private List<ZDOID> queue = null!;
        private List<ZDOID>.Enumerator queueBeforeClaims;
        private readonly ZDOMan manager = ZDOMan.instance;
        private readonly ZoneSystem world = ZoneSystem.instance;
        private readonly ZNetScene scene = ZNetScene.instance;
        private readonly ZNet network = ZNet.instance;
        private readonly long worldUid = ZNet.instance?.GetWorldUID() ?? 0;
        private readonly long sessionId = ZDOMan.GetSessionID();
        private HashSet<ZDOID> pendingAtCapture = null!;
        private Dictionary<Vector2s, ZoneSystem.LocationInstance>? locationsAtCapture;
        private bool allGeneratedAtCapture = true;
        private Exception? queueFailure;
        private ZDOID[] missing = Array.Empty<ZDOID>();
        private HashSet<ZDOID>? queueAtFailure;
        private readonly DateTime plannedUtc = DateTime.UtcNow;
        private DateTime executionUtc;
        internal string Stage { get; private set; } = "Plan";
        internal bool OwnershipRefused => ownershipFailure != null;
        internal ZoneDeletionPlan(HashSet<Vector2s> group, bool protectEpicLoot, bool protectBounties, AlwaysProtectedObjects? alwaysProtected,
            Func<ZDO, bool>? retainObject = null, IEnumerable<ZDO>? additionalObjects = null, Func<ZDO, bool>? selectObject = null,
            Workspace? workspace = null)
        {
            zones = new(group); epicLoot = protectEpicLoot; bounties = protectBounties; absolute = alwaysProtected;
            retain = retainObject; additional = new(additionalObjects ?? Enumerable.Empty<ZDO>()); selection = selectObject;
            this.workspace = workspace;
            entries = workspace?.Entries ?? new();
        }

        private Entry CaptureEntry(ZDO zdo, HashSet<ZDOID>? pending, bool retained)
        {
            var entry = workspace != null && workspace.Free.Count > 0 ? workspace.Free.Pop() : new Entry();
            entry.Initialize(zdo, pending, retained, selection == null);
            entries.Add(entry.Id, entry);
            return entry;
        }

        internal bool InScope(ZDO zdo) => additional.Contains(zdo) ||
            (zones.Contains(ZoneSystem.GetZone(zdo.GetPosition())) && (selection == null || selection(zdo)));

        // Keep the ordinary single-sector path on its original sector snapshot and native
        // deferred destruction. No copy of the server-wide pending queue on each zone.
        internal void CaptureSingle(Vector2s zone, List<ZDO> objects, Func<ZDO, bool>? canDelete)
        {
            single = true;
            zoneFilter = canDelete;
            CaptureGeneration(zone);
            foreach (var zdo in objects)
            {
                var current = zdo;
                while (current != null && current.IsValid() && !Contains(current.m_uid) &&
                    canDelete?.Invoke(current) != false && ProtectionReason(current) == null)
                {
                    var entry = CaptureEntry(current, null, false);
                    if (entry.AttachedTo != ZDOID.None)
                        throw new DungeonResetBlockedException($"Zone {zone} skipped before deletion: unindexed attachment {entry.Id}.");
                    if (ZoneSystem.GetZone(entry.Position) != zone) additional.Add(current);
                    if (entry.Spawned == ZDOID.None || !ObjectsById(manager).TryGetValue(entry.Spawned, out current)) break;
                }
            }
        }

        private void CaptureGeneration(Vector2s zone)
        {
            allGeneratedAtCapture &= IsGenerated(zone);
            if (world.m_locationInstances.TryGetValue(zone, out var location))
                (locationsAtCapture ??= new())[zone] = location;
        }

        private List<ZDO> ReadSnapshot(Vector2s zone) =>
            workspace == null ? GetZDOs(zone) : ReadSector(zone, workspace.Sector);

        internal void Capture() => CaptureSectors(null);

        internal void CaptureSectors(List<ZDO>? singleSector)
        {
            if (singleSector != null && zones.Count != 1) throw new ArgumentException("Expected one sector.", nameof(singleSector));
            var pending = pendingAtCapture = new HashSet<ZDOID>(PendingDestruction(manager));
            foreach (var zone in zones)
            {
                if (selection == null) CaptureGeneration(zone);
                var objects = singleSector ?? ReadSnapshot(zone);
                foreach (var zdo in objects) Capture(zdo, pending);
            }
            foreach (var zdo in additional) Capture(zdo, pending);
            Validate();
        }

        private void Capture(ZDO zdo, HashSet<ZDOID> pending)
        {
            if (!zdo.IsValid() || entries.ContainsKey(zdo.m_uid)) return;
            // For a radius reset, ordinary objects outside the circle remain by definition.
            var retained = !InScope(zdo) || retain?.Invoke(zdo) == true;
            var entry = CaptureEntry(zdo, pending, retained);
            if (entry.AttachedTo != ZDOID.None) (attachments ??= new()).Add(entry);
            // Include linked objects even if a mod has omitted them from the sector index; cycles terminate by ID.
            if (entry.Spawned != ZDOID.None && ObjectsById(ZDOMan.instance).TryGetValue(entry.Spawned, out var child) && InScope(child)) Capture(child, pending);
        }

        internal bool Contains(ZDOID id) => entries.ContainsKey(id);
        internal bool Matches(ZDO zdo) => entries.TryGetValue(zdo.m_uid, out var entry) && entry.Matches(zdo);
        internal bool MustRetain(ZDO zdo) => retain?.Invoke(zdo) == true;
        internal bool IsRetained(ZDO zdo) => entries.TryGetValue(zdo.m_uid, out var entry) && entry.Retained && entry.Matches(zdo) &&
            (!InScope(zdo) || retain?.Invoke(zdo) == true);
        internal void ValidateRetained()
        {
            foreach (var entry in entries.Values)
                if (entry.Retained && (!ObjectsById(ZDOMan.instance).TryGetValue(entry.Id, out var zdo) || !zdo.IsValid() || !IsRetained(zdo)))
                    throw new InvalidOperationException("A retained dungeon object changed during reset; regeneration was not enabled.");
        }
        internal IEnumerable<ZDO> Remaining()
        {
            foreach (var id in entries.Keys)
                if (ObjectsById(ZDOMan.instance).TryGetValue(id, out var zdo) && zdo.IsValid()) yield return zdo;
        }

        internal void Validate()
        {
            Stage = "Preflight";
            if (zones.Any(HasPendingZoneLoad)) throw new InvalidOperationException("A location zone group has a pending load before deletion.");
            var manager = ObjectsById(ZDOMan.instance);
            foreach (var entry in entries.Values)
                if (!manager.TryGetValue(entry.Id, out var current) || !current.IsValid() || !entry.Matches(current) ||
                    ProtectionReason(current) != null || (entry.Retained ? !IsRetained(current) : MustRetain(current)))
                    throw new InvalidOperationException("A location zone group object changed or is protected before deletion.");
            foreach (var zone in zones)
                foreach (var zdo in ReadSnapshot(zone))
                    if (!Matches(zdo)) throw new InvalidOperationException("An unplanned object appeared in a location zone group before deletion.");
        }

        private bool SameHostSession() =>
            network != null && ReferenceEquals(network, ZNet.instance) && network.IsServer() && !network.HaveStopped &&
            network.GetWorldUID() == worldUid && ZDOMan.GetSessionID() == sessionId &&
            ReferenceEquals(manager, ZDOMan.instance) && ReferenceEquals(world, ZoneSystem.instance) &&
            ReferenceEquals(scene, ZNetScene.instance);

        private bool UnchangedTarget(Entry entry, bool checkView = true) =>
            ObjectsById(manager).TryGetValue(entry.Id, out var current) && MatchesTarget(entry, current, checkView);

        private bool MatchesTarget(Entry entry, ZDO current, bool checkView = true)
        {
            if (!current.IsValid() ||
                !entry.Matches(current) || current.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) != entry.AttachedTo ||
                ProtectionReason(current) != null || (entry.Retained ? !IsRetained(current) :
                    !InScope(current) || MustRetain(current) || (single && zoneFilter?.Invoke(current) == false))) return false;
            if (!checkView) return true;
            SceneInstances(scene).TryGetValue(current, out var view);
            return ReferenceEquals(view, entry.View) &&
                (ReferenceEquals(view, null) || (view != null && IsNativeDestroyTarget(current, view)));
        }

        // Only full zone resets may claim an attachment. Never extend the deletion scope along a link.
        internal void ValidateZoneAttachments(Func<ZDO, bool>? canDelete)
        {
            zoneFilter = canDelete;
            if (attachments == null) return;
            foreach (var entry in attachments)
            {
                if (entry.Retained)
                {
                    if (!entries.TryGetValue(entry.AttachedTo, out var host) || host.Retained) continue;
                }
                else if (AttachmentInPlan(entry)) continue;
                throw new DungeonResetBlockedException($"Zone {ZoneSystem.GetZone(entry.Position)} skipped before deletion: unsafe attachment {entry.Id} -> {entry.AttachedTo}.");
            }
        }

        private bool AttachmentInPlan(Entry child)
        {
            if (!SameHostSession()) return false;
            var seen = new HashSet<ZDOID>();
            var entry = child;
            while (seen.Add(entry.Id))
            {
                // Native scene views are detached at queue time. Both ZDOs must still be live.
                if (entry.PendingBefore || entry.Retained || !zones.Contains(ZoneSystem.GetZone(entry.Position)) ||
                    !UnchangedTarget(entry, checkView: !claimed) || zoneFilter?.Invoke(entry.Object) == false)
                    return false;
                if (entry.AttachedTo == ZDOID.None)
                {
                    child.AttachmentDepth = seen.Count - 1;
                    return true;
                }
                if (!entries.TryGetValue(entry.AttachedTo, out entry)) return false;
            }
            return false;
        }

        // A mod's parent-destruction hook may detach and move children that are still alive.
        internal IEnumerable<ZDOID> CompletionOrder(ZDOID[] remaining) => attachments == null
            ? remaining : remaining.OrderByDescending(id => entries[id].AttachmentDepth);

        internal void ValidateAttachmentForCompletion(ZDOID id)
        {
            if (attachments == null) return;
            var entry = entries[id];
            if (entry.AttachedTo != ZDOID.None && (!entry.Object.IsOwner() || !AttachmentInPlan(entry)))
                throw new InvalidOperationException($"Attachment {id} changed before native deletion.");
        }

        // An ownership refusal is recoverable only before any scene teardown or native deletion.
        internal void ClaimZoneObjects()
        {
            Stage = "Ownership";
            if (!SameHostSession()) throw new InvalidOperationException("The host changed before zone ownership transfer.");
            queue = PendingDestruction(manager);
            queueBeforeClaims = queue.GetEnumerator();
            foreach (var entry in entries.Values)
            {
                if (entry.Retained) continue;
                var zdo = entry.Object;
                if (!UnchangedTarget(entry))
                    throw new InvalidOperationException($"Object {entry.Id} changed before zone ownership transfer.");
                entry.DeletePath = "SetOwner";
                if (entry.AttachedTo != ZDOID.None) ClaimAttachment(entry);
                else zdo.SetOwner(sessionId);
                if (!zdo.IsOwner() || zdo.GetOwner() != sessionId)
                {
                    ownershipFailure = new InvalidOperationException($"Server could not obtain ownership of {entry.Id} (prefab hash {entry.Prefab}) before deletion.");
                    throw ownershipFailure;
                }
            }
            if (!SameHostSession() || !QueueUnchanged())
                throw new InvalidOperationException("The host or deletion queue changed during zone ownership transfer.");
            // Later ownership hooks can invalidate an earlier target. Recheck before the first deletion.
            foreach (var entry in entries.Values)
                if (!UnchangedTarget(entry) || (!entry.Retained && (!entry.Object.IsOwner() || entry.Object.GetOwner() != sessionId)))
                    throw new InvalidOperationException($"Object {entry.Id} changed during zone ownership transfer.");
            claimed = true;
        }

        // List enumerators detect edits even if a hook restores the old count. This avoids copying
        // the potentially large pending queue for each ordinary zone.
        private bool QueueUnchanged()
        {
            if (!ReferenceEquals(queue, PendingDestruction(manager))) return false;
            try { queueBeforeClaims.MoveNext(); return true; }
            catch (InvalidOperationException) { return false; }
        }

        private void ClaimAttachment(Entry entry)
        {
            var zdo = entry.Object;
            if (!AttachmentInPlan(entry))
                throw new InvalidOperationException($"Attachment {entry.Id} changed before ownership transfer.");
            zdo.SetOwner(sessionId);
            if (!AttachmentInPlan(entry))
                throw new InvalidOperationException($"Attachment {entry.Id} changed during ownership transfer.");
            if (!zdo.IsOwner())
            {
                // An attachment mod can redirect SetOwner. Retry once on this object only.
                zdo.SetOwnerInternal(sessionId);
                if (!AttachmentInPlan(entry) || (zdo.IsOwner() && zdo.GetOwner() != sessionId))
                    throw new InvalidOperationException($"Could not safely claim attached object {entry.Id} for deletion.");
                if (!zdo.IsOwner()) return;
                // Match the server-side revision and save bookkeeping of SetOwner.
                zdo.OwnerRevision++;
                manager.SetDirtySector(zdo);
            }
        }

        private bool WithinPlan(ZDO zdo) => entries.TryGetValue(zdo.m_uid, out var entry) && !entry.Retained &&
            entry.Matches(zdo) && InScope(zdo) && !MustRetain(zdo) && (!single || zoneFilter?.Invoke(zdo) != false);

        internal bool BeginDeletion(ZDO zdo)
        {
            var entry = entries[zdo.m_uid];
            if (!claimed)
            {
                // Radius-only resets keep their original per-object ownership policy.
                entry.DeletePath = "SetOwner";
                zdo.SetOwner(ZDOMan.GetSessionID());
                return true;
            }
            if (entry.DeletionStarted) return false;
            entry.DeletionStarted = true;
            if (!zdo.IsOwner() || !UnchangedTarget(entry))
                throw new InvalidOperationException($"Object {entry.Id} changed after preflight.");
            return true;
        }

        internal void Deleting(ZDO zdo, string path)
        {
            if (!WithinPlan(zdo) || ProtectionReason(zdo) != null || (claimed && !zdo.IsOwner()))
                throw new InvalidOperationException("A planned object changed during location zone group deletion.");
            entries[zdo.m_uid].DeletePath = path;
        }

        // Ordinary zones defer final destruction to the native sender. Confirm the request
        // was accepted before dropping generation state, even for an unloaded object.
        internal void CheckQueued(ZDOID id, int start)
        {
            if (single && ObjectsById(manager).TryGetValue(id, out var live) && live.IsValid() &&
                (start >= queue.Count || queue.IndexOf(id, start) < 0))
                throw new InvalidOperationException($"Object {id} was not queued for deletion. Zone regeneration was not enabled.");
        }

        internal void Delete()
        {
            Stage = "Delete";
            executionUtc = DateTime.UtcNow;
            Func<ZDO, bool>? withinPlan = null;
            foreach (var entry in entries.Values)
            {
                if (entry.Retained) continue;
                if (entry.DeletionStarted) continue;
                if (!ObjectsById(ZDOMan.instance).TryGetValue(entry.Id, out var current) || !current.IsValid())
                {
                    if (single) throw new InvalidOperationException($"Object {entry.Id} disappeared during zone deletion.");
                    continue;
                }
                // No owner change, scene teardown or child recursion can run between this live
                // check and DestroyZDO. Recheck each target after the previous native callback.
                if (claimed && ReferenceEquals(entry.View, null) && entry.Spawned == ZDOID.None && entry.AttachedTo == ZDOID.None)
                {
                    if (!ReferenceEquals(manager, ZDOMan.instance) || !ReferenceEquals(scene, ZNetScene.instance) ||
                        !MatchesTarget(entry, current) || !current.IsOwner())
                        throw new InvalidOperationException($"Object {entry.Id} changed after preflight.");
                    entry.DeletionStarted = true;
                    entry.DeletePath = "ZDOMan.DestroyZDO";
                    var start = PendingDestruction(manager).Count;
                    manager.DestroyZDO(current);
                    CheckQueued(entry.Id, start);
                    continue;
                }
                if (!entry.Matches(current)) throw new InvalidOperationException("A planned object was replaced during location zone group deletion.");
                if (retain?.Invoke(current) == true) throw new InvalidOperationException("A planned object became retained during reset; regeneration was not enabled.");
                RemoveZDO(current, null, epicLoot, bounties, absolute, withinPlan ??= WithinPlan, this);
                if (single && !entry.DeletionStarted)
                    throw new InvalidOperationException($"Object {entry.Id} was excluded during zone deletion.");
            }
            Stage = "PostDelete";
            if (!single) CompleteZoneDeletions(zones, epicLoot, bounties, absolute, this);
        }

        private string? ProtectionReason(ZDO zdo) => DeletionProtectionReason(zdo, epicLoot, bounties, absolute);

        // Keep the exact failing IDs and pending snapshot. Reporting must not pick up intentionally
        // retained objects or inspect mutable/poolable ZDOs to reconstruct a missing object's identity.
        internal void RecordQueueFailure(Exception error, ZDOID[] remaining, HashSet<ZDOID> pending)
        {
            queueFailure = error;
            queueAtFailure = pending;
            missing = remaining.Where(id => !pending.Contains(id) || !Contains(id)).ToArray();
        }

        internal bool CanIsolate(Exception error, HashSet<Vector2s> surface)
        {
            bool refused = ReferenceEquals(error, ownershipFailure);
            if ((!refused && !ReferenceEquals(error, queueFailure)) || selection != null || additional.Count != 0 ||
                !allGeneratedAtCapture || !zones.SetEquals(surface) || !SameHostSession()) return false;

            var pending = new HashSet<ZDOID>(PendingDestruction(manager));
            if (refused)
            {
                if (!QueueUnchanged() || pending.Overlaps(entries.Keys) || (!single && !pending.SetEquals(pendingAtCapture))) return false;
            }
            else if (!pending.SetEquals(queueAtFailure!) || !pendingAtCapture.IsSubsetOf(pending) ||
                     pending.Any(id => !pendingAtCapture.Contains(id) && !Contains(id))) return false;
            foreach (var zone in zones)
            {
                if (!IsGenerated(zone) || HasPendingZoneLoad(zone) || (TryGetRoot(zone, out _) && !world.IsZoneLoaded(zone))) return false;
                var hasLocation = world.m_locationInstances.TryGetValue(zone, out var current);
                if (locationsAtCapture != null && locationsAtCapture.TryGetValue(zone, out var original))
                {
                    if (!hasLocation || current.m_placed != original.m_placed || !current.m_position.Equals(original.m_position) ||
                        !ReferenceEquals(current.m_location, original.m_location)) return false;
                }
                else if (hasLocation) return false;
                if (GetZDOs(zone).Any(zdo => !Matches(zdo))) return false;
            }
            var objects = ObjectsById(manager);
            foreach (var entry in entries.Values)
            {
                if (!zones.Contains(ZoneSystem.GetZone(entry.Position)) ||
                    (entry.Spawned != ZDOID.None && !Contains(entry.Spawned))) return false;
                if (refused)
                {
                    if (!UnchangedTarget(entry)) return false;
                    continue;
                }
                var live = objects.TryGetValue(entry.Id, out var zdo) && zdo.IsValid();
                if (!live && entry.Object.IsValid()) return false;
                if (entry.Retained)
                {
                    if (!live || pending.Contains(entry.Id) || !IsRetained(zdo!) || ProtectionReason(zdo!) != null) return false;
                }
                else
                {
                    if (entry.DeletePath is not ("ZDOMan.DestroyZDO" or "ZNetScene.Destroy") ||
                        (live && (!entry.Matches(zdo!) || !zdo!.IsOwner() || MustRetain(zdo) || ProtectionReason(zdo) != null))) return false;
                    if (live && SceneInstances(scene).TryGetValue(zdo!, out var view) && view != null &&
                        !IsNativeDestroyTarget(zdo!, view)) return false;
                }
            }
            return refused || missing.All(id => entries.TryGetValue(id, out var entry) && !entry.Retained &&
                !pending.Contains(id) && objects.TryGetValue(id, out var zdo) && zdo.IsValid() && entry.Matches(zdo));
        }

        internal bool ReportFailure(Action<string> warn, string runId, Vector2s anchor, bool grouped, Exception error)
        {
            try
            {
                const int limit = 8;
                if (ReferenceEquals(error, ownershipFailure))
                {
                    warn($"Zone ownership refused: runId={runId}; anchor={anchor}; sectors=[{string.Join(",", zones)}]; generationReleased=false; {error.Message}");
                    return true;
                }
                if (ReferenceEquals(error, queueFailure))
                {
                    warn($"Zone reset residue: runId={runId}; phase={Stage}; unit={(grouped ? "group" : "single")}; anchor={anchor}; " +
                        $"sectors=[{string.Join(",", zones)}]; residual={missing.Length}; mutation=possible; generationReleased=false");
                    foreach (var id in missing.Take(limit))
                    {
                        if (!entries.TryGetValue(id, out var entry))
                        {
                            warn($"Zone reset object: id={id}; planned=false; pendingNow={queueAtFailure!.Contains(id)}");
                            continue;
                        }
                        var name = "unknown";
                        try { name = scene.GetPrefab(entry.Prefab)?.name ?? name; }
                        catch { /* The planned prefab hash remains available. */ }
                        var localOwner = "unknown";
                        var sceneTarget = "unknown";
                        try
                        {
                            if (ReferenceEquals(manager, ZDOMan.instance) && ReferenceEquals(scene, ZNetScene.instance) &&
                                ObjectsById(manager).TryGetValue(id, out var live) && live.IsValid() && entry.Matches(live))
                            {
                                localOwner = live.IsOwner() ? "true" : "false";
                                sceneTarget = SceneInstances(scene).TryGetValue(live, out var mapped) && mapped != null
                                    ? (IsNativeDestroyTarget(live, mapped) ? "matches" : "mismatch") : "absent";
                            }
                        }
                        catch { /* Still report the original ID and plan data if live inspection fails. */ }
                        warn($"Zone reset object: id={id}; prefab={name}; hash={entry.Prefab}; plannedPosition={entry.Position}; " +
                            $"zone={ZoneSystem.GetZone(entry.Position)}; retainedAtPlan={entry.Retained}; pendingBefore={entry.PendingBefore}; " +
                            $"pendingNow={queueAtFailure!.Contains(id).ToString().ToLowerInvariant()}; deletePath={entry.DeletePath}; localOwnerNow={localOwner}; sceneTargetNow={sceneTarget}");
                    }
                    if (missing.Length > limit) warn($"Zone reset diagnostics: {missing.Length - limit} additional objects omitted.");
                    return true;
                }
                var label = grouped ? "Location group" : "Zone";
                warn($"{label} stopped: runId={runId}; phase={Stage}; anchor={anchor}; error={error.Message}");
                var managerObjects = ObjectsById(ZDOMan.instance);
                var pending = new HashSet<ZDOID>(PendingDestruction(ZDOMan.instance));
                var current = new Dictionary<ZDOID, ZDO>();
                foreach (var zdo in zones.SelectMany(GetZDOs)) current[zdo.m_uid] = zdo;
                foreach (var entry in entries.Values)
                    if (managerObjects.TryGetValue(entry.Id, out var zdo)) current[entry.Id] = zdo;
                var locations = zones.Where(zone => ZoneSystem.instance.m_locationInstances.ContainsKey(zone)).Take(limit)
                    .Select(zone => ZoneSystem.instance.m_locationInstances[zone].m_location)
                    .Select(location => location != null && NativePlacement.IsValidLocationPrefab(location) ? location.m_prefab.name : "unknown");
                warn($"{label} state: locations={string.Join(",", locations)}; " +
                    $"sectors={zones.Count} [{string.Join(",", zones.Take(16))}]; omittedSectors={Math.Max(0, zones.Count - 16)}; plannedUtc={plannedUtc:O}; executionUtc={(executionUtc == default ? "not-started" : executionUtc.ToString("O"))}; " +
                    $"planned={entries.Count}; residual={current.Count}; plannedAbsentOrInvalid={entries.Keys.Count(id => !managerObjects.TryGetValue(id, out var item) || !item.IsValid())}; detailLimit={limit}");
                var shown = current.Where(pair => !entries.TryGetValue(pair.Key, out var entry) || !entry.Matches(pair.Value) ||
                     ProtectionReason(pair.Value) != null || (!IsRetained(pair.Value) && !pending.Contains(pair.Key))).ToArray();
                foreach (var pair in shown.Take(limit))
                {
                    var zdo = pair.Value;
                    entries.TryGetValue(pair.Key, out var entry);
                    var hash = zdo.GetPrefab();
                    var name = ZNetScene.instance.GetPrefab(hash)?.name ?? "unknown";
                    var inDictionary = managerObjects.TryGetValue(pair.Key, out var resolved) && ReferenceEquals(resolved, zdo);
                    var inScene = SceneInstances(ZNetScene.instance).TryGetValue(zdo, out var view) && view != null;
                    var protection = ProtectionReason(zdo);
                    var exclusion = entry == null ? "unplanned" : !entry.Matches(zdo) ? "changed" : protection != null ? "protected" :
                        !pending.Contains(pair.Key) ? "not-queued" : "queued-native-deletion";
                    warn($"{label} object: id={pair.Key}; prefab={name}; hash={hash}; position={zdo.GetPosition()}; zone={ZoneSystem.GetZone(zdo.GetPosition())}; " +
                        $"valid={zdo.IsValid()}; dictionary={inDictionary}; scene={inScene}; planned={entry != null}; inScope={zones.Contains(ZoneSystem.GetZone(zdo.GetPosition()))}; protection={protection ?? "none"}; exclusion={exclusion}; " +
                        $"spawned={zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.Spawned)}; deletePath={entry?.DeletePath ?? "not-planned"}; " +
                        $"pendingBefore={entry?.PendingBefore.ToString() ?? "unknown"}; pendingNow={pending.Contains(pair.Key)}; newSincePlan={entry == null}");
                }
                if (shown.Length > limit) warn($"{label} diagnostics: {shown.Length - limit} additional objects omitted.");
                return true;
            }
            catch { return false; /* Diagnostics must never replace the original failure or unblock regeneration. */ }
        }
    }

    /// <summary>Appends occupied host-world zones; the caller owns their lifetime for one maintenance run.</summary>
    public static void CollectPlayerZones(HashSet<Vector2s> zones)
    {
        if (zones == null) throw new ArgumentNullException(nameof(zones));
        var network = ZNet.instance;
        if (network == null || !network.IsServer() || network.HaveStopped) return;

        var local = Player.m_localPlayer;
        if (!network.IsDedicated() && local != null) TryAddPlayerZone(zones, local.transform.position);

        var manager = ZDOMan.instance;
        var objects = manager == null ? null : ObjectsById(manager);
        foreach (var peer in network.GetPeers())
        {
            if (peer == null || peer.m_server || !peer.IsReady() || peer.m_socket == null || !peer.m_socket.IsConnected()) continue;
            if (peer.m_characterID != ZDOID.None && objects != null &&
                objects.TryGetValue(peer.m_characterID, out var character) && character != null && character.IsValid() &&
                TryAddPlayerZone(zones, character.GetPosition())) continue;

            // Native PeerInfo establishes this reference before marking the peer ready. It is
            // updated independently of public map visibility and also covers loading/respawning.
            TryAddPlayerZone(zones, peer.GetRefPos());
        }
    }

    private static bool TryAddPlayerZone(HashSet<Vector2s> zones, Vector3 position)
    {
        if (float.IsNaN(position.x) || float.IsInfinity(position.x) ||
            float.IsNaN(position.y) || float.IsInfinity(position.y) ||
            float.IsNaN(position.z) || float.IsInfinity(position.z)) return false;
        // Match the native coordinate conversion's float intermediate before its short conversion.
        // Invalid or overflowing coordinates must never turn into an invented origin/edge zone.
        var x = (float)(((double)position.x + 32.0) / 64.0);
        var z = (float)(((double)position.z + 32.0) / 64.0);
        if (Math.Floor(x) < short.MinValue || Math.Floor(x) > short.MaxValue ||
            Math.Floor(z) < short.MinValue || Math.Floor(z) > short.MaxValue) return false;
        zones.Add(ZoneSystem.GetZone(position));
        return true;
    }

    public static void RemoveZDO(ZDO zdo) => RemoveZDO(zdo, true, false);

    public static void RemoveZDO(ZDO zdo, bool protectEpicLoot, bool protectEpicLootBounties) =>
        RemoveZDO(zdo, protectEpicLoot, protectEpicLootBounties, null);

    public static void RemoveZDO(ZDO zdo, bool protectEpicLoot, bool protectEpicLootBounties, AlwaysProtectedObjects? alwaysProtected) =>
        RemoveZDO(zdo, protectEpicLoot, protectEpicLootBounties, alwaysProtected, null);

    public static void RemoveZDO(ZDO zdo, bool protectEpicLoot, bool protectEpicLootBounties, AlwaysProtectedObjects? alwaysProtected,
        Func<ZDO, bool>? withinScope) =>
        RemoveZDO(zdo, null, protectEpicLoot, protectEpicLootBounties, alwaysProtected, withinScope);

    private static void RemoveZDO(ZDO zdo, HashSet<ZDOID>? visited, bool protectEpicLoot, bool protectEpicLootBounties, AlwaysProtectedObjects? alwaysProtected,
        Func<ZDO, bool>? withinScope, ZoneDeletionPlan? plan = null)
    {
        if (zdo == null || !zdo.IsValid() || (withinScope != null && !withinScope(zdo)) ||
            DeletionProtectionReason(zdo, protectEpicLoot, protectEpicLootBounties, alwaysProtected) != null) return;
        if (visited != null && !visited.Add(zdo.m_uid)) return;
        var manager = ZDOMan.instance;
        if (plan != null)
        {
            if (SceneInstances(ZNetScene.instance).TryGetValue(zdo, out var mapped) && mapped != null &&
                !IsNativeDestroyTarget(zdo, mapped))
                throw new InvalidOperationException($"Scene view for planned ZDO {zdo.m_uid} has a different native destruction target.");
            if (!plan.BeginDeletion(zdo)) return;
        }
        else zdo.SetOwner(ZDOMan.GetSessionID());
        var spawned = zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.Spawned);
        if (spawned != ZDOID.None && ObjectsById(manager).TryGetValue(spawned, out var child) && child != zdo)
        {
            // A corrupt/modded connection cycle must not recurse forever while cleaning a zone.
            visited ??= new HashSet<ZDOID> { zdo.m_uid };
            RemoveZDO(child, visited, protectEpicLoot, protectEpicLootBounties, alwaysProtected, withinScope, plan);
        }
        if (!zdo.IsValid()) return;
        var scene = ZNetScene.instance;
        var id = zdo.m_uid;
        var start = plan != null ? PendingDestruction(manager).Count : 0;
        if (SceneInstances(scene).TryGetValue(zdo, out var view) && view != null)
        {
            plan?.Deleting(zdo, "ZNetScene.Destroy");
            if (plan != null && !IsNativeDestroyTarget(zdo, view))
                throw new InvalidOperationException($"Scene view for planned ZDO {zdo.m_uid} changed before native destruction.");
            scene.Destroy(view.gameObject);
        }
        else
        {
            plan?.Deleting(zdo, "ZDOMan.DestroyZDO");
            manager.DestroyZDO(zdo);
        }
        plan?.CheckQueued(id, start);
    }

    // ZNetScene.Destroy(GameObject) gets the first ZNetView on that GameObject.
    // The instance dictionary alone cannot identify the native target in the presence of extra views.
    private static bool IsNativeDestroyTarget(ZDO zdo, ZNetView mapped)
    {
        var actual = mapped.gameObject.GetComponent<ZNetView>();
        return actual != null && ReferenceEquals(actual, mapped) && ReferenceEquals(actual.GetZDO(), zdo);
    }

    internal static string? DeletionProtectionReason(ZDO zdo, bool protectEpicLoot, bool protectEpicLootBounties,
        AlwaysProtectedObjects? alwaysProtected)
    {
        if (IsPlayer(zdo)) return "player";
        if (alwaysProtected?.IsProtectedObject(zdo) == true) return "absolute-or-PoV";
        if (JotunInvasionProtection.IsProtectedObject(zdo)) return "jotun-objective";
        if (EpicLootProtection.IsProtectedObject(zdo, protectEpicLoot, protectEpicLootBounties)) return "epicloot";
        return null;
    }

    private static bool IsPlayer(ZDO zdo)
    {
        if (zdo.GetPrefab() == PlayerPrefab) return true;
        var local = Player.m_localPlayer;
        if (local != null && local.GetZDOID() == zdo.m_uid) return true;
        var network = ZNet.instance;
        if (network == null) return false;
        var id = zdo.m_uid;
        var players = network.GetPlayerList();
        for (var i = 0; i < players.Count; i++)
            if (players[i].m_characterID == id) return true;
        var peers = network.GetPeers();
        for (var i = 0; i < peers.Count; i++)
            if (peers[i].m_characterID == id) return true;
        return false;
    }

    private static void EnsureLoadWorld()
    {
        var current = ZoneSystem.instance;
        if (ReferenceEquals(current, _loadWorld)) return;
        OwnedLoads.Clear();
        DeferredReleases.Clear();
        _loadWorld = current;
    }

    public static string DescribeZoneLoad(Vector2s zone)
    {
        var world = ZoneSystem.instance;
        var hasRoot = TryGetRoot(zone, out _);
        var loading = LoadingObjects(world);
        var count = loading.TryGetValue(zone, out var objects) ? objects.Count : 0;
        return $"root={hasRoot}, loaded={world.IsZoneLoaded(zone)}, loadingObjects={count}";
    }

    public static void PokeZone(Vector2s zone)
    {
        EnsureLoadWorld();
        var world = ZoneSystem.instance;
        if (world.IsZoneLoaded(zone)) return;
        // A root that already exists may still be loading for a player. FreshWorld does not own it.
        var hadRoot = TryGetRoot(zone, out _);
        PokeLocalZone(world, zone);
        if (!hadRoot && TryGetRoot(zone, out var createdRoot))
        {
            OwnedLoads[zone] = createdRoot;
            DeferredReleases.Remove(zone);
        }
    }

    public static void ReleaseZone(Vector2s zone, Func<ZDO, bool>? retainObject = null)
    {
        EnsureLoadWorld();
        if (!OwnedLoads.TryGetValue(zone, out var ownedRoot)) return;
        // Native streaming can replace a root before a deferred release is polled.
        if (!TryGetRoot(zone, out var root) || !ReferenceEquals(root, ownedRoot))
        {
            OwnedLoads.Remove(zone);
            DeferredReleases.Remove(zone);
            return;
        }
        // Give retained dungeon controllers back to native streaming, including pending roots.
        // Do this before scheduling deferred cleanup, so no run-local predicate outlives its owner.
        if (retainObject != null && (!ZoneSystem.instance.IsZoneLoaded(zone) || GetZDOs(zone).Any(retainObject)))
        {
            OwnedLoads.Remove(zone);
            DeferredReleases.Remove(zone);
            return;
        }
        // LocationProxy and DungeonGenerator unregister their loads during their own lifecycle.
        // Removing their root before that work finishes can interrupt asset spawning and zone readiness.
        if (!ZoneSystem.instance.IsZoneLoaded(zone))
        {
            DeferredReleases.Add(zone);
            return;
        }
        OwnedLoads.Remove(zone);
        DeferredReleases.Remove(zone);
        var objects = GetZDOs(zone);
        // A player can arrive while a manually poked zone is loading. Hand it back to normal streaming.
        if (objects.Any(zdo => zdo != null && zdo.IsValid() && IsPlayer(zdo))) return;
        var scene = ZNetScene.instance;
        var instances = SceneInstances(scene);
        foreach (var zdo in objects)
        {
            if (!instances.TryGetValue(zdo, out var view)) continue;
            if (view != null)
            {
                var go = view.gameObject;
                if (view.GetZDO() != null) view.ResetZDO();
                // Unspawn the scene object while retaining its network/world record.
                UnityEngine.Object.Destroy(go);
            }
            instances.Remove(zdo);
        }
        RemoveRoot(zone);
    }

    public static int ProcessDeferredReleases()
    {
        if (DeferredReleases.Count == 0) return 0;
        EnsureLoadWorld();
        if (ZNetScene.instance == null || ZDOMan.instance == null) return 0;
        var released = 0;
        foreach (var zone in DeferredReleases.ToArray())
        {
            if (!ZoneSystem.instance.IsZoneLoaded(zone) && TryGetRoot(zone, out _)) continue;
            ReleaseZone(zone);
            if (!DeferredReleases.Contains(zone)) released++;
        }
        return released;
    }

    // Raw destruction notifications may outlive the coroutine; do not remove their batching patch early.
    internal static bool HasPendingMaintenanceCleanup
    {
        get
        {
            EnsureLoadWorld();
            return DeferredReleases.Count != 0 || OwnedLoads.Count != 0 ||
                (ZDOMan.instance != null && PendingDestruction(ZDOMan.instance).Count != 0);
        }
    }

    // Admission-only: pending destruction notifications are safe to drain during consumer work,
    // but our deferred root/view removal must finish before another generator owns the world.
    internal static bool HasPendingZoneCleanup
    {
        get { EnsureLoadWorld(); return DeferredReleases.Count != 0 || OwnedLoads.Count != 0; }
    }

    public static bool TryGetRoot(Vector2s zone, out GameObject root)
    {
        var roots = (IDictionary)(ZoneRoots.GetValue(ZoneSystem.instance)
            ?? throw new InvalidOperationException("The zone root registry is not ready."));
        if (roots.Contains(zone) && RootObject.GetValue(roots[zone]) is GameObject value && value != null)
        {
            root = value;
            return true;
        }
        root = null!;
        return false;
    }

    public static void RemoveGeneratedZone(Vector2s zone)
    {
        EnsureLoadWorld();
        GeneratedZones(ZoneSystem.instance).Remove(zone);
        OwnedLoads.Remove(zone);
        DeferredReleases.Remove(zone);
        RemoveRoot(zone);
    }

    private static void RemoveRoot(Vector2s zone)
    {
        var world = ZoneSystem.instance;
        var roots = (IDictionary)(ZoneRoots.GetValue(world)
            ?? throw new InvalidOperationException("The zone root registry is not ready."));
        if (TryGetRoot(zone, out var root)) UnityEngine.Object.Destroy(root);
        roots.Remove(zone);
        // LocationProxy owns its loading registration. Unity dispatches OnDestroy later; removing
        // the bucket here breaks its strict UnsetLoadingInZone lookup (and can lose a new proxy).
    }

    public static void RecalculateTerrain()
    {
        var maps = (List<Heightmap>)(Heightmaps.GetValue(null)
            ?? throw new InvalidOperationException("The heightmap registry is not ready."));
        foreach (var map in maps.ToArray())
        {
            if (map == null) continue;
            HeightmapBuildData.SetValue(map, null);
            map.Poke(1, false);
        }
    }

    // Adapted from Upgrade World's deletion batching. Sending enormous destruction packets can crash
    // clients; limiting each update is required even after a maintenance coroutine has completed.
    [HarmonyPatch(typeof(ZDOMan), "SendDestroyed")]
    private static class DestroyBatchPatch
    {
        private const int MaxPerPacket = 10000;
        [HarmonyPrefix]
        private static bool Prefix(ZDOMan __instance)
        {
            var pending = PendingDestruction(__instance);
            if (pending.Count < MaxPerPacket) return true;
            var package = new ZPackage();
            package.Write(MaxPerPacket);
            for (var i = 0; i < MaxPerPacket; i++) package.Write(pending[i]);
            pending.RemoveRange(0, MaxPerPacket);
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, "DestroyZDO", package);
            return false;
        }
    }
}
