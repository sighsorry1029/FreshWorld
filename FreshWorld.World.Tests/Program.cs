using System.Reflection;
using FreshWorld.Backend;
using FreshWorld.Runtime;
using BepInEx.Configuration;
using FreshWorld.Configuration;
using FreshWorld.Engine;
using UnityEngine;

var tests = new (string Name, Action Body)[]
{
    ("single-zone retention plans preserve existing deletion exclusions", DungeonScopeRegressions.SingleExclusion),
    ("OH discovery skips unnamed invalid registrations and still finds a later entrance", DungeonScopeRegressions.OhInvalidRegistration),
    ("OH skips an unnamed placed location while preserving the nearby dungeon", DungeonScopeRegressions.OhInvalidPlacedLocation),
    ("OH rejects a named entrance with an unreadable prefab", DungeonScopeRegressions.OhUnreadableEntrance),
    ("removed OH preserves tagged content and stops before an unresolved placed entrance", DungeonScopeRegressions.OhMissingOwner),
    ("OH resets full sky contents without releasing neighboring ground", DungeonScopeRegressions.OhReset),
    ("OH foreign interiors and outlying pack members survive ground resets", DungeonScopeRegressions.OhRetain),
    ("OH skips an interior containing a PoV run's linked chest", DungeonScopeRegressions.OhPovOverlap),
    ("OH rotated room corners do not own unrelated elevated objects", DungeonScopeRegressions.OhRotation),
    ("OH protection and invalid metadata reject before mutations", DungeonScopeRegressions.OhBlocked),
    ("OH new extra-sector residue prevents regeneration", DungeonScopeRegressions.OhResidue),
    ("retention becoming active during destruction prevents later deletions", DungeonScopeRegressions.LateRetention),
    ("retained dungeon objects cannot bypass player or absolute protection", DungeonScopeRegressions.StrongProtection),
    ("retained scenes and pending loads return to normal streaming", DungeonScopeRegressions.Release),
    ("PoV custom vertical layouts are rejected before world mutation", DungeonScopeRegressions.PovLayout),
    ("PoV dungeon entrances and personal sessions survive without marker settings", PovDungeonRegressions.Entries),
    ("PoV sky objects survive same-sector ground and vanilla sky deletion", PovDungeonRegressions.Footprints),
    ("PoV map and legacy states preserve active progress and open rewards", PovDungeonRegressions.States),
    ("PoV linked objects and completed controllers remain owned by PoV", PovDungeonRegressions.LinksAndLifetime),
    ("PoV graves and same-frame relaunch retain objects without freezing ground", PovDungeonRegressions.RecoveryAndRelaunch),
    ("PoV live registries see new and replaced same-frame controllers with bounded getter calls", PovDungeonRegressions.LateLiveRuns),
    ("PoV unknown dungeon data stops before world mutation", PovDungeonRegressions.InvalidData),
    ("PoV initial object classification reuses its snapshot without repeated terminal sector scans", PovDungeonRegressions.SnapshotCost),
    ("PoV altars are absolute objectives without Piece creator or configured entries", PovAltars),
    ("PoV protection switches are independent and explicit absolute entries still win", PovSwitches),
    ("PoV merchants protect only their current sectors and native departure remains available", PovMerchants),
    ("PoV treasure protection tracks dispensing and retains observations only for this run", PovTreasure),
    ("PoV Halls repair preserves entrance identity metadata and existing sessions", PovGateRepair),
    ("PoV handles seated gates while FreshWorld still restores a missing altar", PovSeatedGateRepair),
    ("PoV Halls repairs two generated sites remotely, skips five unexplored sites and is repeatable", HallsRemoteRepair),
    ("PoV Halls recovers a missing world key without moving an existing gate", HallsMissingKey),
    ("PoV Halls refuses legacy fallback when modern prefabs are missing", HallsMissingPrefabs),
    ("PoV Halls reports conflicting live entrances without rewriting either store", HallsConflictingGates),
    ("PoV Halls rejects ambiguous records, ungenerated ground and unavailable placement APIs", HallsRejected),
    ("PoV Halls searches past blocked ground and replaces a stale coordinate record", HallsExpandedRepair),
    ("PoV Halls cannot load an ungenerated candidate even when the planned site is generated", HallsUnexploredNeighbor),
    ("PoV Halls skips retired or deferred sites even with a surviving record", HallsRetired),
    ("PoV Halls respects inactive wards, player builds, tombstones and configured protection", HallsProtected),
    ("PoV Halls keeps the whole seat on generated terrain and reuses existing loads", HallsFootprint),
    ("PoV Halls sweeps generated land if ordinary PoV samples yield no candidate", HallsSweep),
    ("PoV Halls uses the loaded seat and reports blocked candidates", HallsLoaded),
    ("PoV Halls automatically replaces the assigned dungeon only after nearby placement fails", HallsReplace),
    ("PoV Halls never replaces a dungeon for a different, free or first-generation site", HallsWrongSite),
    ("PoV Halls can move off a wet dungeon center within the existing location", HallsWetCenter),
    ("PoV Halls keeps the original dungeon on failed preflight or changed state", HallsReplaceDenied),
    ("PoV Halls aborts the batch on an unverified replacement after deletion", HallsReplaceInterrupted),
    ("PoV Halls reports blocked sites and incomplete seats without duplicate attempts", HallsPlacementFailure),
    ("PoV Halls rechecks the site and gate after save and terrain callbacks", HallsRaces),
    ("PoV Halls releases its temporary loads on cancellation", HallsCancel),
    ("PoV Halls repair refuses incomplete duplicate conflicting or unplaced records", PovGateInvalid),
    ("PoV Halls repair rechecks identity and metadata after saving and placement hooks", PovGateRaces),
    ("PoV Halls metadata failure removes only the newly created entrance", PovGateFailure),
    ("PoV repair restores only missing records without loading zones and is repeatable", PovRepair),
    ("PoV repair skips rounded existing positions nearby altars overlapping and invalid records", PovRepairAmbiguity),
    ("PoV repair rejects missing contracts data or prefab before mutation", PovRepairUnavailable),
    ("PoV repair stops on refused or failed saves without objects or event leaks", PovRepairSaveFailure),
    ("PoV repair rechecks record removal and inactive object arrival after saving", PovRepairSaveRace),
    ("PoV repair rechecks after height hooks and waits for a later save or pause", PovRepairPlacementRace),
    ("PoV repair cancels during save and on subsystem replacement", PovRepairCancellation),
    ("PoV creation failure removes only the captured new object and stops the batch", PovRepairCreationFailure),
    ("PoV Blight protects linked objectives and fallback wardens only with an active controller", PovBlight),
    ("PoV protection observes late controllers and retains completion only until the next run", PovBlightLifetime),
    ("PoV guards recursive and group deletion without blocking native event cleanup", PovDeletion),
    ("zone reset preserves a natural runic deposit and its damage while deleting its neighbors", RunicVeinRetention),
    ("zone reset preserves only placed mirror totems and their capture records", MirrorTotemRetention),
    ("PoV vegetation checks saved sectors and borders but excludes queued deletions", PovVegetationNeighbors),
    ("sector and world enumeration return snapshots", Snapshots),
    ("native sector query includes portals and isolates shared out-of-map buckets", SectorPortals),
    ("short coordinate edges do not wrap occupied or protected zones and repair borders", CoordinateEdges),
    ("restricted generated snapshots preserve distance ties and remain independent of live sets", GeneratedSnapshots),
    ("player prefab and registered character IDs are protected", PlayerProtection),
    ("player-zone collection uses the local transform and native zone boundaries", LocalPlayerZones),
    ("connected remote character records take priority over private reference and stale map positions", RemotePlayerZones),
    ("player-zone collection appends movement and retains observations after disconnect", MovingPlayerZones),
    ("ready peers use their reference positions during loading and invalid character data", PlayerZoneFallback),
    ("unready disconnected server peers and invalid positions do not invent occupied zones", InvalidPlayerZones),
    ("player-zone collection requires an active world host", PlayerZonesRequireHost),
    ("spawned connection cycles delete each object once", SpawnedCycle),
    ("zone reset cannot recursively delete a child in a reserved sector", ZoneReservedChild),
    ("recursive deletion respects the spatial scope before changing ownership", SpawnedScope),
    ("loaded object deletion uses the scene destruction path", LoadedDeletion),
    ("manual release unspawns scene objects without deleting their ZDOs", OwnedRelease),
    ("loading proxies keep their zone root until they finish", DeferredReleaseLoading),
    ("deferred cleanup never removes a replacement zone root", DeferredReleaseReplacement),
    ("a player entering a deferred zone keeps its root", DeferredPlayerArrival),
    ("old proxy destruction preserves new proxy loading in the same zone", DeferredResetLoading),
    ("naturally loading zones are never claimed or released", ExistingLoad),
    ("a player entering a manual zone keeps it loaded", PlayerEnters),
    ("zone reset updates generation/location state and all eight repair edges", ResetZoneAndBorders),
    ("zone deletion retries redirected attachment ownership only when needed", AttachedZoneDeletion),
    ("linked sectors finish nested attachments before destroying their hosts", AttachedGroupOrder),
    ("unsafe attachments stop before the first zone mutation", UnsafeAttachments),
    ("attachment retries fail closed on changed state and native refusal", AttachmentChanges),
    ("ordinary non-owners and radius-only deletion never get an internal ownership retry", NoGeneralOwnershipOverride),
    ("local ownership refusals hold the whole unit before deleting anything", ZoneOwnershipRefusal),
    ("unverified ownership failures cannot authorize continuing the run", UnsafeOwnershipRefusal),
    ("successful ownership hooks cannot silently invalidate earlier targets", OwnershipHookChanges),
    ("deletion callbacks cannot invalidate the next unloaded target unnoticed", UnloadedTargetChanges),
    ("zone resets keep attachment, retention and refusal state local to each unit", ConsecutiveZoneResets),
    ("partial deletion failure retains border repairs before zone state changes", PartialDeletionBorders),
    ("group deletion completes queued native removals before releasing any member", GroupDeletionOrder),
    ("group deletion callback failures leave generation state unchanged", GroupDeletionFailure),
    ("group deletion refuses protected pending objects and callback-created residue", GroupDeletionResidue),
    ("group preflight stops before ownership changes and includes unindexed linked children", GroupPreflight),
    ("group revalidation detects added moved replaced and relinked objects", GroupRevalidation),
    ("group completion refuses callback-created queued objects and protects unindexed children", GroupQueuedResidue),
    ("group diagnostics are bounded and cannot replace a deletion failure", GroupDiagnostics),
    ("a post-delete residue gives the exact failed IDs and holds its entire generation unit", LocalPostDeleteResidue),
    ("post-delete diagnostics bound actual failures and preserve the original error when logging fails", ResidualDiagnosticLimits),
    ("a post-delete residue with uncertain scope or changed state stays fatal", UnsafePostDeleteResidue),
    ("a location deletion plan cannot authorize recovery from a zone-only failure", LocationPostDeleteResidue),
    ("a scene view mapped to another ZDO cannot qualify for a residual skip", WrongSceneDeletionTarget),
    ("native pending registrations are detected without a scene root", RootlessPendingLoad),
    ("terrain recalculation invalidates build data", TerrainRebuild),
    ("large destruction notifications are limited to ten thousand IDs", DestroyBatch),
    ("placed markers require creator metadata while unconditional markers do not", MarkerCreators),
    ("safe zone sizes zero one and two have the expected protection radius", MarkerRadius),
    ("changing marker configuration invalidates the cached protection", MarkerReconfigure),
    ("new cfg defaults protect player-built Pieces and tombstones but exclude campfires", DefaultProtection),
    ("automatic ship markers require creator metadata and follow safe zone ranges", DefaultShipProtection),
    ("editable blacklist removes and restores Piece markers while preserving snapshots and tombstones", EditableConfiguredProtection),
    ("empty blacklist protects all player-built Pieces including campfires", EmptyConfiguredProtection),
    ("blacklisted Pieces share other markers' zones without expanding protection themselves", BlacklistedZoneSharing),
    ("automatic Piece protection covers unloaded builds without accepting natural or merely owned objects", AutomaticPieceProtection),
    ("prefab classification is bounded by prefab types and reused within each protection scan", PrefabClassificationCache),
    ("fresh protection scans observe late registration prefab replacement and a new world", PrefabClassificationRefresh),
    ("missing prefab registry prevents an unprotected scan while safe zone zero remains valid", MissingPrefabRegistry),
    ("overlapping and duplicate markers in outside sectors deduplicate their zones", OutsideMarkers),
    ("explicit invalidation refreshes recently changed marker data", MarkerInvalidation),
    ("expired marker cache refreshes within the same safe zone size", MarkerExpiry),
    ("EpicLoot protects only unfound treasure and pending treasure spawns without Piece or creator", TreasureMarkers),
    ("treasure spawners require opaque payload and exclude bounty uninitialized and placed controllers", TreasureSpawners),
    ("treasure observations survive completion for one run and refresh on the next", TreasureLifetime),
    ("treasure sector checks see new and moved targets without protecting neighbors", TreasureMovement),
    ("treasure protection stays in its own sector at native coordinate edges", TreasureSectorEdges),
    ("spawned-child recursion cannot delete a treasure in a different sector", TreasureSpawnedChild),
    ("disabled EpicLoot protection permits chest and spawned-child deletion", TreasureDeletionDisabled),
    ("border finalization still repairs neighboring treasure sectors", TreasureBorders),
    ("bounty controllers require their own pending payload and targets require only BountyID", BountyMarkers),
    ("treasure and bounty options independently control zones and object deletion", EpicLootOptions),
    ("bounty leaders and adds protect their own moving sectors for one run", BountyMovement),
    ("late bounty targets and recursive children survive direct deletion", BountyDeletion),
    ("invasion objectives protect only their own zones including objects on opposite sides of a border", InvasionObjectiveZones),
    ("invasion objective observations survive movement and removal only for the current run", InvasionLifetime),
    ("invasion objective protection works independently of missing invalid or lingering event records", InvasionEventIndependence),
    ("core and outer ice survive loaded unloaded and recursive deletion without ownership changes", InvasionDeletion),
    ("zone reset border cleanup forwards the invasion terrain filter", InvasionBorders),
    ("invasion inspection includes unloaded ice and distinguishes host scene instances without mutation", InvasionInspectionSnapshot),
    ("invasion inspection distinguishes missing cores outer-only areas overlaps and leftover ice", InvasionInspectionAreas),
    ("invasion inspection refuses invalid data without modifying protection", InvasionInspectionInvalid),
    ("always-protected exact IDs override blacklist without Piece creator or loaded components", AlwaysProtectedMarkers),
    ("always-protected observations survive movement and removal only for one run", AlwaysProtectedLifetime),
    ("always-protected objects survive direct and recursive deletion before ownership changes", AlwaysProtectedDeletion),
    ("always-protected neighbor tiles are excluded from zone border cleanup", AlwaysProtectedBorders)
};
var failed = 0;
foreach (var (name, body) in tests)
{
    Reset();
    try { body(); Console.WriteLine("PASS " + name); }
    catch (Exception error) { failed++; Console.Error.WriteLine($"FAIL {name}: {error}"); }
}
Console.WriteLine($"{tests.Length - failed}/{tests.Length} native world tests passed.");
return failed == 0 ? 0 : 1;

static void Reset()
{
    ZDOMan.instance = new(); ZNetScene.instance = new(); ZNet.instance = new();
    ZoneSystem.instance = new(); Player.m_localPlayer = null;
    PersistentEventSystem.instance = new();
    Minimap.instance = new(); ClutterSystem.instance = new(); ZRoutedRpc.instance = new();
    Heightmap.Reset(); TerrainResetter.Borders = null;
    WorldGenerator.instance = new(); DungeonDB.instance = new();
    ZNet.m_loadError = false; ZNet.WorldSaveStarted = null; Application.Reset(); Time.timeScale = 1;
    BepInEx.Bootstrap.Chainloader.PluginInfos.Clear(); PassiveTree.WorldKeys.Records.Clear(); PassiveTree.WorldKeys.Synced = true;
    HallsPlacementApi.Current = null;
    PassiveTree.Encounters.HallMaps.HallMapRun.Runs.Clear(); PassiveTree.Encounters.HallMaps.HallMapRun.Reads = 0;
    PassiveTree.Encounters.Halls.HallsRun.Runs.Clear();
    UnityEngine.Object.ResetDestroyCallbacks();
    BaseProtection.Configure([], []);
}

static void Snapshots()
{
    ZDOMan.instance.Add(new(1, "stone", new(0, 0, 0)));
    ZDOMan.instance.Add(new(2, "tree", new(128, 0, 0)));
    var center = GameWorld.GetZDOs(new(0, 0));
    var outside = GameWorld.GetZDOs(new(2, 0));
    var all = GameWorld.AllZDOs();
    ZDOMan.instance.ClearObjects();
    Equal(1, center.Count); Equal(1, outside.Count); Equal(2, all.Count());
}

static void SectorPortals()
{
    var rock = new ZDO(1, "stone", new(300 * 64, 0, 0));
    var portal = new ZDO(2, "portal", new(300 * 64, 0, 0));
    var other = new ZDO(3, "stone", new(301 * 64, 0, 0));
    var otherPortal = new ZDO(4, "portal", new(301 * 64, 0, 0));
    var corner = new ZDO(5, "tree", new(-256 * 64, 0, -256 * 64));
    ZDOMan.instance.Add(rock); ZDOMan.instance.Add(portal, portal: true);
    ZDOMan.instance.Add(other); ZDOMan.instance.Add(otherPortal, portal: true);
    ZDOMan.instance.Add(corner);
    True(GameWorld.GetZDOs(new(300, 0)).ToHashSet().SetEquals([rock, portal]));
    True(new ProbeReset().Run(new(300, 0)));
    True(!rock.Valid && !portal.Valid && other.Valid && otherPortal.Valid && corner.Valid);
}

static void CoordinateEdges()
{
    var zones = new HashSet<Vector2s>();
    Player.m_localPlayer = new();
    foreach (var position in new[] { 32768 * 64 - 32f, -32768 * 64 - 33f })
    {
        Player.m_localPlayer.transform.position = new(position, 0, 0);
        GameWorld.CollectPlayerZones(zones);
    }
    Equal(0, zones.Count);
    Player.m_localPlayer.transform.position = new(32767 * 64 + 16f, 0, 0);
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new((int)short.MaxValue, 0)]));
    Player.m_localPlayer = null;

    BaseProtection.Configure([], ["Player_tombstone"]);
    ZDOMan.instance.Add(new(1, "Player_tombstone", new(short.MaxValue * 64, 0, short.MaxValue * 64)));
    var protectedZones = BaseProtection.GetExcluded(2);
    Equal(4, protectedZones.Count);
    True(protectedZones.All(zone => zone.x > 0 && zone.y > 0));

    for (var x = -1; x <= 1; x++)
        for (var y = -1; y <= 1; y++) ZoneSystem.instance.AddGenerated(new(short.MaxValue + x, short.MaxValue + y));
    var operation = new ProbeReset();
    operation.Run(new(short.MaxValue, short.MaxValue));
    operation.Finish();
    Equal(3, TerrainResetter.Borders!.Count);
    True(TerrainResetter.Borders.Keys.All(zone => zone.x > 0 && zone.y > 0));
}

static void GeneratedSnapshots()
{
    Vector2s[] inserted = [new(10, 0), new(0, -1), new(-1, 0), new(0, 0), new(1, 0), new(0, 1), new(-2, -2)];
    foreach (var zone in inserted) ZoneSystem.instance.AddGenerated(zone);
    var candidates = new HashSet<Vector2s>([new(0, 1), new(-2, -2), new(-1, 0), new(0, -1), new(100, 0)]);
    var expected = inserted.OrderBy(zone => (long)zone.x * zone.x + (long)zone.y * zone.y)
        .Where(candidates.Contains).ToArray();
    var restricted = GameWorld.GeneratedSnapshot(candidates);
    True(expected.SequenceEqual(restricted));
    Equal(0, GameWorld.GeneratedSnapshot([]).Length);
    Equal(inserted.Length, GameWorld.GeneratedSnapshot().Length);

    var set = GameWorld.GeneratedSetSnapshot();
    True(set.SetEquals(inserted));
    set.Clear();
    candidates.Clear();
    ZoneSystem.instance.AddGenerated(new(3, 3));
    True(expected.SequenceEqual(restricted));
    Equal(inserted.Length + 1, GameWorld.GeneratedSetSnapshot().Count);
}

static void PlayerProtection()
{
    var player = new ZDO(1, "Player", new());
    var local = new ZDO(2, "custom_avatar", new());
    var remote = new ZDO(3, "remote_avatar", new());
    var peer = new ZDO(4, "peer_avatar", new());
    Player.m_localPlayer = new() { Id = local.m_uid };
    ZNet.instance.Players.Add(new() { m_characterID = remote.m_uid });
    ZNet.instance.Peers.Add(new() { m_characterID = peer.m_uid });
    foreach (var zdo in new[] { player, local, remote, peer })
    {
        ZDOMan.instance.Add(zdo); GameWorld.RemoveZDO(zdo); True(zdo.Valid);
    }
    Equal(0, ZDOMan.instance.Destroyed.Count);
}

static void LocalPlayerZones()
{
    Player.m_localPlayer = new() { transform = new() { position = new(-32, 70, 96) } };
    var zones = new HashSet<Vector2s> { new(99, 99) };
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(99, 99), new(0, 2)]));
    // No character ZDO is required for the host's current transform, including a real origin.
    Player.m_localPlayer.transform.position = new(0, 0, 0);
    GameWorld.CollectPlayerZones(zones);
    True(zones.Contains(new(0, 0)));
    Player.m_localPlayer.transform.position = new(-32.1f, 70, -32.1f);
    GameWorld.CollectPlayerZones(zones);
    True(zones.Contains(new(-1, -1)));
}

static void RemotePlayerZones()
{
    ZNet.instance.Dedicated = true;
    Player.m_localPlayer = new() { transform = new() { position = new(640, 0, 0) } };
    var remote = new ZDO(21, "custom_avatar", new(128, 5000, -64));
    ZDOMan.instance.Add(remote);
    ZNet.instance.Peers.Add(new() { m_characterID = remote.m_uid, m_refPos = new(320, 0, 0), m_publicRefPos = false });
    // Neither an unconnected character record nor the public map list is an occupancy source.
    var stale = new ZDO(22, "Player", new(384, 0, 0));
    ZDOMan.instance.Add(stale);
    ZNet.instance.Players.Add(new() { m_characterID = stale.m_uid, m_position = new(448, 0, 0) });
    var zones = new HashSet<Vector2s>();
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(2, -1)]));
}

static void MovingPlayerZones()
{
    Player.m_localPlayer = new() { transform = new() { position = new(64, 0, 0) } };
    var remote = new ZDO(21, "Player", new(128, 0, 0));
    ZDOMan.instance.Add(remote);
    var peer = new ZNetPeer { m_characterID = remote.m_uid, m_refPos = new(640, 0, 0) };
    ZNet.instance.Peers.Add(peer);
    var zones = new HashSet<Vector2s>();
    GameWorld.CollectPlayerZones(zones);
    Player.m_localPlayer.transform.position = new(192, 0, 0);
    remote.SetPosition(new(256, 0, 0));
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(1, 0), new(2, 0), new(3, 0), new(4, 0)]));

    peer.m_socket!.Connected = false;
    remote.SetPosition(new(320, 0, 0));
    Player.m_localPlayer = null;
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(1, 0), new(2, 0), new(3, 0), new(4, 0)]));
    var nextRun = new HashSet<Vector2s>();
    GameWorld.CollectPlayerZones(nextRun);
    Equal(0, nextRun.Count);

    // Removing a peer also stops collection even if its old socket and ZDO remain valid.
    peer.m_socket.Connected = true;
    ZNet.instance.Peers.Clear();
    GameWorld.CollectPlayerZones(nextRun);
    Equal(0, nextRun.Count);
}

static void PlayerZoneFallback()
{
    ZNet.instance.Peers.Add(new() { m_characterID = ZDOID.None, m_refPos = new(64, 0, 0) });
    ZNet.instance.Peers.Add(new() { m_characterID = new(20), m_refPos = new(128, 0, 0) });
    var invalid = new ZDO(21, "Player", new(640, 0, 0)) { Valid = false };
    var malformed = new ZDO(22, "Player", new(float.NaN, 0, 0));
    ZDOMan.instance.Add(invalid);
    ZDOMan.instance.Add(malformed, new(20, 0));
    ZNet.instance.Peers.Add(new() { m_characterID = invalid.m_uid, m_refPos = new(192, 0, 0) });
    ZNet.instance.Peers.Add(new() { m_characterID = malformed.m_uid, m_refPos = new(256, 0, 0) });
    var zones = new HashSet<Vector2s>();
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(1, 0), new(2, 0), new(3, 0), new(4, 0)]));

    ZDOMan.instance = null!;
    zones.Clear();
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(1, 0), new(2, 0), new(3, 0), new(4, 0)]));
}

static void InvalidPlayerZones()
{
    var remote = new ZDO(21, "Player", new(64, 0, 0));
    ZDOMan.instance.Add(remote);
    ZNet.instance.Peers.Add(new() { m_characterID = remote.m_uid, m_uid = 0, m_refPos = new(128, 0, 0) });
    ZNet.instance.Peers.Add(new() { m_characterID = remote.m_uid, m_socket = new() { Connected = false }, m_refPos = new(192, 0, 0) });
    ZNet.instance.Peers.Add(new() { m_characterID = remote.m_uid, m_server = true, m_refPos = new(256, 0, 0) });
    ZNet.instance.Peers.Add(new() { m_characterID = remote.m_uid, m_socket = null, m_refPos = new(320, 0, 0) });
    ZNet.instance.Peers.Add(null!);
    var invalidPositions = new[]
    {
        new Vector3(float.NaN, 0, 0), new Vector3(0, float.PositiveInfinity, 0),
        new Vector3(0, 0, float.NegativeInfinity), new Vector3(float.MaxValue, 0, 0),
        new Vector3(0, 0, float.MinValue)
    };
    var zones = new HashSet<Vector2s> { new(99, 99) };
    foreach (var position in invalidPositions)
    {
        Player.m_localPlayer = new() { transform = new() { position = position } };
        ZNet.instance.Peers.Add(new() { m_refPos = position });
        GameWorld.CollectPlayerZones(zones);
    }
    True(zones.SetEquals([new(99, 99)]));
}

static void PlayerZonesRequireHost()
{
    Player.m_localPlayer = new() { transform = new() { position = new(64, 0, 0) } };
    ZNet.instance.Peers.Add(new() { m_refPos = new(128, 0, 0) });
    var zones = new HashSet<Vector2s> { new(99, 99) };
    ZNet.instance.Server = false;
    GameWorld.CollectPlayerZones(zones);
    ZNet.instance.Server = true;
    ZNet.instance.HaveStopped = true;
    GameWorld.CollectPlayerZones(zones);
    ZNet.instance = null!;
    GameWorld.CollectPlayerZones(zones);
    True(zones.SetEquals([new(99, 99)]));
    Throws<ArgumentNullException>(() => GameWorld.CollectPlayerZones(null!));
}

static void SpawnedCycle()
{
    var first = new ZDO(1, "spawner", new());
    var second = new ZDO(2, "spawned", new());
    first.Spawned = second.m_uid; second.Spawned = first.m_uid;
    ZDOMan.instance.Add(first); ZDOMan.instance.Add(second);
    GameWorld.RemoveZDO(first);
    Equal(2, ZDOMan.instance.Destroyed.Count);
    True(!first.Valid && !second.Valid);
    Equal(987L, first.Owner); Equal(987L, second.Owner);
}

static void ZoneReservedChild()
{
    var child = new ZDO(2, "wall", new(64, 0, 0)) { Owner = 123 };
    var parent = new ZDO(1, "spawner", new()) { Spawned = child.m_uid };
    ZDOMan.instance.Add(parent); ZDOMan.instance.Add(child);
    ZoneSystem.instance.AddGenerated(new(1, 0));
    var reset = new ProbeReset(new()
    {
        CanDeleteObject = zdo => ZoneSystem.GetZone(zdo.GetPosition()) != new Vector2s(1, 0),
        CanResetTerrain = sector => sector != new Vector2s(1, 0)
    });
    True(reset.Run(new(0, 0)));
    True(!parent.Valid && child.Valid); Equal(123L, child.Owner);
    reset.Finish(); True(TerrainResetter.Borders != null && !TerrainResetter.Borders.ContainsKey(new(1, 0)));
}
static void SpawnedScope()
{
    var parent = new ZDO(1, "spawner", new());
    var child = new ZDO(2, "outside", new(128, 0, 0)) { Owner = 123 };
    var grandchild = new ZDO(3, "inside", new()) { Owner = 456 };
    parent.Spawned = child.m_uid; child.Spawned = grandchild.m_uid;
    ZDOMan.instance.Add(parent); ZDOMan.instance.Add(child); ZDOMan.instance.Add(grandchild);
    GameWorld.RemoveZDO(parent, false, false, null, zdo => zdo.GetPosition().x < 32);
    True(!parent.Valid && child.Valid && grandchild.Valid);
    Equal(123L, child.Owner); Equal(456L, grandchild.Owner); Equal(1, ZDOMan.instance.Destroyed.Count);
}
static void LoadedDeletion()
{
    var zdo = new ZDO(1, "stone", new());
    var view = new ZNetView(zdo);
    ZDOMan.instance.Add(zdo); ZNetScene.instance.Add(zdo, view);
    GameWorld.RemoveZDO(zdo);
    Equal(1, ZNetScene.instance.DestroyCalls);
    Equal(0, ZDOMan.instance.Destroyed.Count);
    True(view.gameObject.Destroyed && !zdo.Valid);
}

static void OwnedRelease()
{
    var zone = new Vector2s(0, 0);
    GameWorld.PokeZone(zone);
    True(GameWorld.TryGetRoot(zone, out var root));
    var zdo = new ZDO(1, "ore", new());
    var view = new ZNetView(zdo);
    ZDOMan.instance.Add(zdo); ZNetScene.instance.Add(zdo, view);
    GameWorld.ReleaseZone(zone); GameWorld.ReleaseZone(zone);
    True(view.Reset && view.gameObject.Destroyed && root.Destroyed);
    True(zdo.Valid && !ZNetScene.instance.Has(zdo));
    True(!ZoneSystem.instance.HasRoot(zone));
    Equal(0, ZDOMan.instance.Destroyed.Count);
}

static void ExistingLoad()
{
    var zone = new Vector2s(0, 0);
    var root = ZoneSystem.instance.AddRoot(zone, loaded: false);
    GameWorld.PokeZone(zone); GameWorld.ReleaseZone(zone);
    True(!root.Destroyed && ZoneSystem.instance.HasRoot(zone));
}

static void DeferredReleaseLoading()
{
    var zone = new Vector2s(0, 0);
    GameWorld.PokeZone(zone);
    var proxy = new ZDO(1, "LocationProxy", new());
    var view = new ZNetView(proxy);
    ZDOMan.instance.Add(proxy); ZNetScene.instance.Add(proxy, view);
    ZoneSystem.instance.SetLoadingInZone(proxy);
    view.gameObject.OnDestroy = () => ZoneSystem.instance.UnsetLoadingInZone(proxy);
    GameWorld.ReleaseZone(zone);
    True(ZoneSystem.instance.HasRoot(zone));
    True(ZoneSystem.instance.IsLoading(zone));
    True(!view.gameObject.Destroyed);
    Equal(0, GameWorld.ProcessDeferredReleases());
    True(ZoneSystem.instance.HasRoot(zone));
    ZoneSystem.instance.UnsetLoadingInZone(proxy);
    view.gameObject.OnDestroy = null; // Native proxy clears its registration after loading.
    Equal(1, GameWorld.ProcessDeferredReleases());
    True(!ZoneSystem.instance.HasRoot(zone) && view.gameObject.Destroyed);
    UnityEngine.Object.FlushDestroyCallbacks();
    True(!ZoneSystem.instance.IsLoading(zone));
    True(proxy.Valid); // Unloading preserved the persistent proxy record.
    GameWorld.PokeZone(zone);
    True(ZoneSystem.instance.HasRoot(zone) && ZoneSystem.instance.IsZoneLoaded(zone));
}

static void DeferredReleaseReplacement()
{
    var zone = new Vector2s(0, 0);
    GameWorld.PokeZone(zone);
    True(GameWorld.TryGetRoot(zone, out var original));
    var proxy = new ZDO(1, "LocationProxy", new());
    ZoneSystem.instance.SetLoadingInZone(proxy);
    GameWorld.ReleaseZone(zone);
    var replacement = ZoneSystem.instance.AddRoot(zone);
    ZoneSystem.instance.UnsetLoadingInZone(proxy);
    Equal(1, GameWorld.ProcessDeferredReleases());
    True(!replacement.Destroyed && ZoneSystem.instance.HasRoot(zone));
    True(!original.Destroyed);
    Equal(0, GameWorld.ProcessDeferredReleases());
}

static void DeferredPlayerArrival()
{
    var zone = new Vector2s(0, 0);
    GameWorld.PokeZone(zone);
    True(GameWorld.TryGetRoot(zone, out var root));
    var proxy = new ZDO(1, "LocationProxy", new());
    ZoneSystem.instance.SetLoadingInZone(proxy);
    GameWorld.ReleaseZone(zone);
    ZDOMan.instance.Add(new(2, "Player", new()));
    ZoneSystem.instance.UnsetLoadingInZone(proxy);
    Equal(1, GameWorld.ProcessDeferredReleases());
    True(!root.Destroyed && ZoneSystem.instance.HasRoot(zone));
}

static void DeferredResetLoading()
{
    var zone = new Vector2s(0, 0);
    ZoneSystem.instance.AddGenerated(zone);
    ZoneSystem.instance.AddRoot(zone);
    var oldProxy = new ZDO(1, "LocationProxy", new());
    var oldView = new ZNetView(oldProxy);
    ZDOMan.instance.Add(oldProxy); ZNetScene.instance.Add(oldProxy, oldView);
    ZoneSystem.instance.SetLoadingInZone(oldProxy);
    oldView.gameObject.OnDestroy = () => ZoneSystem.instance.UnsetLoadingInZone(oldProxy);
    True(new ProbeReset().Run(zone));
    True(!ZoneSystem.instance.HasRoot(zone) && ZoneSystem.instance.IsLoading(zone));
    // A replacement root may start loading before Unity dispatches the old object's OnDestroy.
    GameWorld.PokeZone(zone);
    var newProxy = new ZDO(2, "LocationProxy", new());
    ZDOMan.instance.Add(newProxy);
    ZoneSystem.instance.SetLoadingInZone(newProxy);
    UnityEngine.Object.FlushDestroyCallbacks();
    True(ZoneSystem.instance.IsLoading(zone) && !ZoneSystem.instance.IsZoneLoaded(zone));
    ZoneSystem.instance.UnsetLoadingInZone(newProxy);
    True(!ZoneSystem.instance.IsLoading(zone) && ZoneSystem.instance.IsZoneLoaded(zone));
}

static void PlayerEnters()
{
    var zone = new Vector2s(0, 0);
    GameWorld.PokeZone(zone);
    ZDOMan.instance.Add(new(1, "Player", new()));
    GameWorld.ReleaseZone(zone);
    True(ZoneSystem.instance.HasRoot(zone));
}

static void ResetZoneAndBorders()
{
    var zone = new Vector2s(0, 0);
    for (var x = -1; x <= 1; x++)
        for (var y = -1; y <= 1; y++) ZoneSystem.instance.AddGenerated(new(x, y));
    var root = ZoneSystem.instance.AddRoot(zone, loaded: false);
    ZoneSystem.instance.m_locationInstances[zone] = new() { m_placed = true, m_position = new(0, -10, 0) };
    var rock = new ZDO(1, "stone", new());
    var player = new ZDO(2, "Player", new());
    var outside = new ZDO(3, "tree", new(64, 0, 0));
    ZDOMan.instance.Add(rock); ZDOMan.instance.Add(player); ZDOMan.instance.Add(outside, zone);
    var operation = new ProbeReset();
    True(operation.Run(zone));
    operation.Finish();
    True(!GameWorld.IsGenerated(zone) && root.Destroyed && !ZoneSystem.instance.IsLoading(zone));
    True(!rock.Valid && player.Valid && outside.Valid);
    Equal(false, ZoneSystem.instance.m_locationInstances[zone].m_placed);
    Equal(77f, ZoneSystem.instance.m_locationInstances[zone].m_position.y);
    Equal(8, GameWorld.GeneratedSnapshot().Length);
    var expected = new Dictionary<Vector2s, BorderDirection>
    {
        [new(0, -1)] = BorderDirection.North, [new(-1, 0)] = BorderDirection.East,
        [new(0, 1)] = BorderDirection.South, [new(1, 0)] = BorderDirection.West,
        [new(1, -1)] = BorderDirection.NorthWest, [new(-1, -1)] = BorderDirection.NorthEast,
        [new(1, 1)] = BorderDirection.SouthWest, [new(-1, 1)] = BorderDirection.SouthEast
    };
    Equal(8, TerrainResetter.Borders!.Count);
    foreach (var (key, value) in expected) Equal(value, TerrainResetter.Borders[key]);
    Equal(1, ClutterSystem.instance.Cleared); Equal(1, Minimap.instance.Refreshes);
}

static void TerrainRebuild()
{
    var map = Heightmap.Add();
    GameWorld.RecalculateTerrain();
    True(!map.HasBuildData); Equal(1, map.Pokes);
    Equal(1, map.LastDelay); Equal(false, map.LastPaintOnly);
}

static (ZDO child, ZDO parent) AttachedPair(bool parentFirst = false)
{
    var parent = new ZDO(1, "host", new());
    var child = new ZDO(2, "Tick", new()) { Persistent = true, AttachedTo = parent.m_uid, RedirectOwner = _ => 1 };
    ZoneSystem.instance.AddGenerated(default);
    var manager = ZDOMan.instance;
    manager.DeferDeletion = true;
    manager.SuppressDestroy = zdo => !zdo.IsOwner();
    manager.Add(parentFirst ? parent : child);
    manager.Add(parentFirst ? child : parent);
    return (child, parent);
}

static void AttachedZoneDeletion()
{
    foreach (var mode in new[] { "plain", "owner", "group", "scene", "spawned" })
    {
        Reset();
        var (child, parent) = AttachedPair(parentFirst: mode is "group" or "spawned");
        var args = new OperationParameters();
        if (mode == "owner") child.RedirectOwner = null;
        if (mode == "scene") ZNetScene.instance.Add(child, new ZNetView(child));
        if (mode == "spawned") parent.Spawned = child.m_uid;
        if (mode == "group")
        {
            args.ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [default] = [default] };
            args.CanDeleteObject = _ => false; // Group members are reserved from individual resets.
        }
        True(new ProbeReset(args).Run(default));
        True(!GameWorld.IsGenerated(default) && !child.Valid && !parent.Valid);
        Equal(mode == "owner" ? 0 : 1, child.InternalOwnershipAttempts);
        Equal(mode != "owner", ZDOMan.instance.Dirtied.Contains(child));
        Equal(0, parent.InternalOwnershipAttempts);
        Equal(1, ZDOMan.instance.DestructionQueue.Count(id => id == child.m_uid));
        Equal(1, ZDOMan.instance.DestructionQueue.Count(id => id == parent.m_uid));
    }
}

static void AttachedGroupOrder()
{
    var (child, parent) = AttachedPair(parentFirst: true);
    var neighbor = new Vector2s(1, 0);
    ZoneSystem.instance.AddGenerated(neighbor);
    var leaf = new ZDO(3, "parasite", new(64, 0, 0)) { AttachedTo = child.m_uid, RedirectOwner = _ => 1 };
    ZDOMan.instance.Add(leaf);
    var order = new List<ZDO>();
    ZDOMan.instance.AfterDestroy = obj =>
    {
        True(GameWorld.IsGenerated(default) && GameWorld.IsGenerated(neighbor));
        order.Add(obj);
    };
    var reset = new ProbeReset(new()
    {
        ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [default] = [default, neighbor] }
    });
    True(reset.Run(default));
    True(order.SequenceEqual([leaf, child, parent]));
    True(!GameWorld.IsGenerated(default) && !GameWorld.IsGenerated(neighbor));
}

static void UnsafeAttachments()
{
    foreach (var mode in new[] { "external", "cycle", "retained", "retained-child", "pending", "chain", "missing", "client" })
    {
        Reset();
        var (child, parent) = AttachedPair(parentFirst: true);
        var args = new OperationParameters();
        switch (mode)
        {
            case "external": parent.SetPosition(new(128, 0, 0)); break;
            case "cycle": parent.AttachedTo = child.m_uid; break;
            case "retained": args.RetainObject = obj => obj == parent; break;
            case "retained-child": args.RetainObject = obj => obj == child; break;
            case "pending": ZDOMan.instance.DestructionQueue.Add(parent.m_uid); break;
            case "chain":
                var player = new ZDO(3, "Player", new(128, 0, 0));
                ZDOMan.instance.Add(player); parent.AttachedTo = player.m_uid; break;
            case "missing": child.AttachedTo = new ZDOID(999); break;
            case "client": ZNet.instance.Server = false; break;
        }
        Throws<DungeonResetBlockedException>(() => new ProbeReset(args).Run(default));
        True(GameWorld.IsGenerated(default) && child.Valid && parent.Valid);
        Equal(0L, child.Owner); Equal(0L, parent.Owner);
        Equal(0, ZDOMan.instance.Destroyed.Count);
    }
}

static void AttachmentChanges()
{
    foreach (var mode in new[] { "player", "replaced", "relinked", "session", "denied", "queue", "late" })
    {
        Reset();
        var (child, parent) = AttachedPair();
        child.RedirectOwner = _ =>
        {
            if (mode == "player") ZNet.instance.Peers.Add(new() { m_characterID = parent.m_uid });
            if (mode == "replaced") ZDOMan.instance.Add(new ZDO(1, "host", new()));
            if (mode == "relinked") child.AttachedTo = ZDOID.None;
            if (mode == "session") ZNet.instance.Uid++;
            return 1;
        };
        child.RejectInternalOwner = mode == "denied";
        if (mode == "queue") ZDOMan.instance.SuppressDestroy = obj => obj == child;
        if (mode == "late") parent.RedirectOwner = id => { child.AttachedTo = ZDOID.None; return id; };
        Throws<InvalidOperationException>(() => new ProbeReset().Run(default));
        True(GameWorld.IsGenerated(default) && child.Valid);
        Equal(mode is "denied" or "queue" or "late" ? 1 : 0, child.InternalOwnershipAttempts);
        True(!ZDOMan.instance.DestructionQueue.Contains(child.m_uid));
    }
}

static void NoGeneralOwnershipOverride()
{
    foreach (var radius in new[] { true, false })
    {
        Reset();
        var (child, _) = AttachedPair();
        if (!radius) child.AttachedTo = ZDOID.None;
        var plan = new GameWorld.ZoneDeletionPlan([default], true, false, null, selectObject: radius ? _ => true : null);
        plan.Capture();
        ExpectFatalDeletion(plan.Delete, "non-attachment or radius");
        Equal(0, child.InternalOwnershipAttempts);
        True(child.Valid && GameWorld.IsGenerated(default));
    }
}

static void ZoneOwnershipRefusal()
{
    foreach (var mode in new[] { "plain", "scene", "group", "retain", "spawned" })
    {
        Reset();
        var anchor = new Vector2s(0, 0);
        var neighbor = new Vector2s(1, 0);
        var grouped = mode == "group";
        var sectors = new HashSet<Vector2s> { anchor };
        if (grouped) sectors.Add(neighbor);
        foreach (var sector in sectors) ZoneSystem.instance.AddGenerated(sector);
        ZoneSystem.instance.m_locationInstances[anchor] = new() { m_placed = true };
        var first = new ZDO(11, "_TerrainCompiler", new());
        var refused = new ZDO(12, "boulder", new(grouped ? 64 : 0, 0, 0)) { RedirectOwner = _ => 71 };
        if (mode == "spawned") first.Spawned = refused.m_uid;
        ZDOMan.instance.Add(first); ZDOMan.instance.Add(refused);
        if (mode == "scene") ZNetScene.instance.Add(refused, new ZNetView(refused));
        ZDOMan.instance.DestructionQueue.Add(new(777));
        var logs = new List<string>();
        var op = new ProbeReset(new()
        {
            ZoneGroups = grouped ? new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = sectors } : null,
            RetainObject = mode == "retain" ? _ => false : null, Warn = logs.Add
        });
        try { op.Run(anchor); throw new Exception("Expected local ownership refusal."); }
        catch (ZoneResetResidualException error)
        {
            True(ReferenceEquals(error.Owner, op) && sectors.SetEquals(error.Zones) && error.BeforeDeletion);
        }
        True(first.Valid && refused.Valid && sectors.All(GameWorld.IsGenerated));
        True(ZoneSystem.instance.m_locationInstances[anchor].m_placed);
        Equal(0, refused.InternalOwnershipAttempts); Equal(0, ZNetScene.instance.DestroyCalls);
        True(ZDOMan.instance.DestructionQueue.SequenceEqual([new ZDOID(777)]));
        True(logs.Any(line => line.Contains("ownership") && line.Contains(refused.m_uid.ToString())));
        refused.RedirectOwner = null;
        True(op.Run(anchor));
        True(!first.Valid && !refused.Valid);
    }
}

static void UnsafeOwnershipRefusal()
{
    foreach (var mode in new[] { "peer", "external", "registry", "new-object", "loading", "queued", "threw", "moved", "rewrite", "view" })
    {
        Reset();
        ZoneSystem.instance.AddGenerated(default);
        var item = new ZDO(1, "tree", new());
        ZDOMan.instance.Add(item);
        if (mode == "rewrite") ZDOMan.instance.DestructionQueue.Add(new(48));
        if (mode == "view") ZNetScene.instance.Add(item, new ZNetView(item));
        item.RedirectOwner = _ =>
        {
            if (mode == "peer") ZNet.instance.Peers.Add(new() { m_characterID = item.m_uid });
            if (mode == "external") ZDOMan.instance.DestructionQueue.Add(new(456));
            if (mode == "registry") ZNetScene.instance = new();
            if (mode == "new-object") ZDOMan.instance.Add(new ZDO(3, "new", new()));
            if (mode == "loading") ZoneSystem.instance.SetLoadingInZone(item);
            if (mode == "queued") ZDOMan.instance.DestructionQueue.Add(item.m_uid);
            if (mode == "threw") throw new InvalidOperationException("foreign prefix failed");
            if (mode == "moved") item.SetPosition(new(128, 0, 0));
            if (mode == "rewrite") ZDOMan.instance.DestructionQueue[0] = new(49);
            if (mode == "view") ZNetScene.instance.Add(item, new ZNetView(item));
            return 77;
        };
        ExpectFatalDeletion(() => new ProbeReset().Run(default), mode);
        True(item.Valid && GameWorld.IsGenerated(default));
        Equal(0, item.InternalOwnershipAttempts);
    }
}

static void OwnershipHookChanges()
{
    foreach (var mode in new[] { "stale", "player", "lost", "queue" })
    {
        Reset();
        ZoneSystem.instance.AddGenerated(default);
        var first = new ZDO(11, "tree", new());
        var last = new ZDO(12, "ore", new());
        ZDOMan.instance.Add(first); ZDOMan.instance.Add(last);
        if (mode == "stale") first.RedirectOwner = id => { ZDOMan.instance.Add(new(12, "ore", new())); return id; };
        if (mode == "player") last.RedirectOwner = id => { ZNet.instance.Players.Add(new() { m_characterID = first.m_uid }); return id; };
        if (mode == "lost") last.RedirectOwner = id => { first.Owner = 99; return id; };
        if (mode == "queue") ZDOMan.instance.SuppressDestroy = _ => true;
        ExpectFatalDeletion(() => new ProbeReset().Run(default), mode);
        True(GameWorld.IsGenerated(default) && first.Valid && last.Valid);
        Equal(0, ZDOMan.instance.Destroyed.Count);
        if (mode == "stale") Equal(0L, last.Owner);
    }
}

static void UnloadedTargetChanges()
{
    foreach (var mode in new[] { "player", "peer", "view", "owner", "spawned", "attached", "excluded", "retained" })
    {
        Reset();
        ZoneSystem.instance.AddGenerated(default);
        var first = new ZDO(11, "tree", new());
        var next = new ZDO(12, "ore", new());
        var manager = ZDOMan.instance;
        manager.Add(first); manager.Add(next);
        ZNet.instance.Players.Add(new() { m_characterID = new(88) });
        ZNet.instance.Peers.Add(new() { m_characterID = new(99) });
        var changed = false;
        manager.AfterDestroy = obj =>
        {
            if (obj != first) return;
            changed = true;
            switch (mode)
            {
                case "player": ZNet.instance.Players[0] = new() { m_characterID = next.m_uid }; break;
                case "peer": ZNet.instance.Peers[0].m_characterID = next.m_uid; break;
                case "view": ZNetScene.instance.Add(next, new ZNetView(next)); break;
                case "owner": next.Owner = 123; break;
                case "spawned": next.Spawned = new(55); break;
                case "attached": next.AttachedTo = new(66); break;
            }
        };
        var op = new ProbeReset(new()
        {
            CanDeleteObject = obj => mode != "excluded" || !changed || obj != next,
            RetainObject = mode == "retained" ? obj => changed && obj == next : null
        });
        ExpectFatalDeletion(() => op.Run(default), mode);
        True(changed && next.Valid && GameWorld.IsGenerated(default));
        True(manager.Destroyed.SequenceEqual([first]) && ZNetScene.instance.DestroyCalls == 0);
    }
}

static void ConsecutiveZoneResets()
{
    var (child, parent) = AttachedPair(parentFirst: true);
    var manager = ZDOMan.instance;
    ZNetScene.instance.Add(child, new ZNetView(child));
    var retained = new ZDO(3, "interior", new()) { Owner = 58 };
    manager.Add(retained);
    var args = new OperationParameters { RetainObject = obj => obj == retained };
    var op = new ProbeReset(args);
    True(op.Run(default));
    True(!parent.Valid && !child.Valid && retained.Valid && retained.Owner == 58);
    var pending = manager.DestructionQueue.ToArray();

    var blocked = new Vector2s(1, 0);
    ZoneSystem.instance.AddGenerated(blocked);
    var refused = new ZDO(4, "ore", new(64, 0, 0)) { RedirectOwner = _ => 72 };
    manager.Add(refused);
    try { op.Run(blocked); throw new Exception("Expected isolated refusal."); }
    catch (ZoneResetResidualException error) { True(error.BeforeDeletion && error.Zones.SequenceEqual([blocked])); }
    True(manager.DestructionQueue.SequenceEqual(pending));

    var next = new Vector2s(2, 0);
    ZoneSystem.instance.AddGenerated(next);
    var objects = Enumerable.Range(5, 2500).Select(id => new ZDO(id, "tree", new(128, 0, 0))).ToArray();
    foreach (var obj in objects) manager.Add(obj);
    True(op.Run(next));
    True(objects.All(obj => !obj.Valid) && !GameWorld.IsGenerated(next));
    True(manager.DestructionQueue.Skip(pending.Length).SequenceEqual(objects.Select(obj => obj.m_uid)));
    True(refused.Valid && GameWorld.IsGenerated(blocked) && retained.Valid && retained.Owner == 58);
    Equal(1, ZNetScene.instance.DestroyCalls);
    refused.RedirectOwner = null;
    True(op.Run(blocked) && !refused.Valid && !GameWorld.IsGenerated(blocked));
}

static void GroupDeletionOrder()
{
    var anchor = new Vector2s(0, 0); var neighbor = new Vector2s(1, 0);
    ZoneSystem.instance.AddGenerated(anchor); // Neighbor has objects but has never generated.
    ZoneSystem.instance.m_locationInstances[anchor] = new() { m_placed = true };
    ZDOMan.instance.DeferDeletion = true;
    var first = new ZDO(1, "stone", new()); var spillover = new ZDO(2, "wall", new(64, 0, 0));
    var outside = new ZDO(3, "wall", new(128, 0, 0));
    first.Spawned = spillover.m_uid; spillover.Spawned = outside.m_uid;
    ZDOMan.instance.Add(first); ZDOMan.instance.Add(spillover); ZDOMan.instance.Add(outside);
    ZDOMan.instance.DestroyZDO(outside); // Unrelated pending notification must not be flushed locally.
    var callbacks = 0;
    ZDOMan.instance.AfterDestroy = _ =>
    {
        callbacks++;
        True(GameWorld.IsGenerated(anchor)); True(ZoneSystem.instance.m_locationInstances[anchor].m_placed);
    };
    var operation = new ProbeReset(new()
    {
        ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = [anchor, neighbor] },
        CanDeleteObject = _ => false // Individual-zone reservation must not suppress the authorized group.
    });
    True(operation.Run(anchor));
    Equal(2, callbacks); True(!first.Valid && !spillover.Valid && outside.Valid);
    True(!GameWorld.IsGenerated(anchor)); True(!ZoneSystem.instance.m_locationInstances[anchor].m_placed);
    True(ZDOMan.instance.DestructionQueue.Contains(outside.m_uid));
    True(ZDOMan.instance.DestructionQueue.Contains(first.m_uid));
    var native = HarmonyLib.AccessTools.Method(typeof(ZDOMan), "HandleDestroyedZDO");
    native.Invoke(ZDOMan.instance, [first.m_uid]); Equal(2, callbacks); // Later notification is harmless.
}
static void RootlessPendingLoad()
{
    var zone = new Vector2s(1, 0);
    var proxy = new ZDO(1, "LocationProxy", new(64, 0, 0));
    True(!GameWorld.HasPendingZoneLoad(zone));
    ZoneSystem.instance.SetLoadingInZone(proxy);
    True(!GameWorld.TryGetRoot(zone, out _)); True(GameWorld.HasPendingZoneLoad(zone));
    ZoneSystem.instance.UnsetLoadingInZone(proxy); True(!GameWorld.HasPendingZoneLoad(zone));
}
static void GroupDeletionFailure()
{
    var anchor = new Vector2s(0, 0); var neighbor = new Vector2s(1, 0);
    ZoneSystem.instance.AddGenerated(anchor); ZoneSystem.instance.AddGenerated(neighbor);
    ZoneSystem.instance.m_locationInstances[anchor] = new() { m_placed = true };
    ZDOMan.instance.DeferDeletion = true;
    var first = new ZDO(1, "stone", new()); var second = new ZDO(2, "wall", new(64, 0, 0));
    ZDOMan.instance.Add(first); ZDOMan.instance.Add(second);
    ZDOMan.instance.AfterDestroy = _ => throw new InvalidOperationException("native callback failure");
    var operation = new ProbeReset(new() { ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = [anchor, neighbor] } });
    Throws<InvalidOperationException>(() => operation.Run(anchor));
    True(GameWorld.IsGenerated(anchor) && GameWorld.IsGenerated(neighbor));
    True(ZoneSystem.instance.m_locationInstances[anchor].m_placed);
    True(ZDOMan.instance.DestructionQueue.Contains(second.m_uid));
    operation.Finish(); True(TerrainResetter.Borders != null);
}
static void GroupDeletionResidue()
{
    foreach (var reason in new[] { "protected", "new", "moved" })
    {
        Reset(); var anchor = new Vector2s(0, 0);
        ZoneSystem.instance.AddGenerated(anchor); ZoneSystem.instance.m_locationInstances[anchor] = new() { m_placed = true };
        ZDOMan.instance.DeferDeletion = true;
        var first = new ZDO(1, "stone", new());
        var other = new ZDO(2, reason == "protected" ? "Player" : "wall", new());
        ZDOMan.instance.Add(first); ZDOMan.instance.Add(other);
        if (reason == "protected") ZDOMan.instance.DestroyZDO(other);
        else ZDOMan.instance.AfterDestroy = zdo =>
        {
            if (zdo != first) return;
            if (reason == "new") ZDOMan.instance.Add(new ZDO(3, "new_wall", new()));
            else other.SetPosition(new(128, 0, 0));
        };
        var operation = new ProbeReset(new() { ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = [anchor] } });
        Throws<InvalidOperationException>(() => operation.Run(anchor));
        True(GameWorld.IsGenerated(anchor)); True(ZoneSystem.instance.m_locationInstances[anchor].m_placed);
        if (reason != "new") True(other.Valid);
    }
}

static void GroupPreflight()
{
    foreach (var protectedChild in new[] { false, true })
    {
        Reset(); var anchor = new Vector2s(0, 0);
        ZoneSystem.instance.AddGenerated(anchor); ZDOMan.instance.DeferDeletion = true;
        var parent = new ZDO(1, "stone", new());
        var child = new ZDO(2, protectedChild ? "Player" : "wall", new());
        parent.Spawned = child.m_uid;
        ZDOMan.instance.Add(parent);
        ZDOMan.instance.Add(child, new Vector2s(10, 10)); // Dictionary entry with a stale/missing local index.
        var operation = new ProbeReset(new() { ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = [anchor] } });
        if (protectedChild)
        {
            Throws<InvalidOperationException>(() => operation.Run(anchor));
            Equal(0L, parent.Owner); Equal(0L, child.Owner); Equal(0, ZDOMan.instance.Destroyed.Count);
            True(GameWorld.IsGenerated(anchor) && parent.Valid && child.Valid);
        }
        else
        {
            True(operation.Run(anchor));
            True(!parent.Valid && !child.Valid && !GameWorld.IsGenerated(anchor));
        }
    }
}

static void GroupRevalidation()
{
    foreach (var change in new[] { "new", "moved", "replaced", "spawned", "protected", "loading" })
    {
        Reset(); var anchor = new Vector2s(0, 0);
        var obj = new ZDO(1, "wall", new()); ZDOMan.instance.Add(obj);
        var plan = new GameWorld.ZoneDeletionPlan([anchor], true, false, null); plan.Capture();
        switch (change)
        {
            case "new": ZDOMan.instance.Add(new ZDO(2, "wall", new())); break;
            case "moved": obj.SetPosition(new(128, 0, 0)); break;
            case "replaced": ZDOMan.instance.Add(new ZDO(1, "wall", new())); break;
            case "spawned": obj.Spawned = new ZDOID(999); break;
            case "protected": ZNet.instance.Players.Add(new() { m_characterID = obj.m_uid }); break;
            case "loading": ZoneSystem.instance.SetLoadingInZone(obj); break;
        }
        Throws<InvalidOperationException>(plan.Validate);
        Equal(0L, obj.Owner); Equal(0, ZDOMan.instance.Destroyed.Count);
    }
}

static void GroupQueuedResidue()
{
    foreach (var kind in new[] { "new-pending", "unindexed-protected" })
    {
        Reset(); var anchor = new Vector2s(0, 0);
        ZoneSystem.instance.AddGenerated(anchor); ZDOMan.instance.DeferDeletion = true;
        var first = new ZDO(1, "stone", new()); var child = new ZDO(2, "wall", new());
        first.Spawned = child.m_uid;
        ZDOMan.instance.Add(first); ZDOMan.instance.Add(child, new Vector2s(10, 10));
        ZDOMan.instance.AfterDestroy = zdo =>
        {
            if (zdo != first) return;
            if (kind == "new-pending")
            {
                var added = new ZDO(3, "mod-added-wall", new()); ZDOMan.instance.Add(added); ZDOMan.instance.DestroyZDO(added);
            }
            else ZNet.instance.Players.Add(new() { m_characterID = child.m_uid });
        };
        var operation = new ProbeReset(new() { ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = [anchor] } });
        Throws<InvalidOperationException>(() => operation.Run(anchor));
        True(GameWorld.IsGenerated(anchor));
        if (kind == "unindexed-protected") True(child.Valid);
    }
}

static void GroupDiagnostics()
{
    var anchor = new Vector2s(0, 0);
    ZoneSystem.instance.AddGenerated(anchor);
    for (var id = 1; id <= 20; ++id) ZDOMan.instance.Add(new ZDO(id, "Player", new()));
    var messages = new List<string>();
    var args = new OperationParameters { RunId = "diagnostic-run", Warn = messages.Add,
        ZoneGroups = new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = [anchor] } };
    Throws<InvalidOperationException>(() => new ProbeReset(args).Run(anchor));
    Equal(8, messages.Count(line => line.StartsWith("Location group object:")));
    True(messages.Any(line => line.Contains("runId=diagnostic-run") && line.Contains("phase=Preflight")));
    True(messages.Any(line => line.Contains("12 additional objects omitted")));
    args.Warn = _ => throw new Exception("diagnostic sink failure");
    try { new ProbeReset(args).Run(anchor); throw new Exception("expected preflight failure"); }
    catch (InvalidOperationException error) { True(error.Message.Contains("before deletion")); }
    True(GameWorld.IsGenerated(anchor)); Equal(0, ZDOMan.instance.Destroyed.Count);
}

static void LocalPostDeleteResidue()
{
    foreach (var grouped in new[] { false, true })
    {
        Reset();
        var anchor = new Vector2s(4, -2);
        var spillover = new Vector2s(5, -2);
        var sectors = grouped ? new HashSet<Vector2s> { anchor, spillover } : [anchor];
        foreach (var sector in sectors)
        {
            ZoneSystem.instance.AddGenerated(sector);
            ZoneSystem.instance.m_locationInstances[sector] = new() { m_placed = true };
        }

        // More intentional survivors than the diagnostic limit: none should crowd out the actual failure.
        var retained = Enumerable.Range(1, 10).Select(id => new ZDO(id, "retained", ZoneSystem.GetZonePos(anchor))).ToHashSet();
        foreach (var item in retained) ZDOMan.instance.Add(item);
        var previous = new ZDO(30, "earlier-deletion", new(640, 0, 0));
        ZDOMan.instance.Add(previous);
        ZDOMan.instance.DestroyZDO(previous);
        var removed = new ZDO(11, "stone", ZoneSystem.GetZonePos(anchor));
        var failedZone = grouped ? spillover : anchor;
        var residual = new ZDO(12, "unregistered-prefab", ZoneSystem.GetZonePos(failedZone));
        ZDOMan.instance.Add(removed);
        ZDOMan.instance.Add(residual);
        var attempts = 0;
        ZDOMan.instance.SuppressDestroy = item =>
        {
            if (item != residual) return false;
            attempts++;
            return true;
        };
        var messages = new List<string>();
        var operation = new ProbeReset(new()
        {
            RunId = "post-delete-test", Warn = messages.Add, RetainObject = retained.Contains,
            ZoneGroups = grouped ? new Dictionary<Vector2s, HashSet<Vector2s>> { [anchor] = sectors } : null
        });
        try { operation.Run(anchor); throw new Exception("Expected a residual zone reset failure."); }
        catch (ZoneResetResidualException error) { True(sectors.SetEquals(error.Zones)); }

        Equal(1, attempts);
        True(!removed.Valid && residual.Valid && !ZDOMan.instance.DestructionQueue.Contains(residual.m_uid));
        True(ZDOMan.instance.DestructionQueue.Contains(previous.m_uid));
        True(retained.All(item => item.Valid && item.Owner == 0));
        True(sectors.All(sector => GameWorld.IsGenerated(sector) && ZoneSystem.instance.m_locationInstances[sector].m_placed));
        var summary = messages.Single(line => line.StartsWith("Zone reset residue:"));
        True(summary.Contains("runId=post-delete-test") && summary.Contains("phase=PostDelete") &&
            summary.Contains("unit=" + (grouped ? "group" : "single")));
        var detail = messages.Single(line => line.StartsWith("Zone reset object:"));
        True(detail.Contains("id=" + residual.m_uid) && detail.Contains("hash=" + residual.GetPrefab()) &&
            detail.Contains("prefab=unknown") && detail.Contains("zone=" + failedZone) &&
            detail.Contains("deletePath=ZDOMan.DestroyZDO") && detail.Contains("localOwnerNow=true") &&
            detail.Contains("sceneTargetNow=absent"));
    }
}

static void UnsafePostDeleteResidue()
{
    foreach (var reason in new[] { "extra-sector", "external-queue", "drained-queue", "lost-retention", "owner-change", "pending-load", "new-object" })
    {
        Reset();
        var anchor = new Vector2s(3, 0);
        ZoneSystem.instance.AddGenerated(anchor);
        var residual = new ZDO(1, "stone", ZoneSystem.GetZonePos(anchor));
        var held = new ZDO(2, "retained", ZoneSystem.GetZonePos(anchor));
        ZDOMan.instance.Add(held);
        ZDOMan.instance.Add(residual);
        if (reason == "drained-queue") ZDOMan.instance.DestructionQueue.Add(residual.m_uid);
        var retain = true;
        var args = new OperationParameters { RetainObject = item => item == held && retain };
        var external = new ZDO(3, "dungeon-content", new Vector3(640, 5000, 0));
        if (reason == "extra-sector" || reason == "external-queue")
            ZDOMan.instance.Add(external);
        if (reason == "extra-sector")
        {
            args.PrepareDungeonReset = _ => new DungeonResetPlan(args.RetainObject, [external], () => { });
        }
        ZDOMan.instance.SuppressDestroy = item =>
        {
            if (item != residual) return false;
            if (reason == "lost-retention") retain = false;
            if (reason == "owner-change") residual.SetOwner(99);
            if (reason == "pending-load") ZoneSystem.instance.SetLoadingInZone(residual);
            if (reason == "new-object") ZDOMan.instance.Add(new ZDO(4, "new-wall", ZoneSystem.GetZonePos(anchor)));
            if (reason == "external-queue") ZDOMan.instance.DestroyZDO(external);
            if (reason == "drained-queue") ZDOMan.instance.DestructionQueue.Clear();
            return true;
        };
        ExpectFatalDeletion(() => new ProbeReset(args).Run(anchor), reason);
        True(GameWorld.IsGenerated(anchor));
        True(residual.Valid && held.Valid);
    }
}

static void ResidualDiagnosticLimits()
{
    var anchor = new Vector2s(0, 0);
    ZoneSystem.instance.AddGenerated(anchor);
    for (var id = 1; id <= 11; id++)
        ZDOMan.instance.Add(new ZDO(id, "failed-ore", new()));
    ZDOMan.instance.SuppressDestroy = _ => true;
    var messages = new List<string>();
    var args = new OperationParameters { RetainObject = _ => false, Warn = messages.Add };
    Throws<ZoneResetResidualException>(() => new ProbeReset(args).Run(anchor));
    Equal(8, messages.Count(line => line.StartsWith("Zone reset object:")));
    True(messages.Any(line => line.Contains("3 additional objects omitted")));

    args.Warn = _ => throw new IOException("logging failure");
    try { new ProbeReset(args).Run(anchor); throw new Exception("Missing post-delete failure."); }
    catch (ZoneResetResidualException) { throw new Exception("Unreported residue was recoverable."); }
    catch (InvalidOperationException error) { True(error.Message.Contains("deletion queue")); }
}

static void ExpectFatalDeletion(Action run, string reason)
{
    try { run(); }
    catch (ZoneResetResidualException) { throw new Exception("Unsafe residual was recoverable: " + reason); }
    catch (InvalidOperationException) { return; }
    throw new Exception("Expected fatal deletion failure: " + reason);
}

static void LocationPostDeleteResidue()
{
    var anchor = new Vector2s(1, 0);
    ZoneSystem.instance.AddGenerated(anchor);
    var chest = new ZDO(1, "dungeon-chest", ZoneSystem.GetZonePos(anchor));
    ZDOMan.instance.Add(chest);
    ZDOMan.instance.SuppressDestroy = _ => true;
    var plan = new GameWorld.ZoneDeletionPlan([anchor], true, false, null, selectObject: _ => true);
    plan.Capture();
    ExpectFatalDeletion(plan.Delete, "location-only deletion");
    True(chest.Valid && GameWorld.IsGenerated(anchor));
}

static void WrongSceneDeletionTarget()
{
    var zone = new Vector2s(1, 0);
    ZoneSystem.instance.AddGenerated(zone);
    var intended = new ZDO(11, "ore", ZoneSystem.GetZonePos(zone));
    var foreign = new ZDO(12, "piece", new(640, 0, 0));
    ZDOMan.instance.Add(intended);
    ZDOMan.instance.Add(foreign);
    var view = new ZNetView(intended);
    ZNetScene.instance.Add(intended, view);
    // Native Destroy(GameObject) asks the GameObject for its view again.
    view.gameObject.AddComponent(new ZNetView(foreign));
    ExpectFatalDeletion(() => new ProbeReset(new() { RetainObject = _ => false }).Run(zone), "foreign scene view");
    Equal(0, ZNetScene.instance.DestroyCalls);
    True(intended.Valid && foreign.Valid && GameWorld.IsGenerated(zone));
}

static void PartialDeletionBorders()
{
    var zone = new Vector2s(0, 0);
    for (var x = -1; x <= 1; x++)
        for (var y = -1; y <= 1; y++) ZoneSystem.instance.AddGenerated(new(x, y));
    var compiler = new ZDO(1, "_TerrainCompiler", new());
    var remaining = new ZDO(2, "stone", new());
    ZDOMan.instance.Add(compiler); ZDOMan.instance.Add(remaining);
    ZDOMan.instance.AfterDestroy = _ => throw new InvalidOperationException("mod hook failed after deletion");
    var operation = new ProbeReset();
    Throws<InvalidOperationException>(() => operation.Run(zone));
    True(!compiler.Valid && remaining.Valid);
    True(GameWorld.IsGenerated(zone)); // Failure preceded the generated-state update.
    operation.Finish(); // The tracking wrapper calls OnEnd during partial-operation cleanup.
    True(TerrainResetter.Borders != null);
    Equal(8, TerrainResetter.Borders!.Count);
    Equal(BorderDirection.North, TerrainResetter.Borders[new(0, -1)]);
    Equal(BorderDirection.SouthWest, TerrainResetter.Borders[new(1, 1)]);
}

static void DestroyBatch()
{
    var method = typeof(GameWorld).GetNestedType("DestroyBatchPatch", BindingFlags.NonPublic)!
        .GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)!;
    for (var i = 0; i < 10001; i++) ZDOMan.instance.DestructionQueue.Add(new(i + 1));
    Equal(false, (bool)method.Invoke(null, [ZDOMan.instance])!);
    Equal(1, ZDOMan.instance.DestructionQueue.Count);
    Equal(10001L, ZDOMan.instance.DestructionQueue[0].Id);
    Equal(1, ZRoutedRpc.instance.Sent.Count);
    Equal(10000, ZRoutedRpc.instance.Sent[0].Count);
    Equal(10000, ZRoutedRpc.instance.Sent[0].Ids.Count);
    Equal(true, (bool)method.Invoke(null, [ZDOMan.instance])!);
}

static void MarkerCreators()
{
    RegisterPiece("piece_workbench");
    BaseProtection.Configure([], ["Player_tombstone"]);
    ZDOMan.instance.Add(new(1, "piece_workbench", new(0, 0, 0)));
    ZDOMan.instance.Add(new ZDO(2, "piece_workbench", new(128, 0, 0)) { Creator = 55 });
    ZDOMan.instance.Add(new(3, "Player_tombstone", new(192, 0, 0)));
    ZDOMan.instance.Add(new ZDO(4, "unlisted_piece", new(256, 0, 0)) { Creator = 55 });
    var protectedZones = BaseProtection.GetExcluded(1);
    Equal(2, protectedZones.Count);
    True(protectedZones.Contains(new(2, 0)) && protectedZones.Contains(new(3, 0)));
    True(!protectedZones.Contains(new(0, 0)) && !protectedZones.Contains(new(4, 0)));
}

static void MarkerRadius()
{
    RegisterPiece("piece_workbench");
    BaseProtection.Configure([], []);
    ZDOMan.instance.Add(new ZDO(1, "piece_workbench", new(320, 0, 0)) { Creator = 55 });
    Equal(0, BaseProtection.GetExcluded(0).Count);
    var one = BaseProtection.GetExcluded(1);
    Equal(1, one.Count); True(one.Contains(new(5, 0)));
    var two = BaseProtection.GetExcluded(2);
    Equal(9, two.Count);
    for (var x = 4; x <= 6; x++)
        for (var y = -1; y <= 1; y++) True(two.Contains(new(x, y)));
    Equal(1, BaseProtection.GetExcluded(1).Count);
    Throws<ArgumentOutOfRangeException>(() => BaseProtection.GetExcluded(-1));
}

static void MarkerReconfigure()
{
    RegisterPiece("piece_workbench");
    RegisterPiece("forge");
    ZDOMan.instance.Add(new ZDO(1, "piece_workbench", new()) { Creator = 55 });
    ZDOMan.instance.Add(new ZDO(2, "forge", new(256, 0, 0)) { Creator = 55 });
    BaseProtection.Configure(["forge"], []);
    var previous = BaseProtection.GetExcluded(1);
    True(previous.Contains(new(0, 0)));
    BaseProtection.Configure(["piece_workbench"], []);
    var current = BaseProtection.GetExcluded(1);
    Equal(1, current.Count); True(current.Contains(new(4, 0)));
    True(!current.Contains(new(0, 0)));
    // Existing operation snapshots must not be modified when configuration replaces the cache.
    Equal(1, previous.Count); True(previous.Contains(new(0, 0)));
}

static void DefaultProtection()
{
    RegisterPiece("piece_workbench");
    RegisterPiece("piece_chest_wood");
    RegisterPiece("woodwall");
    RegisterPiece("fire_pit");
    var settings = new FreshWorldConfig(new ConfigFile()).Capture();
    var options = settings.Options;
    Equal(1, options.ZoneSafeZones);
    True(options.PieceBlacklist.SequenceEqual(["fire_pit"]));
    True(options.ProtectedObjects.Contains("Player_tombstone"));
    BaseProtection.Configure(options.PieceBlacklist, options.ProtectedObjects);
    ZDOMan.instance.Add(new(1, "piece_workbench", new())); // Unclaimed world object is not a player marker.
    ZDOMan.instance.Add(new ZDO(2, "piece_chest_wood", new(64, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new(3, "Player_tombstone", new(128, 0, 0)));
    ZDOMan.instance.Add(new ZDO(4, "woodwall", new(192, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(5, "fire_pit", new(640, 0, 0)) { Creator = 77 });
    var protectedZones = BaseProtection.GetExcluded(options.ZoneSafeZones);
    Equal(3, protectedZones.Count);
    True(protectedZones.SetEquals([new(1, 0), new(2, 0), new(3, 0)]));
    True(!BaseProtection.GetExcluded(2).Contains(new(10, 0)));
}

static void DefaultShipProtection()
{
    var options = new FreshWorldConfig(new ConfigFile()).Capture().Options;
    string[] ships = ["Raft", "Karve", "VikingShip", "VikingShip_Ashlands"];
    BaseProtection.Configure(options.PieceBlacklist, options.ProtectedObjects);
    for (var i = 0; i < ships.Length; i++)
    {
        RegisterPiece(ships[i]);
        ZDOMan.instance.Add(new ZDO(i * 2 + 1, ships[i], new(i * 512, 0, 0)) { Creator = 77 });
        ZDOMan.instance.Add(new(i * 2 + 2, ships[i], new(i * 512 + 256, 0, 0)));
    }
    Equal(0, BaseProtection.GetExcluded(0).Count);
    True(BaseProtection.GetExcluded(1).SetEquals([new(0, 0), new(8, 0), new(16, 0), new(24, 0)]));
    var protectedZones = BaseProtection.GetExcluded(2);
    Equal(36, protectedZones.Count);
    True(protectedZones.Contains(new(-1, -1)) && protectedZones.Contains(new(25, 1)));
    True(!protectedZones.Contains(new(4, 0)) && !protectedZones.Contains(new(12, 0)) &&
        !protectedZones.Contains(new(20, 0)) && !protectedZones.Contains(new(28, 0)));
}

static void EditableConfiguredProtection()
{
    RegisterPiece("piece_workbench");
    RegisterPiece("woodwall");
    RegisterPiece("fire_pit");
    ZNetScene.instance.RegisterPrefab("not_a_piece", new());
    var file = new ConfigFile();
    var config = new FreshWorldConfig(file);
    var initial = config.Capture().Options;
    BaseProtection.Configure(initial.PieceBlacklist, initial.ProtectedObjects);
    ZDOMan.instance.Add(new ZDO(1, "piece_workbench", new()) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(2, "fire_pit", new(64, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new(3, "woodwall", new(128, 0, 0)));
    ZDOMan.instance.Add(new(4, "Player_tombstone", new(192, 0, 0)));
    ZDOMan.instance.Add(new ZDO(5, "woodwall", new(256, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(6, "not_a_piece", new(320, 0, 0)) { Creator = 77 });
    var originalZones = BaseProtection.GetExcluded(1);
    True(originalZones.SetEquals([new(0, 0), new(3, 0), new(4, 0)]));

    file.Set("Protection", "PieceBlacklist", "fire_pit,piece_workbench,Player_tombstone");
    var updated = config.Capture().Options;
    BaseProtection.Configure(updated.PieceBlacklist, updated.ProtectedObjects);
    var protectedZones = BaseProtection.GetExcluded(1);
    True(protectedZones.SetEquals([new(3, 0), new(4, 0)]));

    // Replacing the blacklist restores removed IDs; it does not merge exclusions back from defaults.
    file.Set("Protection", "PieceBlacklist", "woodwall");
    updated = config.Capture().Options;
    BaseProtection.Configure(updated.PieceBlacklist, updated.ProtectedObjects);
    protectedZones = BaseProtection.GetExcluded(1);
    True(protectedZones.SetEquals([new(0, 0), new(1, 0), new(3, 0)]));
    True(updated.PieceBlacklist.SequenceEqual(["woodwall"]));

    file.Set("Protection", "PieceBlacklist", "");
    updated = config.Capture().Options;
    BaseProtection.Configure(updated.PieceBlacklist, updated.ProtectedObjects);
    True(BaseProtection.GetExcluded(1).SetEquals([new(0, 0), new(1, 0), new(3, 0), new(4, 0)]));
    True(originalZones.SetEquals([new(0, 0), new(3, 0), new(4, 0)])); // The original snapshot remains unchanged.
}

static void EmptyConfiguredProtection()
{
    RegisterPiece("piece_workbench");
    RegisterPiece("fire_pit");
    var file = new ConfigFile();
    var config = new FreshWorldConfig(file);
    file.Set("Protection", "PieceBlacklist", "");
    var options = config.Capture().Options;
    Equal(0, options.PieceBlacklist.Length);
    BaseProtection.Configure(options.PieceBlacklist, options.ProtectedObjects);
    ZDOMan.instance.Add(new ZDO(1, "piece_workbench", new()) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(2, "fire_pit", new(64, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new(3, "Player_tombstone", new(128, 0, 0))); // No creator metadata required.
    var protectedZones = BaseProtection.GetExcluded(1);
    True(protectedZones.SetEquals([new(0, 0), new(1, 0), new(2, 0)]));
    Equal(0, BaseProtection.GetExcluded(0).Count);
    Equal(15, BaseProtection.GetExcluded(2).Count);
}

static void BlacklistedZoneSharing()
{
    RegisterPiece("fire_pit");
    RegisterPiece("piece_workbench");
    var options = new FreshWorldConfig(new ConfigFile()).Capture().Options;
    BaseProtection.Configure(options.PieceBlacklist, options.ProtectedObjects);
    ZDOMan.instance.Add(new ZDO(1, "fire_pit", new()) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(2, "fire_pit", new(256, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(3, "piece_workbench", new(256, 0, 0)) { Creator = 77 });
    True(BaseProtection.GetExcluded(1).SetEquals([new(4, 0)]));
    var surrounding = BaseProtection.GetExcluded(2);
    Equal(9, surrounding.Count);
    True(surrounding.Contains(new(4, 0)) && !surrounding.Contains(new(0, 0)));
    True(!surrounding.Contains(new(1, 0)) && !surrounding.Contains(new(-1, 0)));
    Equal(0, BaseProtection.GetExcluded(0).Count);
}

static GameObject RegisterPiece(string name)
{
    var prefab = new GameObject();
    prefab.AddComponent(new Piece());
    ZNetScene.instance.RegisterPrefab(name, prefab);
    return prefab;
}

static void AutomaticPieceProtection()
{
    string[] pieces = ["woodwall", "stone_wall", "blackmarble_wall", "modded_piece", "Raft",
        "Cart", "piece_trap_troll", "piece_sapcollector", "planted_piece"];
    for (var i = 0; i < pieces.Length; i++)
    {
        RegisterPiece(pieces[i]);
        ZDOMan.instance.Add(new ZDO(i + 1, pieces[i], new(i * 256, 0, 0)) { Creator = 77 });
    }
    // Creator and network owner are separate; a natural Piece can be owned without being built.
    ZDOMan.instance.Add(new ZDO(100, "woodwall", new(-512, 0, 0)) { Owner = 987 });
    ZNetScene.instance.RegisterPrefab("not_a_piece", new());
    ZDOMan.instance.Add(new ZDO(101, "not_a_piece", new(-1024, 0, 0)) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(102, "unknown_prefab", new(-1536, 0, 0)) { Creator = 77 });
    Equal(0, BaseProtection.GetExcluded(0).Count);
    Equal(0, ZNetScene.instance.PrefabQueries.Count);
    var one = BaseProtection.GetExcluded(1);
    True(one.SetEquals(Enumerable.Range(0, pieces.Length).Select(i => new Vector2s(i * 4, 0))));
    var two = BaseProtection.GetExcluded(2);
    Equal(pieces.Length * 9, two.Count);
    for (var i = 0; i < pieces.Length; i++)
        for (var x = -1; x <= 1; x++)
            for (var y = -1; y <= 1; y++) True(two.Contains(new(i * 4 + x, y)));
    Equal(0, ZoneSystem.instance.Pokes); // No scene/zone loading is needed to protect these builds.
}

static void PrefabClassificationCache()
{
    var campfire = RegisterPiece("fire_pit");
    BaseProtection.Configure(["fire_pit"], []);
    var piece = RegisterPiece("woodwall");
    var natural = new GameObject();
    ZNetScene.instance.RegisterPrefab("tree", natural);
    for (var i = 0; i < 2000; i++)
    {
        ZDOMan.instance.Add(new ZDO(i * 3 + 1, "woodwall", new((i % 2) * 64, 0, 0)) { Creator = 77 });
        ZDOMan.instance.Add(new(i * 3 + 2, "tree", new(512, 0, 0)));
        ZDOMan.instance.Add(new(i * 3 + 3, "missing_prefab", new(1024, 0, 0)));
        ZDOMan.instance.Add(new ZDO(10000 + i, "fire_pit", new(1536, 0, 0)) { Creator = 77 });
    }
    var protection = BaseProtection.GetExcluded(2);
    Equal(12, protection.Count);
    Equal(3, ZNetScene.instance.PrefabQueries.Count);
    True(ZNetScene.instance.PrefabQueries.Values.All(count => count == 1));
    Equal(1, piece.ComponentQueries); Equal(1, natural.ComponentQueries);
    Equal(0, campfire.ComponentQueries);
    True(ReferenceEquals(protection, BaseProtection.GetExcluded(2)));
    True(ZNetScene.instance.PrefabQueries.Values.All(count => count == 1));
}

static void PrefabClassificationRefresh()
{
    ZDOMan.instance.Add(new ZDO(1, "late_piece", new()) { Creator = 77 });
    ZDOMan.instance.Add(new ZDO(2, "changed_prefab", new(128, 0, 0)) { Creator = 77 });
    ZNetScene.instance.RegisterPrefab("changed_prefab", new());
    Equal(0, BaseProtection.GetExcluded(1).Count);
    RegisterPiece("late_piece"); RegisterPiece("changed_prefab");
    typeof(BaseProtection).GetField("calculatedAt", BindingFlags.Static | BindingFlags.NonPublic)!
        .SetValue(null, DateTime.UtcNow.AddSeconds(-11));
    True(BaseProtection.GetExcluded(1).SetEquals([new(0, 0), new(2, 0)]));

    ZNetScene.instance.RegisterPrefab("changed_prefab", new());
    BaseProtection.InvalidateCache();
    True(BaseProtection.GetExcluded(1).SetEquals([new(0, 0)]));

    // A new run/world must not reuse either positive or negative prefab classifications.
    ZNetScene.instance = new();
    BaseProtection.Configure([], []);
    Equal(0, BaseProtection.GetExcluded(1).Count);
}

static void MissingPrefabRegistry()
{
    ZNetScene.instance = null!;
    Equal(0, BaseProtection.GetExcluded(0).Count);
    Throws<InvalidOperationException>(() => BaseProtection.GetExcluded(1));
}

static void OutsideMarkers()
{
    RegisterPiece("piece_workbench");
    BaseProtection.Configure([], ["Player_tombstone"]);
    ZDOMan.instance.Add(new ZDO(1, "piece_workbench", new(-192, 0, 128)) { Creator = 55 });
    ZDOMan.instance.Add(new ZDO(2, "piece_workbench", new(-192, 0, 128)) { Creator = 66 });
    ZDOMan.instance.Add(new(3, "Player_tombstone", new(-128, 0, 128)));
    var protectedZones = BaseProtection.GetExcluded(2);
    Equal(12, protectedZones.Count);
    for (var x = -4; x <= -1; x++)
        for (var y = 1; y <= 3; y++) True(protectedZones.Contains(new(x, y)));
}

static void MarkerInvalidation()
{
    BaseProtection.Configure([], ["Player_tombstone"]);
    ZDOMan.instance.Add(new(1, "Player_tombstone", new()));
    Equal(1, BaseProtection.GetExcluded(1).Count);
    ZDOMan.instance.Add(new(2, "Player_tombstone", new(320, 0, 0)));
    Equal(1, BaseProtection.GetExcluded(1).Count); // Intentional ten-second scan cache.
    BaseProtection.InvalidateCache();
    Equal(2, BaseProtection.GetExcluded(1).Count);
}

static void MarkerExpiry()
{
    BaseProtection.Configure([], ["Player_tombstone"]);
    ZDOMan.instance.Add(new(1, "Player_tombstone", new()));
    Equal(1, BaseProtection.GetExcluded(1).Count);
    ZDOMan.instance.Add(new(2, "Player_tombstone", new(320, 0, 0)));
    // Advance the private cache timestamp deterministically instead of sleeping ten seconds.
    typeof(BaseProtection).GetField("calculatedAt", BindingFlags.Static | BindingFlags.NonPublic)!
        .SetValue(null, DateTime.UtcNow.AddSeconds(-11));
    Equal(2, BaseProtection.GetExcluded(1).Count);
}

static ZDO TreasureChest(long id, Vector3 position, bool found = false)
{
    var zdo = new ZDO(id, "loot_chest_stone", position);
    zdo.Strings["TreasureMapChest.Biome".GetStableHashCode()] = "BlackForest";
    zdo.Bools["TreasureMapChest.HasBeenFound".GetStableHashCode()] = found;
    return zdo;
}

static ZDO TreasureSpawner(long id, Vector3 position)
{
    var zdo = new ZDO(id, "EL_SpawnController", position);
    // An opaque marker, not a BinaryFormatter fixture: protection must never deserialize it.
    zdo.Bytes["treasure_spawn".GetStableHashCode()] = [255];
    return zdo;
}

static void TreasureMarkers()
{
    var spawner = TreasureSpawner(1, new());
    var chest = TreasureChest(2, new());
    var found = TreasureChest(3, new(), found: true);
    var ordinary = new ZDO(4, "loot_chest_stone", new()) { Creator = 123 };
    var leader = new ZDO(5, "Troll", new());
    var add = new ZDO(6, "Greydwarf", new());
    leader.Strings["BountyID".GetStableHashCode()] = "owner/interval/biome";
    add.Strings["BountyID".GetStableHashCode()] = "owner/interval/biome";
    add.Bools["IsAdd".GetStableHashCode()] = true;
    foreach (var target in new[] { spawner, chest })
    {
        True(EpicLootProtection.IsTreasureObject(target));
        Equal(0L, target.Creator);
        GameWorld.RemoveZDO(target);
        True(target.Valid); Equal(0L, target.Owner);
    }
    foreach (var target in new[] { found, ordinary, leader, add, new ZDO(7, "Troll", new()) })
    {
        True(!EpicLootProtection.IsTreasureObject(target));
        GameWorld.RemoveZDO(target, true, false); True(!target.Valid);
    }
    spawner.Valid = false;
    True(!EpicLootProtection.IsTreasureObject(spawner));
}

static void TreasureSpawners()
{
    foreach (var kind in new[] { "pending", "uninitialized", "empty", "bounty", "placed", "other prefab" })
    {
        var zdo = kind == "other prefab" ? new ZDO(1, "other", new()) : TreasureSpawner(1, new());
        if (kind == "uninitialized") zdo.Bytes.Clear();
        if (kind == "empty") zdo.Bytes["treasure_spawn".GetStableHashCode()] = [];
        if (kind == "bounty") zdo.Bools["isBounty".GetStableHashCode()] = true;
        if (kind == "placed") zdo.Bools["placed".GetStableHashCode()] = true;
        if (kind == "other prefab") zdo.Bytes["treasure_spawn".GetStableHashCode()] = [255];
        Equal(kind == "pending", EpicLootProtection.IsTreasureObject(zdo));
        ZDOMan.instance.ClearObjects(); ZDOMan.instance.Add(zdo);
        var protection = new EpicLootProtection(true, false);
        Equal(kind == "pending" ? 1 : 0, protection.Capture());
        Equal(kind != "pending", protection.CanResetZone(new(0, 0)));
        GameWorld.RemoveZDO(zdo);
        Equal(kind == "pending", zdo.Valid);
    }
}

static ZDO PovObject(long id, string prefab, int sector, string? uid = null, string key = "pt_blight_zone")
{
    var zdo = new ZDO(id, prefab, new(sector * 64, 0, 0));
    if (uid != null) zdo.Strings[key.GetStableHashCode()] = uid;
    ZDOMan.instance.Add(zdo);
    return zdo;
}

static AlwaysProtectedObjects PovProtection()
{
    var pov = new PathOfValheimProtection(); pov.CaptureControllers();
    return new AlwaysProtectedObjects(Array.Empty<string>(), pov.IsProtectedObject);
}

static void PovAltars()
{
    PovObject(1, "PT_WardenAltar", 0); PovObject(2, "PT_PowerAltar", 2);
    PovObject(3, "PT_RuneMonolith", 3); PovObject(4, "PT_AzuriteVein", 4);
    var protection = PovProtection(); Equal(2, protection.Capture());
    True(!protection.CanResetZone(new(0, 0))); True(!protection.CanResetZone(new(2, 0)));
    True(protection.CanResetZone(new(1, 0))); True(protection.CanResetZone(new(3, 0)));
    True(protection.CanResetZone(new(4, 0)));
}

static void PovSwitches()
{
    var altar = PovObject(1, "PT_WardenAltar", 0);
    var controller = PovObject(2, "PT_CorruptionZone", 1, "event", "pt_blight_uid");
    var monolith = PovObject(3, "PT_RuneMonolith", 2, "event");
    var shrine = PovObject(4, "PT_BlightShrine", 3, "event", "pt_blight_uid");
    foreach (var protectAltars in new[] { true, false })
    foreach (var protectBlight in new[] { true, false })
    {
        var pov = new PathOfValheimProtection(protectAltars, protectBlight); pov.CaptureControllers();
        Equal(protectAltars, pov.IsProtectedObject(altar));
        Equal(protectBlight, pov.IsProtectedObject(controller));
        Equal(protectBlight, pov.IsProtectedObject(monolith));
        Equal(protectBlight, pov.IsProtectedObject(shrine));
        var explicitProtection = new AlwaysProtectedObjects(new[] { "PT_WardenAltar" }, pov.IsProtectedObject);
        True(explicitProtection.IsProtectedObject(altar)); True(!explicitProtection.CanResetZone(new(0, 0)));
    }
}

static void PovMerchants()
{
    var policy = new PathOfValheimProtection(false, false, false, true, false);
    var absolute = new AlwaysProtectedObjects([], policy.IsProtectedObject);
    var id = 1;
    foreach (var name in new[] { "PoV_Ragn", "PoV_Sigrid", "PoV_Wanderer" })
    {
        var merchant = PovObject(id, name, id * 2);
        True(!absolute.CanResetZone(new(id * 2, 0))); True(absolute.CanResetZone(new(id * 2 + 1, 0)));
        GameWorld.RemoveZDO(merchant, false, false, absolute); True(merchant.Valid && merchant.Owner == 0);
        True(!new PathOfValheimProtection(false, false, false, false, false).IsProtectedObject(merchant));
        ZDOMan.instance.DestroyZDO(merchant); True(!merchant.Valid); id++;
    }
}

static void PovTreasure()
{
    var id = 1;
    foreach (var state in new[] { -1, 0, 2, 3, 4 })
    foreach (var hasId in new[] { false, true })
    foreach (var prefab in new[] { "PoV_TreasureCache", "ordinary_chest" })
    {
        var cache = PovObject(id++, prefab, id, hasId ? "map-id" : "", "pt.tmap.cache");
        cache.Ints["pt.enc.state".GetStableHashCode()] = state;
        var policy = new PathOfValheimProtection(false, false, false, false, true);
        Equal(prefab == "PoV_TreasureCache" && hasId && (state == 0 || state == 2), policy.IsProtectedObject(cache));
    }
    var pending = PovObject(100, "PoV_TreasureCache", 100, "map", "pt.tmap.cache"); // Missing state = closed.
    var current = new PathOfValheimProtection(false, false, false, false, true);
    var absolute = new AlwaysProtectedObjects([], current.IsProtectedObject);
    True(!absolute.CanResetZone(new(100, 0))); True(absolute.CanResetZone(new(101, 0)));
    pending.Ints["pt.enc.state".GetStableHashCode()] = 2;
    True(current.IsProtectedObject(pending));
    pending.Ints["pt.enc.state".GetStableHashCode()] = 3;
    pending.Strings.Clear();
    var parent = PovObject(101, "parent", 101); parent.Spawned = pending.m_uid;
    GameWorld.RemoveZDO(parent, false, false, absolute);
    True(pending.Valid && !parent.Valid && pending.Owner == 0); True(!absolute.CanResetZone(new(100, 0)));
    True(!new PathOfValheimProtection(false, false, false, false, true).IsProtectedObject(pending));
    ZDOMan.instance.DestroyZDO(pending); True(!pending.Valid);
}

static void PreparePov(params string[] records)
{
    BepInEx.Bootstrap.Chainloader.PluginInfos["treextr.pathofvalheiman"] = new();
    PassiveTree.WorldKeys.Records.AddRange(records);
    RegisterPovPrefabs("PT_WardenAltar", "PT_PowerAltar", "PoV_HallsGate");
}

static void RegisterPovPrefabs(params string[] names)
{
    foreach (var name in names)
    {
        var prefab = new GameObject { name = name }; prefab.AddComponent(new ZNetView(new ZDO(0, name, new())));
        ZNetScene.instance.RegisterPrefab(name, prefab);
    }
}

static (PathOfValheimRepair? Repair, Exception? Error) RepairPov(Action<int>? onYield = null, Action? authority = null,
    IEnumerable<string>? protectedPrefabs = null)
{
    PathOfValheimRepair? repair = null; Exception? failure = null;
    using var lease = MaintenanceGate.Acquire();
    try
    {
        repair = new PathOfValheimRepair(authority ?? (() => { }), _ => { }, protectedPrefabs);
        using var run = new GuardedCoroutine(repair.Run(), () => true, e => failure = e, _ => { });
        var ticks = 0;
        while (run.MoveNext())
        {
            onYield?.Invoke(++ticks);
            if (ticks > 200) throw new Exception("repair did not finish");
        }
    }
    catch (Exception error) { failure = error; }
    Equal(0, Application.ListenerCount); True(ZNet.WorldSaveStarted == null);
    return (repair, failure);
}

static void PovRepair()
{
    PreparePov("pov_warden_altars_2_-64_0", "pov_warden_altar_1_-64_0", "pov_power_at_640_64",
        "pov_power_at_done_1", "pov_mpower_4", "unrelated_key");
    var before = PassiveTree.WorldKeys.Records.ToArray();
    var (repair, error) = RepairPov(); if (error != null) throw error;
    Equal(2, ZDOMan.instance.Created.Count); Equal(1, ZNet.instance.SaveCalls);
    Equal(0, ZoneSystem.instance.Pokes); Equal(2, ZDOMan.instance.Dirtied.Count);
    foreach (var zdo in ZDOMan.instance.Created)
    {
        True(zdo.IsValid() && zdo.Persistent && !zdo.Distant);
        Equal(ZDO.ObjectType.Prioritized, zdo.Type); Equal(ZDOMan.GetSessionID(), zdo.Owner);
        Equal(77f, zdo.GetPosition().y); Equal(0, zdo.Ints.Count); Equal(0L, zdo.Creator);
    }
    True(repair!.Summary.Contains("restored=2")); True(before.SequenceEqual(PassiveTree.WorldKeys.Records));
    (repair, error) = RepairPov(); True(error == null); True(repair!.Summary.Contains("existing=2"));
    Equal(2, ZDOMan.instance.Created.Count); Equal(1, ZNet.instance.SaveCalls); // No-op does not save.
}

static void PovGateRepair()
{
    PreparePov("pov_hallssites -10_3_8_2.20_0_512_1.30_0_32_0", "pov_hallsgate_m10_3 -520_210_75",
        "pov_hallsgate_20_0 1280_0_90", "pov_hallsgate_30_0 1920_0_110");
    var session = PovObject(1, "PoV_HallMapSession", 10); session.Strings[123] = "personal-progress-and-rewards";
    var moved = PovObject(2, "PoV_HallsGate", 300); moved.Strings["h.gsite".GetStableHashCode()] = "20_0";
    var worldKeys = PassiveTree.WorldKeys.Records.ToArray();
    var (repair, error) = RepairPov(); if (error != null) throw error;
    Equal(2, ZDOMan.instance.Created.Count); Equal(1, ZNet.instance.SaveCalls); Equal(0, ZoneSystem.instance.Pokes);
    var gate = ZDOMan.instance.Created.Single(z => z.GetString("h.gsite".GetStableHashCode()) == "-10_3");
    Equal(-520f, gate.GetPosition().x); Equal(210f, gate.GetPosition().z); Equal(77f, gate.GetPosition().y);
    Equal(1, gate.GetInt("h.gtheme".GetStableHashCode())); Equal(1, gate.GetInt("h.gvar".GetStableHashCode()));
    Equal(75, gate.GetInt("pt.enc.lvl".GetStableHashCode()));
    True(gate.Persistent && !gate.Distant); True(session.Valid && session.Owner == 0);
    Equal("personal-progress-and-rewards", session.Strings[123]); True(worldKeys.SequenceEqual(PassiveTree.WorldKeys.Records));
    True(repair!.Summary.Contains("restored=2, existing=1"));
    (repair, error) = RepairPov(); if (error != null) throw error;
    True(repair!.Summary.Contains("restored=0, existing=3")); Equal(1, ZNet.instance.SaveCalls);
}

static void PovSeatedGateRepair()
{
    PreparePov("pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_10", "pov_power_at_256_0");
    ZNetScene.instance.RegisterPrefab("PoV_HallsPadEdge", new GameObject());
    var survivor = PovObject(1, "PoV_HallsPadEdge", 10);
    var keys = PassiveTree.WorldKeys.Records.ToArray();
    var (repair, error) = RepairPov(); if (error != null) throw error;
    Equal("PT_PowerAltar".GetStableHashCode(), ZDOMan.instance.Created.Single().GetPrefab());
    True(repair!.Summary.Contains("restored=1, existing=0, skipped=1"));
    True(survivor.Valid && survivor.Owner == 0 && keys.SequenceEqual(PassiveTree.WorldKeys.Records));
}

static HallsPlacementStub PrepareHalls(string sites = "7_6_8_2", params string[] extra)
{
    PreparePov(["pov_hallssites " + sites, "pov_hallsplace 1", .. extra]);
    RegisterPovPrefabs("PoV_HallsPad", "PoV_HallsPadEdge");
    ZNet.instance.Dedicated = true;
    return HallsPlacementApi.Current = new HallsPlacementStub();
}

static void GenerateHallsArea(int x = 7, int z = 6)
{
    var site = new Vector2s(x, z);
    ZoneSystem.instance.AddGenerated(site);
    ZoneSystem.instance.AddGenerated(new(x + 1, z));
    ZoneSystem.instance.m_locationInstances[site] = new ZoneSystem.LocationInstance
    {
        m_placed = true, m_location = new(), m_position = ZoneSystem.GetZonePos(site)
    };
}

static PathOfValheimRepair RunHalls(params string[] protectedPrefabs)
{
    var (repair, error) = RepairPov(protectedPrefabs: protectedPrefabs);
    if (error != null) throw error;
    True(!GameWorld.HasPendingZoneCleanup);
    return repair!;
}

static void HallsRemoteRepair()
{
    var api = PrepareHalls("7_6_8_2.7_33_2_2.-25_-4_4_2.39_-24_16_2.-59_74_512_2.-30_-133_32_2.0_128_64_0");
    GenerateHallsArea(); GenerateHallsArea(7, 33);
    var session = PovObject(1, "PoV_HallMapSession", 20);
    session.Strings[123] = "progress";
    var protection = PovProtection();
    True(protection.CanResetZone(new(7, 6)) && protection.CanResetZone(new(7, 33)));
    var poked = new List<Vector2s>();
    ZoneSystem.instance.OnPoke = poked.Add;
    var repair = RunHalls();
    True(!repair.HasFailures && repair.Summary.Contains("restored=2") && repair.Summary.Contains("unexplored=5"));
    True(repair.HallsReport.Contains("7_6") && repair.HallsReport.Contains("BlackForest") &&
        repair.HallsReport.Contains("7_33") && repair.HallsReport.Contains("Swamp") && repair.HallsReport.Contains("0_128"));
    True(poked.Count > 0 && poked.All(GameWorld.IsGenerated));
    Equal(0, ZNet.instance.Peers.Count); Equal(1, ZNet.instance.SaveCalls);
    Equal(2, api.Spawns); Equal(2, api.KeyWrites);
    var gates = GameWorld.AllZDOs().Where(z => z.GetPrefab() == "PoV_HallsGate".GetStableHashCode()).ToArray();
    Equal(2, gates.Length);
    foreach (var (site, theme) in new[] { ("7_6", 1), ("7_33", 2) })
    {
        var gate = gates.Single(z => z.GetString("h.gsite".GetStableHashCode()) == site);
        Equal(theme, gate.GetInt("h.gtheme".GetStableHashCode()));
        var at = gate.GetPosition();
        True(!protection.CanResetZone(ZoneSystem.GetZone(at)));
        True(PassiveTree.WorldKeys.Records.Contains($"pov_hallsgate_{site} {Math.Round(at.x)}_{Math.Round(at.z)}_37"));
    }
    var before = PassiveTree.WorldKeys.Records.ToArray();
    var again = RunHalls();
    True(again.Summary.Contains("restored=0, existing=2"));
    Equal(1, ZNet.instance.SaveCalls); Equal(2, api.Spawns); Equal(2, api.KeyWrites);
    True(before.SequenceEqual(PassiveTree.WorldKeys.Records));
    True(session.Valid && session.Owner == 0 && session.Strings[123] == "progress");
    True(!GameWorld.IsGenerated(new(-25, -4)) && !GameWorld.IsGenerated(new(0, 128)));
}

static void HallsMissingKey()
{
    var api = PrepareHalls("-10_3_8_2");
    GenerateHallsArea(-10, 3);
    var gate = api.AddEntrance(new(-10, 3), Heightmap.Biome.BlackForest, new(-575.6f, 77, 192.3f), 75);
    var repair = RunHalls();
    True(repair.Summary.Contains("records=1"));
    Equal(1, ZNet.instance.SaveCalls); Equal(0, api.Spawns); Equal(1, api.KeyWrites);
    True(PassiveTree.WorldKeys.Records.Contains("pov_hallsgate_m10_3 -576_192_75"));
    True(gate.Valid && gate.Owner == 0 && gate.GetPosition().x == -575.6f);
    RunHalls();
    Equal(1, ZNet.instance.SaveCalls); Equal(1, api.KeyWrites);
}

static void HallsMissingPrefabs()
{
    PreparePov("pov_hallsplace 1", "pov_hallssites 7_6_8_2", "pov_hallsgate_7_6 512_384_37");
    GenerateHallsArea();
    var result = RunHalls();
    True(result.HasFailures && result.HallsReport.Contains("unavailable"));
    Equal(0, ZNet.instance.SaveCalls);
    Equal(0, ZDOMan.instance.Created.Count);
    Equal(0, ZoneSystem.instance.Pokes);
}

static void HallsConflictingGates()
{
    foreach (var duplicate in new[] { true, false })
    {
        Reset();
        var api = PrepareHalls("7_6_8_2", "pov_hallsgate_7_6 512_384_37");
        GenerateHallsArea();
        var moved = api.AddEntrance(new(7, 6), Heightmap.Biome.BlackForest, new(575, 77, 384));
        if (duplicate) api.AddEntrance(new(7, 6), Heightmap.Biome.BlackForest, new(512, 77, 384));
        var result = RunHalls();
        True(result.HasFailures && result.HallsReport.Contains("7_6") && moved.Valid);
        Equal(0, ZNet.instance.SaveCalls); Equal(0, api.KeyWrites); Equal(0, api.Spawns);
    }
}

static void HallsRejected()
{
    foreach (var change in new Action[] {
        () => PassiveTree.WorldKeys.Records.Remove("pov_hallsplace 1"),
        () => PassiveTree.WorldKeys.Records[0] += ".7_6_2_1",
        () => PassiveTree.WorldKeys.Records.Add("pov_hallsgate_7_6 corrupt"),
        () => ZoneSystem.instance = new(),
        () => { ZoneSystem.instance = new(); ZoneSystem.instance.AddGenerated(new(8, 6)); }
    })
    {
        Reset(); var api = PrepareHalls(); GenerateHallsArea(); change();
        RunHalls();
        Equal(0, ZNet.instance.SaveCalls); Equal(0, ZoneSystem.instance.Pokes);
        Equal(0, api.Spawns); Equal(0, api.KeyWrites);
    }
    Reset(); PrepareHalls("7_6_8_2", "pov_power_at_256_0"); GenerateHallsArea();
    HallsPlacementApi.Current = null;
    var repair = RunHalls();
    True(repair.HasFailures);
    Equal("PT_PowerAltar".GetStableHashCode(), ZDOMan.instance.Created.Single().GetPrefab());
    Equal(0, ZoneSystem.instance.Pokes);
}

static void HallsExpandedRepair()
{
    var api = PrepareHalls("7_6_8_2", "pov_hallsgate_7_6 512_384_15");
    GenerateHallsArea(); ZoneSystem.instance.AddGenerated(new(9, 6));
    api.Obstructed = p => p.x < 550;
    api.Candidate = (anchor, spread) => new Vector3(anchor.x + (spread < 128 ? 64 : 128), 77, anchor.z);
    var repair = RunHalls();
    True(!repair.HasFailures); Equal(1, api.Spawns);
    var gate = GameWorld.AllZDOs().Single(z => z.GetPrefab() == "PoV_HallsGate".GetStableHashCode());
    True(gate.GetPosition().x >= 550);
    Equal(1, PassiveTree.WorldKeys.Records.Count(line => line.StartsWith("pov_hallsgate_7_6 ")));
    True(!PassiveTree.WorldKeys.Records.Contains("pov_hallsgate_7_6 512_384_15"));
}

static void HallsUnexploredNeighbor()
{
    var api = PrepareHalls();
    var anchor = new Vector2s(7, 6);
    ZoneSystem.instance.AddGenerated(anchor);
    api.Obstructed = p => ZoneSystem.GetZone(p) == anchor;
    var poked = new List<Vector2s>();
    ZoneSystem.instance.OnPoke = poked.Add;
    RunHalls();
    True(poked.All(z => z == anchor) && !GameWorld.IsGenerated(new(8, 6)));
    Equal(0, api.Spawns); Equal(0, api.KeyWrites);
}

static void HallsRetired()
{
    var api = PrepareHalls("-7_6_8_2.7_-33_2_2", "pov_hallsgone 1_9_2.m7_6_8",
        "pov_hallsdefer 7_-33.-2_0", "pov_hallsgate_m7_6 -384_384_37", "pov_hallsgate_7_m33 512_-2112_37");
    GenerateHallsArea(-7, 6); GenerateHallsArea(7, -33);
    var keys = PassiveTree.WorldKeys.Records.ToArray();
    var repair = RunHalls();
    True(repair.Summary.Contains("skipped=2") && keys.SequenceEqual(PassiveTree.WorldKeys.Records));
    Equal(0, ZNet.instance.SaveCalls); Equal(0, ZoneSystem.instance.Pokes);
    Equal(0, api.Spawns); Equal(0, api.KeyWrites);
}

static void HallsProtected()
{
    foreach (var name in new[] { "guard_stone", "player_workbench", "Player_tombstone", "custom_marker",
        "Player", "PT_WardenAltar", "PoV_HallMapSession", "PT_BlightShrine", "PoV_HallsPadEdge" })
    {
        Reset(); var api = PrepareHalls(); GenerateHallsArea();
        api.Obstructed = p => p.x != 512 || p.z != 384; // Offer just one fit, including during the sweep.
        var obj = new ZDO(1, name, new(name == "guard_stone" ? 563 : 532, 77, 384))
        {
            Persistent = true, Creator = name == "player_workbench" ? 1 : 0
        };
        ZDOMan.instance.Add(obj);
        var result = RunHalls("custom_marker");
        True(result.HasFailures && obj.Valid && obj.Owner == 0);
        Equal(0, api.Spawns); Equal(0, api.KeyWrites); Equal(0, ZoneSystem.instance.Pokes);
    }
}

static void HallsFootprint()
{
    // The gate fits in 8,6 but the pad radius crosses into 9,6. Only offer this location.
    var api = PrepareHalls(); GenerateHallsArea();
    api.Candidate = (_, _) => new Vector3(528, 77, 384);
    api.Obstructed = p => p.x != 528 || p.z != 384;
    var area = ZoneSystem.instance;
    var root = area.AddRoot(new(8, 6));
    var repair = RunHalls();
    True(repair.HasFailures && !area.HasRoot(new(9, 6)) && !GameWorld.IsGenerated(new(9, 6)));
    Equal(0, api.Spawns); Equal(0, area.Pokes);
    area.AddGenerated(new(9, 6));
    repair = RunHalls();
    True(!repair.HasFailures && GameWorld.TryGetRoot(new(8, 6), out var existing) && ReferenceEquals(root, existing));
    Equal(1, api.Spawns); Equal(1, area.Pokes);
}

static void HallsSweep()
{
    var api = PrepareHalls(); GenerateHallsArea();
    ZoneSystem.instance.AddGenerated(new(11, 6));
    api.Candidate = (_, _) => null;
    api.Obstructed = point => point.x < 680;
    var result = RunHalls();
    True(!result.HasFailures); Equal(1, api.Spawns); Equal(1, api.KeyWrites);
    var gate = GameWorld.AllZDOs().Single(z => z.GetPrefab() == "PoV_HallsGate".GetStableHashCode());
    Equal(new Vector2s(11, 6), ZoneSystem.GetZone(gate.GetPosition()));
    True(!GameWorld.IsGenerated(new(9, 6)) && !GameWorld.IsGenerated(new(10, 6)));
}

static void HallsLoaded()
{
    var api = PrepareHalls(); GenerateHallsArea();
    api.LoadedOnly = true;
    ZoneSystem.instance.AddRoot(new(8, 6));
    var result = RunHalls();
    True(!result.HasFailures && api.Spawns == 1);
    Reset();
    api = PrepareHalls("2_2_2_2.7_6_8_2"); GenerateHallsArea();
    api.Obstructed = _ => true;
    result = RunHalls();
    True(result.HallsReport.StartsWith("Halls BlackForest 7_6") && result.HallsReport.Contains("search origin") &&
        result.HallsReport.Contains("PoVFree=") && result.HallsReport.Contains("Ungenerated="));
}

static (HallsPlacementStub Api, ZDO Proxy, ZDO Sky, ZDO Outside) VanillaSite(string sites = "7_6_8_2")
{
    var api = PrepareHalls(sites); GenerateHallsArea();
    api.Obstructed = _ => true;
    var zone = ZoneSystem.instance.m_locationInstances[new(7, 6)];
    zone.m_location.m_prefab.name = "Crypt3"; zone.m_location.m_exteriorRadius = 11;
    var proxy = new ZDO(1, "LocationProxy", zone.m_position) { Persistent = true };
    proxy.Set("location".GetStableHashCode(), "Crypt3".GetStableHashCode());
    var sky = new ZDO(2, "DungeonGenerator", new(469, 5000, 384));
    var outside = new ZDO(3, "Rock", new(477, 78, 384));
    foreach (var obj in new[] { proxy, sky, outside }) ZDOMan.instance.Add(obj);
    return (api, proxy, sky, outside);
}

static void HallsReplace()
{
    var (api, proxy, sky, outside) = VanillaSite();
    var zs = ZoneSystem.instance;
    var cached = zs.m_locationInstances[new(7, 6)];
    cached.m_placed = false;
    var other = cached;
    other.m_position = new(1280, 0, 960);
    zs.m_locationIDCache[1] = [cached, other];
    zs.m_locationGroupCache["crypt"] = [cached];
    zs.m_locationMaxGroupCache["crypt"] = [cached];
    True(RunHalls().HallsReport.Contains("replaced Crypt3"));
    True(!proxy.Valid && !sky.Valid && outside.Valid && GameWorld.IsGenerated(new(7, 6)));
    True(!ZoneSystem.instance.m_locationInstances.ContainsKey(new(7, 6)));
    True(zs.m_locationIDCache[1].Single().m_position.x == 1280 &&
        zs.m_locationGroupCache["crypt"].Count == 0 && zs.m_locationMaxGroupCache["crypt"].Count == 0);
    True(RunHalls().HallsReport.Contains("standing") && api.Spawns == 1);
    Reset();
    (api, proxy, sky, outside) = VanillaSite();
    api.Obstructed = _ => false;
    True(!RunHalls().HasFailures && api.Spawns == 1 && proxy.Valid && sky.Valid);
}

static void HallsWrongSite()
{
    foreach (var row in new[] { "8_6_8_2", "7_6_8_0", "7_6_8_1", "7_6_2_2", "7_6_8_2.7_6_8_2" })
    {
        Reset();
        var (api, proxy, sky, outside) = VanillaSite(row);
        RunHalls();
        True(proxy.Valid && sky.Valid && outside.Valid && api.Spawns == 0 &&
            ZoneSystem.instance.m_locationInstances.ContainsKey(new(7, 6)));
    }
}

static void HallsWetCenter()
{
    var (api, proxy, sky, outside) = VanillaSite();
    api.WetCenter = true;
    True(RunHalls().HallsReport.Contains("replaced Crypt3") && !proxy.Valid && !sky.Valid && outside.Valid);
    var gate = GameWorld.AllZDOs().Single(z => z.GetPrefab() == "PoV_HallsGate".GetStableHashCode());
    Equal(451f, gate.GetPosition().x);
}

static void HallsReplaceInterrupted()
{
    var (api, proxy, sky, outside) = VanillaSite();
    api.OmitEdge = true;
    var (result, error) = RepairPov();
    True(error is InvalidOperationException && error.Message.Contains("unverified replacement"));
    True(!proxy.Valid && !sky.Valid && outside.Valid && result!.HallsReport.Contains("Crypt3 removed"));
    True(RunHalls().HasFailures && api.Spawns == 1);
}

static void HallsReplaceDenied()
{
    foreach (var reason in new[] { "seat", "proxy", "sky proxy", "building", "tombstone", "location", "session", "site", "overlap", "player", "altar" })
    {
        Reset();
        var (api, proxy, sky, outside) = VanillaSite();
        switch (reason)
        {
            case "seat": api.RejectReplacement = true; break;
            case "proxy": proxy.Ints.Clear(); break;
            case "sky proxy": proxy.SetPosition(new(448, 5000, 384)); break;
            case "overlap": ZoneSystem.instance.m_locationInstances[new(9, 6)] = new()
                { m_location = new() { m_exteriorRadius = 124 }, m_position = new(576, 0, 384) }; break;
            case "building": outside.Creator = 10; break;
            case "player": ZNet.instance.Peers.Add(new() { m_refPos = new(512, 30, 384) }); break;
            case "altar": ZDOMan.instance.Add(new ZDO(4, "PT_PowerAltar", proxy.GetPosition())); break;
            case "tombstone": ZDOMan.instance.Add(new ZDO(4, "Player_tombstone", proxy.GetPosition())); break;
            case "session": ZDOMan.instance.Add(new ZDO(4, "PoV_HallMapSession", sky.GetPosition())); break;
            case "location": ZoneSystem.instance.m_locationInstances[new(7, 6)].m_location.m_prefab.name = "Other"; break;
            case "site": api.OnFit = () => PassiveTree.WorldKeys.Records.Add("pov_hallsgone 7_6_8"); break;
        }
        var result = RunHalls();
        True((result.HasFailures || reason == "site") && proxy.Valid && sky.Valid && outside.Valid);
        if (reason == "altar") True(result.HallsReport.Contains("protected PT_PowerAltar"));
        if (reason == "player") True(result.HallsReport.Contains("player nearby"));
        True(api.Spawns == 0 && api.KeyWrites == 0 && ZoneSystem.instance.m_locationInstances.ContainsKey(new(7, 6)));
    }
}

static void HallsPlacementFailure()
{
    var api = PrepareHalls(); GenerateHallsArea();
    api.Obstructed = _ => true;
    var repair = RunHalls();
    True(repair.HasFailures && repair.HallsReport.Contains("7_6"));
    Equal(0, api.Spawns); Equal(0, api.KeyWrites);
    Reset(); api = PrepareHalls(); GenerateHallsArea();
    api.OmitEdge = true;
    repair = RunHalls();
    True(repair.HasFailures && repair.Summary.Contains("restored=0")); Equal(1, api.Spawns);
    RunHalls();
    Equal(1, api.Spawns);
}

static void HallsRaces()
{
    var api = PrepareHalls(); GenerateHallsArea();
    ZNet.instance.OnSave = () => PassiveTree.WorldKeys.Records[0] = "pov_hallssites 7_6_2_2";
    RunHalls();
    Equal(1, ZNet.instance.SaveCalls); Equal(0, api.Spawns); Equal(0, api.KeyWrites);
    foreach (var duringFit in new[] { false, true })
    {
        Reset(); api = PrepareHalls(); GenerateHallsArea();
        ZoneSystem.instance.AddGenerated(new(10, 6));
        ZDO? native = null;
        void Arrive()
        {
            // Simulate PoV choosing a different spot in the last fit after loading.
            // Only a world-wide identity check detects this gate outside the footprint.
            if (native != null || ZoneSystem.instance.Pokes == 0) return;
            native = api.AddEntrance(new(7, 6), Heightmap.Biome.BlackForest, new(640, 77, 384));
            if (!duringFit) PassiveTree.WorldKeys.Records.Add("pov_hallsgate_7_6 640_384_37");
        }
        if (duringFit) api.OnFit = Arrive;
        else WorldGenerator.instance.OnHeight = Arrive;
        var result = RunHalls();
        True(native != null && native.IsValid()); Equal(0, api.Spawns); Equal(0, api.KeyWrites);
        // A gate alone may still be mid-creation. Leave it for the next command,
        // while a complete gate plus key can be reported as already restored.
        True(!result.HasFailures && result.Summary.Contains(duringFit ? "skipped=1" : "existing=1"));
        var repeat = RunHalls();
        True(!repeat.HasFailures && repeat.Summary.Contains(duringFit ? "records=1" : "existing=1"));
        Equal(0, api.Spawns); Equal(duringFit ? 1 : 0, api.KeyWrites);
    }
}

static void HallsCancel()
{
    var api = PrepareHalls(); GenerateHallsArea();
    var authorized = true;
    ZoneSystem.instance.OnPoke = _ => authorized = false;
    var (_, error) = RepairPov(authority: () => { if (!authorized) throw new OperationCanceledException(); });
    True(!authorized && error is OperationCanceledException);
    Equal(0, api.Spawns); Equal(0, api.KeyWrites);
    True(!GameWorld.HasPendingZoneCleanup);
}

static void PovGateInvalid()
{
    var cases = new[] {
        new[] { "pov_hallssites 10_0_8_0" }, // No placement: never use the site center.
        new[] { "pov_hallsgate_10_0 640_0_10" }, // No site/theme.
        new[] { "pov_hallssites 10_0_999_0", "pov_hallsgate_10_0 640_0_10" },
        new[] { "pov_hallssites 10_0_8_3", "pov_hallsgate_10_0 640_0_10" },
        new[] { "pov_hallssites 10_0_8_0.10_0_2_1", "pov_hallsgate_10_0 640_0_10" },
        new[] { "pov_hallssites 10_0_8_0.10_0_8_99", "pov_hallsgate_10_0 640_0_10" },
        new[] { "pov_hallssites 10_0_8_0.10_0_8_0_extra", "pov_hallsgate_10_0 640_0_10" },
        new[] { "pov_hallssites -10_0_8_0", "pov_hallsgate_-10_0 -640_0_10" },
        new[] { "pov_hallssites 10_0_8_0", "pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_10" },
        new[] { "pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_10", "pov_hallsgate_10_0 640_0_20" },
        new[] { "pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 NaN_0_10" },
        new[] { "pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_0" },
        new[] { "pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 2147483647_0_10" },
        new[] { "pov_hallssites 10_0_8_0", "pov_hallsgate_t10_0_123 640_0_10" },
        new[] { "pov_hallsgate_10_0 640_0_10_extra" }
    };
    foreach (var records in cases)
    {
        Reset(); PreparePov(records); True(RepairPov().Error == null);
        Equal(0, ZNet.instance.SaveCalls); Equal(0, ZDOMan.instance.Created.Count);
    }
    Reset(); PreparePov("pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_10");
    PovObject(1, "PoV_HallsGate", 10); // Unknown identity at exact position is ambiguous, never adopted.
    True(RepairPov().Repair!.Summary.Contains("skipped=1")); Equal(0, ZDOMan.instance.Created.Count);
}

static void PovGateRaces()
{
    foreach (var heightHook in new[] { false, true })
    for (var change = 0; change < 4; change++)
    {
        Reset(); PreparePov("pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_10");
        Action mutate = () => {
            if (change == 0) PassiveTree.WorldKeys.Records.Clear();
            else if (change == 1) PassiveTree.WorldKeys.Records[1] = "pov_hallsgate_10_0 640_0_20";
            else if (change == 2) PassiveTree.WorldKeys.Records[0] = "pov_hallssites 10_0_2_0";
            else PovObject(1, "PoV_HallsGate", 300).Strings["h.gsite".GetStableHashCode()] = "10_0";
        };
        if (heightHook) WorldGenerator.instance.OnHeight = mutate; else ZNet.instance.OnSave = mutate;
        True(RepairPov().Error == null); Equal(0, ZDOMan.instance.Created.Count);
    }
}

static void PovGateFailure()
{
    PreparePov("pov_hallssites 10_0_8_0", "pov_hallsgate_10_0 640_0_10");
    var session = PovObject(1, "PoV_HallMapSession", 10);
    ZDOMan.instance.OnSet = (_, key) => { if (key == "h.gtheme".GetStableHashCode()) throw new Exception("injected gate metadata failure"); };
    True(RepairPov().Error != null); Equal(1, ZDOMan.instance.Created.Count);
    True(ZDOMan.instance.Destroyed.SequenceEqual(ZDOMan.instance.Created)); True(session.Valid && session.Owner == 0);
    Equal(0, ZDOMan.instance.Dirtied.Count);
}

static void PovRepairAmbiguity()
{
    PreparePov("pov_warden_altars_2_-64_0", "pov_power_at_128_0", "pov_power_at_256_0", "pov_power_at_260_0",
        "pov_power_at_invalid", "pov_power_at_2147483647_0", "pov_power_at_done_1");
    ZDOMan.instance.Add(new(1, "PT_WardenAltar", new(-63.5f, 100, 0.5f)));
    ZDOMan.instance.Add(new(2, "PT_PowerAltar", new(150, -30, 0))); // Moved / nearby altar, not safe to duplicate.
    var (repair, error) = RepairPov(); True(error == null); True(repair!.Summary.Contains("existing=1, skipped=3, invalid records=2"));
    Equal(0, ZNet.instance.SaveCalls); Equal(0, ZDOMan.instance.Created.Count);
}

static void PovRepairUnavailable()
{
    var cases = new Action[] {
        () => BepInEx.Bootstrap.Chainloader.PluginInfos.Clear(),
        () => BepInEx.Bootstrap.Chainloader.PluginInfos["treextr.pathofvalheiman"].Instance = new object(),
        () => PassiveTree.WorldKeys.Synced = false,
        () => ZNetScene.instance = new(),
        () => ZNetScene.instance.GetPrefab("PT_WardenAltar".GetStableHashCode())!.GetComponent<ZNetView>()!.m_persistent = false
    };
    foreach (var change in cases)
    {
        Reset(); PreparePov("pov_warden_altars_2_64_0"); change();
        True(RepairPov().Error != null); Equal(0, ZNet.instance.SaveCalls); Equal(0, ZDOMan.instance.Created.Count);
    }
}

static void PovRepairSaveFailure()
{
    foreach (var ignore in new[] { true, false })
    {
        Reset(); PreparePov("pov_warden_altars_2_64_0");
        ZNet.instance.IgnoreSave = ignore; if (!ignore) ZNet.instance.SaveError = "injected save failure";
        True(RepairPov().Error != null); Equal(1, ZNet.instance.SaveCalls); Equal(0, ZDOMan.instance.Created.Count);
    }
}

static void PovRepairSaveRace()
{
    foreach (var removeRecord in new[] { true, false })
    {
        Reset(); PreparePov("pov_warden_altars_2_64_0");
        ZNet.instance.OnSave = () => {
            if (removeRecord) PassiveTree.WorldKeys.Records.Clear();
            else ZDOMan.instance.Add(new(1, "PT_WardenAltar", new(64, 30, 0)));
        };
        True(RepairPov().Error == null); Equal(0, ZDOMan.instance.Created.Count);
    }
}

static void PovRepairPlacementRace()
{
    PreparePov("pov_warden_altars_2_64_0");
    WorldGenerator.instance.OnHeight = () => ZDOMan.instance.Add(new(1, "PT_WardenAltar", new(64, 30, 0)));
    True(RepairPov().Error == null); Equal(0, ZDOMan.instance.Created.Count);
    Reset(); PreparePov("pov_warden_altars_2_64_0", "pov_power_at_256_0");
    var waits = 0;
    var (_, error) = RepairPov(_ => {
        if (ZDOMan.instance.Created.Count != 1) return;
        if (waits++ == 0) { ZNet.instance.Saving = true; Time.timeScale = 0; }
        else if (waits == 3) { ZNet.instance.Saving = false; Time.timeScale = 1; }
    });
    if (error != null) throw error; Equal(2, ZDOMan.instance.Created.Count); True(waits >= 3);
}

static void PovRepairCancellation()
{
    PreparePov("pov_warden_altars_2_64_0"); ZNet.instance.HoldSave = true;
    var authorized = true;
    True(RepairPov(_ => { if (ZNet.instance.SaveCalls > 0) authorized = false; },
        () => { if (!authorized) throw new Exception("authority revoked"); }).Error != null);
    Equal(0, ZDOMan.instance.Created.Count);
    Reset(); PreparePov("pov_warden_altars_2_64_0");
    True(RepairPov(_ => ZoneSystem.instance = new()).Error != null); Equal(0, ZDOMan.instance.Created.Count);
}

static void PovRepairCreationFailure()
{
    PreparePov("pov_warden_altars_2_64_0", "pov_power_at_256_0");
    var old = new ZDO(1, "unrelated", new(64, 0, 0)); ZDOMan.instance.Add(old);
    ZDOMan.instance.OnRotate = _ => throw new Exception("injected rotation failure");
    True(RepairPov().Error != null); Equal(1, ZDOMan.instance.Created.Count);
    True(ZDOMan.instance.Destroyed.SequenceEqual(ZDOMan.instance.Created)); True(old.IsValid());
    Equal(0, ZDOMan.instance.Dirtied.Count);
}

static void PovBlight()
{
    foreach (var state in new[] { -1, 0, 1, 2, 3, 4 })
    {
        ZDOMan.instance.ClearObjects();
        var controller = PovObject(1, "PT_CorruptionZone", 0, "event", "pt_blight_uid");
        controller.Ints["pt_blight_state".GetStableHashCode()] = state;
        var altar = PovObject(2, "PT_BlightAltar", 1, "event", "pt_blight_uid");
        var monolith = PovObject(3, "PT_RuneMonolith", 2, "event"); // Borrowed: own=false.
        var vein = PovObject(4, "PT_AzuriteVein", 3, "event");
        var boss = PovObject(5, "fallback_champion", 4, "event"); boss.Bools["pt_blight_warden".GetStableHashCode()] = true;
        var mob = PovObject(6, "ordinary_blight_mob", 5, "event"); mob.Bools["pt_blight".GetStableHashCode()] = true;
        var orphan = PovObject(7, "PT_RuneMonolith", 6, "missing"); orphan.Bools["pt_blight_own".GetStableHashCode()] = true;
        var unlinked = PovObject(8, "PT_RuneMonolith", 7);
        var wrongKey = PovObject(9, "PT_BlightAltar", 8, "event");
        var shrine = PovObject(10, "PT_BlightShrine", 10, "event", "pt_blight_uid");
        var orphanShrine = PovObject(11, "PT_BlightShrine", 11, "other", "pt_blight_uid");
        var wrongShrineKey = PovObject(12, "PT_BlightShrine", 12, "event");
        var protection = PovProtection(); var active = state >= 0 && state <= 2;
        Equal(active ? 5 : 0, protection.Capture());
        foreach (var objective in new[] { controller, altar, monolith, boss, shrine })
            Equal(active, protection.IsProtectedObject(objective));
        foreach (var other in new[] { vein, mob, orphan, unlinked, wrongKey, orphanShrine, wrongShrineKey })
            True(!protection.IsProtectedObject(other));
        True(protection.CanResetZone(new(3, 0))); // Replenished veins do not reserve their sectors.
        True(protection.CanResetZone(new(9, 0))); // Never a circle around the controller.
    }
}

static void PovBlightLifetime()
{
    var monolith = PovObject(1, "PT_RuneMonolith", 2, "late");
    var protection = PovProtection(); Equal(0, protection.Capture());
    True(protection.CanResetZone(new(2, 0)));
    var controller = PovObject(2, "PT_CorruptionZone", 10, "late", "pt_blight_uid");
    UnityEngine.Time.frameCount++;
    True(!protection.CanResetZone(new(2, 0))); // Controller is elsewhere and arrived after a miss.
    controller.Ints["pt_blight_state".GetStableHashCode()] = 3;
    True(protection.IsProtectedObject(monolith));
    True(!protection.CanResetZone(new(2, 0)));
    var next = PovProtection(); Equal(0, next.Capture()); True(next.CanResetZone(new(2, 0)));
    controller.Ints["pt_blight_state".GetStableHashCode()] = 1;
    True(!next.CanResetZone(new(2, 0))); // Known controller state is read live.
    monolith.Strings.Remove("pt_blight_zone".GetStableHashCode());
    GameWorld.RemoveZDO(monolith, false, false, next); True(monolith.Valid);
    // Clearing a claim during normal cleanup does not expose a recorded objective to a
    // cross-sector Spawned connection later in the same run. It is ordinary next run.
    controller.Valid = false;
    var afterRemoval = PovProtection(); Equal(0, afterRemoval.Capture());
    True(afterRemoval.CanResetZone(new(2, 0)));

    var duplicate = PovObject(3, "PT_CorruptionZone", 10, "duplicate", "pt_blight_uid");
    duplicate.Ints["pt_blight_state".GetStableHashCode()] = 3;
    var duplicateStone = PovObject(4, "PT_RuneMonolith", 4, "duplicate");
    var duplicateRun = PovProtection(); True(!duplicateRun.IsProtectedObject(duplicateStone));
    PovObject(5, "PT_CorruptionZone", 11, "duplicate", "pt_blight_uid");
    UnityEngine.Time.frameCount++;
    True(duplicateRun.IsProtectedObject(duplicateStone));
}

static void PovDeletion()
{
    var child = PovObject(2, "PT_BlightAltar", 9, "event", "pt_blight_uid");
    PovObject(3, "PT_CorruptionZone", 10, "event", "pt_blight_uid");
    var parent = PovObject(1, "spawner", 0); parent.Spawned = child.m_uid;
    var protection = PovProtection(); protection.Capture();
    GameWorld.RemoveZDO(parent, false, false, protection);
    True(!parent.Valid && child.Valid); Equal(0L, child.Owner);
    var altar = PovObject(4, "PT_WardenAltar", 1);
    GameWorld.RemoveZDO(altar, false, false, protection); True(altar.Valid); Equal(0L, altar.Owner);
    try
    {
        GameWorld.CompleteZoneDeletions(new() { new(9, 0) }, false, false, protection);
        throw new Exception("Protected event objective accepted for group deletion.");
    }
    catch (InvalidOperationException) { }
    // PoV's normal cleanup calls the game, never FreshWorld's deletion helper.
    ZDOMan.instance.DestroyZDO(child); True(!child.Valid);
}

static void MirrorTotemRetention()
{
    var zone = new Vector2s(0, 0);
    ZoneSystem.instance.AddGenerated(zone);
    var placed = PovObject(1, "PoV_MirrorTotem", 0, "captured", "pt.mirror.rec");
    placed.Ints["pt.mirror.lvl".GetStableHashCode()] = 7;
    placed.Owner = 42;
    var empty = PovObject(2, "PoV_MirrorTotem", 0);
    var ordinary = PovObject(3, "rock4_copper", 0);
    ordinary.Spawned = placed.m_uid;
    var item = PovObject(4, "PT_MirrorTotem", 0);
    var fullItem = PovObject(5, "PT_MirrorTotemFull", 0);
    var mirror = PovObject(6, "PoV_Mirror", 0);

    var pov = new PathOfValheimProtection(false, false, false, false, false);
    pov.IndexSavedObject(placed);
    True(pov.HasRetainableObjects);
    var reset = new ProbeReset(new() { RetainObject = zdo => pov.ShouldRetainObject(zdo, false) });
    True(reset.Run(zone));
    True(!GameWorld.IsGenerated(zone) && placed.IsValid() && empty.IsValid());
    True(!ordinary.IsValid() && !item.IsValid() && !fullItem.IsValid() && !mirror.IsValid());
    True(placed.Owner == 42 && placed.GetString("pt.mirror.rec".GetStableHashCode()) == "captured");
    Equal(7, placed.GetInt("pt.mirror.lvl".GetStableHashCode()));
}

static void RunicVeinRetention()
{
    var zone = new Vector2s(0, 0);
    ZoneSystem.instance.AddGenerated(zone);
    var natural = new ZDO(2, "PT_VeinHotIron", new()) { Owner = 42 };
    natural.Bools[PathOfValheimProtection.RunicSeeded] = true;
    natural.Ints["health".GetStableHashCode()] = 17;
    var ordinary = new ZDO(1, "rock4_copper", new()) { Spawned = natural.m_uid };
    var unseeded = new ZDO(3, "PT_VeinHotIron", new());
    foreach (var item in new[] { ordinary, natural, unseeded }) ZDOMan.instance.Add(item);
    var reset = new ProbeReset(new() { RetainObject = PathOfValheimProtection.IsNaturalRunicVein });
    True(reset.Run(zone));
    True(!GameWorld.IsGenerated(zone) && !ordinary.Valid && !unseeded.Valid);
    True(ReferenceEquals(natural, GameWorld.GetZDOs(zone).Single()) && natural.Owner == 42);
    Equal(17, natural.GetInt("health".GetStableHashCode()));
}

static void PovVegetationNeighbors()
{
    var zone = new Vector2s(0, 0); var hash = "PT_AzuriteVein".GetStableHashCode();
    True(!GameWorld.HasRemainingPrefabNearZone(zone, hash, 6));
    var vein = new ZDO(1, "PT_AzuriteVein", new(37, 800, 0)); ZDOMan.instance.Add(vein);
    True(GameWorld.HasRemainingPrefabNearZone(zone, hash, 6)); // Neighbor sector, vertical offset ignored.
    True(!GameWorld.HasRemainingPrefabNearZone(new(-1, 0), hash, 6));
    ZDOMan.instance.DeferDeletion = true; ZDOMan.instance.DestroyZDO(vein);
    True(vein.Valid && !GameWorld.HasRemainingPrefabNearZone(zone, hash, 6));
    var retained = new ZDO(2, "PT_AzuriteVein", new(0, 0, 0)); ZDOMan.instance.Add(retained);
    True(GameWorld.HasRemainingPrefabNearZone(zone, hash, 6));
    ZDOMan.instance.DestroyZDO(retained);
    var corner = new ZDO(3, "PT_AzuriteVein", new(37, 0, 37)); ZDOMan.instance.Add(corner);
    True(!GameWorld.HasRemainingPrefabNearZone(zone, hash, 6)); // Outside the rounded border.
    var timer = new ZDO(4, "PT_AzuriteStump", new()); ZDOMan.instance.Add(timer);
    True(!GameWorld.HasRemainingPrefabNearZone(zone, hash, 6));
    GameWorld.RemoveZDO(timer); True(ZDOMan.instance.DestructionQueue.Contains(timer.m_uid));
}

static void TreasureLifetime()
{
    var chest = TreasureChest(1, new()); ZDOMan.instance.Add(chest);
    var protection = new EpicLootProtection(true, false);
    Equal(1, protection.Capture());
    chest.Bools["TreasureMapChest.HasBeenFound".GetStableHashCode()] = true;
    True(!protection.CanResetZone(new(0, 0)));
    var nextRun = new EpicLootProtection(true, false);
    Equal(0, nextRun.Capture()); True(nextRun.CanResetZone(new(0, 0)));
}

static void TreasureMovement()
{
    var protection = new EpicLootProtection(true, false); Equal(0, protection.Capture());
    True(protection.CanResetZone(new(0, 0)));
    var chest = TreasureChest(1, new(64, 0, 64)); ZDOMan.instance.Add(chest);
    True(protection.CanResetZone(new(0, 0)));
    True(!protection.CanResetZone(new(1, 1)));
    chest.SetPosition(new(320, 0, 0));
    ZDOMan.instance.ClearObjects(); ZDOMan.instance.Add(chest);
    True(!protection.CanResetZone(new(5, 0)));
    True(!protection.CanResetZone(new(1, 1))); // Previous observation retained.
    True(protection.CanResetZone(new(-2, 0)));
}

static void TreasureSectorEdges()
{
    var chest = TreasureChest(1, new(short.MaxValue * 64f, 0, 0)); ZDOMan.instance.Add(chest);
    var protection = new EpicLootProtection(true, false); protection.Capture();
    True(protection.CanResetZone(new((int)short.MinValue, 0)));
    True(protection.CanResetZone(new(short.MaxValue - 1, 0)));
    True(!protection.CanResetZone(new((int)short.MaxValue, 0)));
}

static void TreasureSpawnedChild()
{
    var child = TreasureChest(2, new(640, 0, 0));
    var parent = new ZDO(1, "spawner", new()) { Spawned = child.m_uid };
    ZDOMan.instance.Add(parent); ZDOMan.instance.Add(child);
    GameWorld.RemoveZDO(parent);
    True(!parent.Valid && child.Valid); Equal(0L, child.Owner);
    Equal(1, ZDOMan.instance.Destroyed.Count);
}

static void TreasureDeletionDisabled()
{
    var chest = TreasureChest(1, new());
    var controller = TreasureSpawner(2, new());
    var child = TreasureChest(4, new(640, 0, 0));
    var parent = new ZDO(3, "spawner", new()) { Spawned = child.m_uid };
    foreach (var zdo in new[] { chest, controller, parent, child }) ZDOMan.instance.Add(zdo);
    GameWorld.RemoveZDO(chest, false, false);
    GameWorld.RemoveZDO(controller, false, false);
    GameWorld.RemoveZDO(parent, false, false);
    True(!chest.Valid && !controller.Valid && !parent.Valid && !child.Valid);
}

static void TreasureBorders()
{
    for (var x = -1; x <= 1; x++)
        for (var y = -1; y <= 1; y++) ZoneSystem.instance.AddGenerated(new(x, y));
    var operation = new ProbeReset();
    True(operation.Run(new(0, 0)));
    var chest = TreasureChest(1, new(64, 0, 0));
    ZDOMan.instance.Add(chest);
    operation.Finish();
    Equal(8, TerrainResetter.Borders!.Count);
    True(TerrainResetter.Borders.ContainsKey(new(1, 0)));
    True(chest.Valid);
}

static ZDO BountySpawner(long id, Vector3 position)
{
    var zdo = new ZDO(id, "EL_SpawnController", position);
    zdo.Bools["isBounty".GetStableHashCode()] = true;
    zdo.Bytes["bount_spawn".GetStableHashCode()] = [255]; // Opaque payload must not be deserialized.
    return zdo;
}

static ZDO BountyTarget(long id, Vector3 position, bool add = false)
{
    var zdo = new ZDO(id, add ? "Greydwarf" : "Troll", position);
    zdo.Strings["BountyID".GetStableHashCode()] = "owner/interval/biome";
    zdo.Bools["IsAdd".GetStableHashCode()] = add;
    return zdo;
}

static void BountyMarkers()
{
    foreach (var kind in new[] { "pending", "uninitialized", "empty", "treasure payload", "treasure", "placed", "other prefab", "invalid" })
    {
        var zdo = BountySpawner(1, new());
        if (kind == "uninitialized") zdo.Bytes.Clear();
        if (kind == "empty") zdo.Bytes["bount_spawn".GetStableHashCode()] = [];
        if (kind == "treasure payload") { zdo.Bytes.Clear(); zdo.Bytes["treasure_spawn".GetStableHashCode()] = [255]; }
        if (kind == "treasure") zdo.Bools["isBounty".GetStableHashCode()] = false;
        if (kind == "placed") zdo.Bools["placed".GetStableHashCode()] = true;
        if (kind == "other prefab") { zdo = new ZDO(1, "other", new()); zdo.Bools["isBounty".GetStableHashCode()] = true; zdo.Bytes["bount_spawn".GetStableHashCode()] = [255]; }
        if (kind == "invalid") zdo.Valid = false;
        Equal(kind == "pending", EpicLootProtection.IsBountyObject(zdo));
    }
    foreach (var add in new[] { true, false })
    {
        var target = BountyTarget(2, new(), add);
        True(EpicLootProtection.IsBountyObject(target)); // No Piece, creator, BountyData or MonsterID needed.
        Equal(0L, target.Creator);
        target.Strings["BountyID".GetStableHashCode()] = "";
        target.Strings["BountyData".GetStableHashCode()] = "leftover";
        True(!EpicLootProtection.IsBountyObject(target));
    }
}

static void EpicLootOptions()
{
    foreach (var treasure in new[] { true, false })
    foreach (var bounty in new[] { true, false })
    {
        ZDOMan.instance.ClearObjects();
        var objects = new[] { TreasureChest(1, new(0, 0, 0)), TreasureSpawner(2, new(64, 0, 0)),
            BountySpawner(3, new(128, 0, 0)), BountyTarget(4, new(192, 0, 0)), BountyTarget(5, new(256, 0, 0), true) };
        foreach (var zdo in objects) ZDOMan.instance.Add(zdo);
        var protection = new EpicLootProtection(treasure, bounty);
        Equal((treasure ? 2 : 0) + (bounty ? 3 : 0), protection.Capture());
        for (var i = 0; i < objects.Length; i++)
        {
            var expected = i < 2 ? treasure : bounty;
            Equal(!expected, protection.CanResetZone(new(i, 0)));
            GameWorld.RemoveZDO(objects[i], treasure, bounty);
            Equal(expected, objects[i].Valid);
            if (expected) Equal(0L, objects[i].Owner);
        }
        True(protection.CanResetZone(new(0, 1))); // No surrounding 3x3 expansion.
    }
}

static void BountyMovement()
{
    var leader = BountyTarget(1, new(31, 0, 0));
    var add = BountyTarget(2, new(35, 0, 0), true); // 4m offset crosses the native 32m zone boundary.
    ZDOMan.instance.Add(leader); ZDOMan.instance.Add(add);
    var protection = new EpicLootProtection(false, true);
    Equal(2, protection.Capture());
    True(!protection.CanResetZone(new(0, 0)) && !protection.CanResetZone(new(1, 0)));
    True(protection.CanResetZone(new(-1, 0)));
    add.SetPosition(new(320, 0, 0));
    ZDOMan.instance.ClearObjects(); ZDOMan.instance.Add(leader); ZDOMan.instance.Add(add);
    True(!protection.CanResetZone(new(5, 0)));
    True(!protection.CanResetZone(new(1, 0)));
    // Abandoning a contract leaves its world tag; a fresh run must still preserve that object.
    True(!new EpicLootProtection(false, true).CanResetZone(new(5, 0)));
    ZDOMan.instance.ClearObjects();
    True(!protection.CanResetZone(new(5, 0)));
    var nextRun = new EpicLootProtection(false, true);
    Equal(0, nextRun.Capture()); True(nextRun.CanResetZone(new(5, 0)));
}

static void BountyDeletion()
{
    var protection = new EpicLootProtection(false, true);
    Equal(0, protection.Capture()); True(protection.CanResetZone(new(0, 0)));
    var target = BountyTarget(1, new()); ZDOMan.instance.Add(target);
    GameWorld.RemoveZDO(target, false, true); // Target arrived after the zone check.
    True(target.Valid); Equal(0L, target.Owner);
    foreach (var enabled in new[] { true, false })
    {
        ZDOMan.instance.ClearObjects();
        var child = BountyTarget(3, new(640, 0, 0), true);
        var parent = new ZDO(2, "spawner", new()) { Spawned = child.m_uid };
        ZDOMan.instance.Add(parent); ZDOMan.instance.Add(child);
        GameWorld.RemoveZDO(parent, false, enabled);
        True(!parent.Valid); Equal(enabled, child.Valid);
        if (enabled) Equal(0L, child.Owner);
    }
}

static void InvasionObjectiveZones()
{
    PersistentEventSystem.instance.m_activePersistentEvents.list.Add(new() { radius = 300 });
    var core = new ZDO(1, "BlackIce_Core", new(31.9f, 50, 0));
    var outer = new ZDO(2, "BlackIce_Core_outer", new(32, 50, 0));
    ZDOMan.instance.Add(core); ZDOMan.instance.Add(outer);
    ZDOMan.instance.Add(new(3, "BlackIce_Start", new(128, 0, 0)));
    ZDOMan.instance.Add(new(4, "BlackIce_Core", new(256, 0, 0)) { Valid = false });
    var protection = new JotunInvasionProtection();
    Equal(2, protection.Capture()); Equal(2, protection.Capture());
    True(!protection.CanResetZone(new(0, 0)) && !protection.CanResetZone(new(1, 0)));
    foreach (var zone in new Vector2s[] { new(-1, 0), new(2, 0), new(0, 1), new(0, -1), new(1, 1), new(4, 0) })
        True(protection.CanResetZone(zone)); // Event radius does not expand object protection.
    Equal(0, ZoneSystem.instance.Pokes); Equal(0, ZNetScene.instance.DestroyCalls);
    foreach (var edge in new[] { short.MinValue, short.MaxValue })
    {
        Reset();
        ZDOMan.instance.Add(new(1, "BlackIce_Core", new(edge * 64f, 0, edge * 64f)));
        var boundary = new JotunInvasionProtection();
        Equal(1, boundary.Capture());
        True(!boundary.CanResetZone(new(edge, edge)));
        True(boundary.CanResetZone(new(edge == short.MinValue ? short.MaxValue : short.MinValue, edge)));
    }
}

static void InvasionLifetime()
{
    PersistentEventSystem.instance.m_activePersistentEvents.list.Add(new() { radius = 300 });
    var protection = new JotunInvasionProtection();
    Equal(0, protection.Capture()); True(protection.CanResetZone(new(0, 0)));
    var core = new ZDO(1, "BlackIce_Core", new(128, 0, 0));
    ZDOMan.instance.Add(core);
    True(!protection.CanResetZone(new(2, 0))); // Late objective, without a new event record.
    core.SetPosition(new(640, 0, 0)); ZDOMan.instance.Add(core);
    True(!protection.CanResetZone(new(10, 0))); True(!protection.CanResetZone(new(2, 0)));
    PersistentEventSystem.instance.m_activePersistentEvents.list.Clear();
    True(!new JotunInvasionProtection().CanResetZone(new(10, 0))); // Remaining ice still protects its zone.
    core.Valid = false;
    True(!protection.CanResetZone(new(2, 0))); True(!protection.CanResetZone(new(10, 0)));
    True(new JotunInvasionProtection().CanResetZone(new(10, 0)));
    Equal(0, new JotunInvasionProtection().Capture());
}

static void InvasionEventIndependence()
{
    ZDOMan.instance.Add(new(1, "BlackIce_Core_outer", new()));
    PersistentEventSystem.instance = null!;
    True(!new JotunInvasionProtection().CanResetZone(new()));
    PersistentEventSystem.instance = new();
    var active = new PersistentEventSystem.ActivePersistentEvent { sourceEventId = 1, radius = 100 };
    PersistentEventSystem.instance.m_activePersistentEvents.list.Add(active);
    Equal(1, new JotunInvasionProtection().Capture());
    active.sourceEventId = 0;
    foreach (var radius in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
    {
        active.radius = radius;
        var protection = new JotunInvasionProtection();
        Equal(1, protection.Capture()); True(!protection.CanResetZone(new()));
        True(protection.CanResetZone(new(1, 0)));
    }
    active.radius = 100; active.position = new(float.NaN, 0, 0);
    Equal(1, new JotunInvasionProtection().Capture());
    ZDOMan.instance.ClearObjects();
    active.position = new();
    True(new JotunInvasionProtection().CanResetZone(new())); // An event without ice is diagnostic data, not a marker.
}

static void InvasionDeletion()
{
    foreach (var prefab in new[] { "BlackIce_Core", "BlackIce_Core_outer" })
    foreach (var loaded in new[] { true, false })
    {
        Reset();
        var ice = new ZDO(1, prefab, new(640, 0, 0));
        var child = new ZDO(2, "ordinary", new()) { Owner = 222 };
        ice.Owner = 111; ice.Spawned = child.m_uid;
        ZDOMan.instance.Add(ice); ZDOMan.instance.Add(child);
        if (loaded) ZNetScene.instance.Add(ice, new(ice));
        GameWorld.RemoveZDO(ice, false, false);
        True(ice.Valid && child.Valid); Equal(111L, ice.Owner); Equal(222L, child.Owner);
        var parent = new ZDO(3, "spawner", new()) { Spawned = ice.m_uid };
        ZDOMan.instance.Add(parent); GameWorld.RemoveZDO(parent, false, false);
        True(!parent.Valid && ice.Valid && child.Valid); Equal(111L, ice.Owner);
        Equal(0, ZNetScene.instance.DestroyCalls);
        var start = new ZDO(4, "BlackIce_Start", new());
        ZDOMan.instance.Add(start); GameWorld.RemoveZDO(start, false, false);
        True(!start.Valid); // Starting ice is not part of the active-invasion object policy.
    }
}

static void InvasionBorders()
{
    var protectedZone = new Vector2s(2, 0);
    ZoneSystem.instance.AddGenerated(protectedZone);
    ZDOMan.instance.Add(new(1, "BlackIce_Core", new(128, 0, 0)));
    var protection = new JotunInvasionProtection();
    var reset = new ProbeReset(new() { CanResetTerrain = protection.CanResetZone });
    True(reset.Run(new(3, 0))); reset.Finish();
    True(TerrainResetter.Borders != null && !TerrainResetter.Borders.ContainsKey(protectedZone));
}

static void AlwaysProtectedMarkers()
{
    var config = new FreshWorldConfig(new ConfigFile()).Capture();
    var tombstone = new ZDO(1, "Player_tombstone", new()) { Creator = 0 };
    var custom = new ZDO(2, "custom_marker", new(128, 0, 0)) { Creator = 0 };
    ZDOMan.instance.Add(tombstone); ZDOMan.instance.Add(custom);
    BaseProtection.Configure(["custom_marker"], config.Options.ProtectedObjects);
    var protection = new AlwaysProtectedObjects(config.Options.AlwaysProtectedPrefabs.Concat(["custom_marker"]));
    Equal(2, protection.Capture());
    True(!protection.CanResetZone(new(0, 0)) && !protection.CanResetZone(new(2, 0)));
    True(protection.CanResetZone(new(1, 0))); // No implicit 3x3 expansion.
    True(!protection.IsProtectedObject(new(3, "player_tombstone", new())));
    True(!protection.IsProtectedObject(new(4, "custom_marker_extra", new())));
    tombstone.Valid = false; True(!protection.IsProtectedObject(tombstone)); tombstone.Valid = true;
    True(!BaseProtection.GetExcluded(0).Contains(new(0, 0)));
    True(BaseProtection.GetExcluded(2).Contains(new(1, 1))); // Existing tombstone marker expansion is retained.
    True(new AlwaysProtectedObjects([]).CanResetZone(new(0, 0)));
}

static void InvasionInspectionSnapshot()
{
    var active = new PersistentEventSystem.ActivePersistentEvent { eventId = 42, position = new(32, 0, 0), radius = 100 };
    PersistentEventSystem.instance.m_activePersistentEvents.list.Add(active);
    var core = new ZDO(1, "BlackIce_Core", new(33.5f, -50, 0)) { Owner = 123 };
    var outer = new ZDO(2, "BlackIce_Core_outer", new(33.5f, -50, 0)) { Owner = 321 };
    ZDOMan.instance.Add(core); ZDOMan.instance.Add(outer);
    ZNetScene.instance.Add(outer, new ZNetView(outer));
    var culture = System.Globalization.CultureInfo.CurrentCulture;
    string[] report;
    try
    {
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        report = JotunInvasionDiagnostics.Describe().ToArray();
    }
    finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
    True(report.Any(line => line.Contains("Invasion 42: center=(32,0,0), radius=100m; core ZDOs=1 (scene=0), outer ZDOs=1 (scene=1)")));
    True(report.Any(line => line.Contains("position=(33.5,-50,0), zone=(1,0), distance=1.5m, inside area=True, scene present=False")));
    True(report.Any(line => line.Contains("not event ownership")));
    Equal(123L, core.Owner); Equal(321L, outer.Owner); True(core.Valid && outer.Valid);
    Equal(0, ZDOMan.instance.Destroyed.Count); Equal(0, ZNetScene.instance.DestroyCalls); Equal(0, ZoneSystem.instance.Pokes);
    True(ReferenceEquals(active, PersistentEventSystem.instance.m_activePersistentEvents.list.Single()));
    core.SetPosition(new(1000, 0, 0));
    True(JotunInvasionDiagnostics.Describe().Any(line => line.Contains("no core ZDO found inside")));
    True(!report.Any(line => line.Contains("no core ZDO"))); // An earlier report remains a snapshot.
}

static void InvasionInspectionAreas()
{
    var events = PersistentEventSystem.instance.m_activePersistentEvents.list;
    events.Add(new() { eventId = 2, position = new(400, 0, 0), radius = 300 });
    events.Add(new() { eventId = 1, position = new(0, 0, 0), radius = 300 });
    events.Add(new() { eventId = 3, position = new(2000, 0, 0), radius = 100 });
    ZDOMan.instance.Add(new(1, "BlackIce_Core", new(200, 500, 0)));
    ZDOMan.instance.Add(new(2, "BlackIce_Core_outer", new(2100, 0, 0))); // Inclusive radius boundary.
    ZDOMan.instance.Add(new(3, "BlackIce_Core", new(2200, 0, 0)) { Valid = false });
    ZDOMan.instance.Add(new(4, "BlackIce_Core", new(5000, 0, 0)));
    ZDOMan.instance.Add(new(5, "BlackIce_Start", new(2000, 0, 0)));
    var report = JotunInvasionDiagnostics.Describe();
    True(report[0].Contains("active=3, world core ZDOs=2, outer ZDOs=1"));
    True(report[2].Contains("Invasion 1:"));
    foreach (var id in new[] { 1, 2 })
        True(report.Any(line => line.StartsWith($"Invasion {id}: center=") && line.Contains("core ZDOs=1 (scene=0)")));
    True(report.Any(line => line.StartsWith("Invasion 3: center=") && line.Contains("core ZDOs=0 (scene=0), outer ZDOs=1 (scene=0)")));
    True(report.Any(line => line.Contains("Invasion 3: no core ZDO")));
    True(report.Last().Contains("core ZDOs=1, outer ZDOs=0"));
    events.Clear();
    report = JotunInvasionDiagnostics.Describe();
    True(report[0].Contains("active=0")); True(report.Last().Contains("core ZDOs=2, outer ZDOs=1"));
    ZDOMan.instance.ClearObjects();
    events.Add(new() { eventId = 4, radius = 100 });
    report = JotunInvasionDiagnostics.Describe();
    True(report.Any(line => line.Contains("Invasion 4: no core ZDO")));
    True(!report.Any(line => line.Contains("nearest")));
}

static void InvasionInspectionInvalid()
{
    var events = PersistentEventSystem.instance.m_activePersistentEvents.list;
    var active = new PersistentEventSystem.ActivePersistentEvent { sourceEventId = 100, radius = 100 };
    events.Add(active);
    Throws<InvalidOperationException>(() => JotunInvasionDiagnostics.Describe());
    active.sourceEventId = 0; active.radius = float.NaN;
    Throws<InvalidOperationException>(() => JotunInvasionDiagnostics.Describe());
    active.radius = 100; active.position = new(0, float.PositiveInfinity, 0);
    Throws<InvalidOperationException>(() => JotunInvasionDiagnostics.Describe());
    active.position = new();
    var core = new ZDO(1, "BlackIce_Core", new()) { Owner = 999 };
    ZDOMan.instance.Add(core); core.SetPosition(new(float.NaN, 0, 0));
    Throws<InvalidOperationException>(() => JotunInvasionDiagnostics.Describe());
    Equal(999L, core.Owner); True(core.Valid); Equal(1, events.Count);
    core.SetPosition(new());
    True(!new JotunInvasionProtection().CanResetZone(new()));
    PersistentEventSystem.instance = null!;
    Throws<InvalidOperationException>(() => JotunInvasionDiagnostics.Describe());
}

static void AlwaysProtectedLifetime()
{
    string[] ids = ["custom_marker"];
    var protection = new AlwaysProtectedObjects(ids); ids[0] = "changed";
    Equal(0, protection.Capture());
    var target = new ZDO(1, "custom_marker", new()); ZDOMan.instance.Add(target);
    True(!protection.CanResetZone(new(0, 0))); // Created after the initial snapshot.
    target.SetPosition(new(128, 0, 0)); ZDOMan.instance.ClearObjects(); ZDOMan.instance.Add(target);
    True(!protection.CanResetZone(new(2, 0)) && !protection.CanResetZone(new(0, 0)));
    ZDOMan.instance.ClearObjects();
    True(!protection.CanResetZone(new(0, 0)) && !protection.CanResetZone(new(2, 0)));
    var nextRun = new AlwaysProtectedObjects(["custom_marker"]);
    True(nextRun.CanResetZone(new(0, 0)) && nextRun.CanResetZone(new(2, 0)));
}

static void AlwaysProtectedDeletion()
{
    foreach (var loaded in new[] { true, false })
    foreach (var enabled in new[] { true, false })
    {
        Reset();
        var protection = new AlwaysProtectedObjects(enabled ? ["Player_tombstone"] : []);
        var tombstone = new ZDO(1, "Player_tombstone", new(640, 0, 0)) { Owner = 123 };
        var parent = new ZDO(2, "spawner", new()) { Spawned = tombstone.m_uid };
        ZDOMan.instance.Add(tombstone); ZDOMan.instance.Add(parent);
        if (loaded) ZNetScene.instance.Add(tombstone, new(tombstone));
        GameWorld.RemoveZDO(parent, false, false, protection);
        True(!parent.Valid); Equal(enabled, tombstone.Valid);
        if (enabled)
        {
            GameWorld.RemoveZDO(tombstone, true, true, protection);
            True(tombstone.Valid); Equal(123L, tombstone.Owner); Equal(0, ZNetScene.instance.DestroyCalls);
        }
    }
}

static void AlwaysProtectedBorders()
{
    var target = new ZDO(1, "Player_tombstone", new()); ZDOMan.instance.Add(target);
    ZoneSystem.instance.AddGenerated(new(0, 0));
    var protection = new AlwaysProtectedObjects(["Player_tombstone"]);
    var reset = new ProbeReset(new() { CanResetTerrain = protection.CanResetZone, AlwaysProtected = protection });
    True(reset.Run(new(1, 0))); reset.Finish();
    True(target.Valid && TerrainResetter.Borders != null && !TerrainResetter.Borders.ContainsKey(new(0, 0)));
}

static void True(bool condition) { if (!condition) throw new Exception("Assertion failed."); }
static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}, got {actual}.");
}
static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception("Expected " + typeof(T).Name);
}
sealed class ProbeReset(OperationParameters? args = null) : ResetZones(_ => { }, args ?? new())
{
    public bool Run(Vector2s zone) => ExecuteZone(zone);
    public void Finish() => OnEnd();
}
