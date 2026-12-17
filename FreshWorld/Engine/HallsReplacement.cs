using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace FreshWorld.Engine;

// The only destructive branch of manual Halls repair. Keep the generated sector and
// the PoV site assignment. Replace only a recognized dungeon at the assigned anchor.
internal sealed partial class PathOfValheimRepair
{
    private static bool VanillaDungeon(Heightmap.Biome biome, string name) => biome switch
    {
        Heightmap.Biome.BlackForest => name is "Crypt2" or "Crypt3" or "Crypt4" or "TrollCave02" or "TrollCave",
        Heightmap.Biome.Swamp => name is "SunkenCrypt1" or "SunkenCrypt2" or "SunkenCrypt3" or "SunkenCrypt4",
        Heightmap.Biome.Mountain => name is "MountainCave01" or "MountainCave02",
        Heightmap.Biome.Mistlands => name is "Mistlands_DvergrTownEntrance1" or "Mistlands_DvergrTownEntrance2",
        _ => false
    };

    private IEnumerator ReplaceDungeon(HallSite site, Vector3 anchor, float reach, HashSet<Vector2s> touched, string search)
    {
        void Reject(string reason) => Fail(site, "replacement refused (" + reason + "). " + search);
        if (!zones.m_locationInstances.TryGetValue(site.Zone, out var original) || !original.m_placed ||
            !NativePlacement.IsValidLocationPrefab(original.m_location) || Flat(anchor, original.m_position) > 0.01 ||
            !Surface(original.m_position) || !(original.m_location.m_exteriorRadius > 0 && original.m_location.m_exteriorRadius <= 32))
        {
            Reject("no eligible placed dungeon");
            yield break;
        }
        var name = original.m_location.m_prefab.name;
        if (!VanillaDungeon(site.Biome, name))
        {
            Reject("unsupported location " + name);
            yield break;
        }
        var footprint = new LocationFootprint(site.Zone, original);
        OdinsHollowDungeons? hollow = null;
        if (OdinsHollowDungeons.IsInstalled)
        {
            hollow = new OdinsHollowDungeons();
            yield return hollow.Initialize(RequireWorld);
        }
        else OdinsHollowDungeons.CheckMissingOwner(zones);
        // A swamp entrance can be too low for PoV or too close to a virgin sector.
        // In the latter case, bring the search origin just inside the generated zone.
        var seed = anchor;
        if (!Footprint(seed).All(GameWorld.IsGenerated))
        {
            var center = ZoneSystem.GetZonePos(site.Zone);
            seed.x = Math.Clamp(seed.x, center.x - 9, center.x + 9);
            seed.z = Math.Clamp(seed.z, center.z - 9, center.z + 9);
        }
        var limit = Math.Min(9f, footprint.Radius);
        var cells = Footprint(seed).ToArray();
        if (Flat(anchor, seed) > limit * limit || !cells.All(GameWorld.IsGenerated) || !footprint.Zones.All(GameWorld.IsGenerated))
        {
            Reject("ungenerated entrance footprint");
            yield break;
        }
        var timer = Stopwatch.StartNew();
        while (!cells.All(zones.IsZoneLoaded))
        {
            yield return WaitForWorld();
            if (timer.Elapsed.TotalSeconds >= 15 || !cells.All(GameWorld.IsGenerated))
            {
                Reject("terrain not ready");
                yield break;
            }
            foreach (var cell in cells)
            {
                if (zones.IsZoneLoaded(cell)) continue;
                RequireWorld();
                if (!GameWorld.IsGenerated(cell)) break;
                touched.Add(cell);
                GameWorld.PokeZone(cell);
            }
            yield return null;
        }
        yield return WaitForWorld();
        if (!StillMissing(site)) yield break;
        bool SameLocation() => zones.m_locationInstances.TryGetValue(site.Zone, out var found) && found.m_placed &&
            footprint.Matches(found) && found.m_location.m_exteriorRadius == footprint.Radius &&
            footprint.Zones.All(GameWorld.IsGenerated) && cells.All(c => GameWorld.IsGenerated(c) && zones.IsZoneLoaded(c));
        if (!SameLocation()) { Reject("location or terrain changed"); yield break; }

        // PoV's replacement fit ignores this one location, never a neighboring one.
        // Prefer the exact spot, then use PoV's native 3 m rings inside the old site.
        Vector3 at = default;
        float yaw = 0;
        var fitted = false;
        for (var shift = 0; shift <= limit; shift += 3)
        {
            if (!placement.Fit(seed, site.Zone, site.Biome, reach, null, out at, out yaw, site.Zone, shift) ||
                !Surface(at) || !Finite(yaw) || Flat(at, anchor) > limit * limit + 0.01 ||
                ZoneSystem.GetZone(at) != site.Zone || !Footprint(at).All(cells.Contains)) continue;
            fitted = true;
            break;
        }
        if (!fitted)
        {
            Reject("no safe PoV fit within the dungeon site");
            yield break;
        }
        string Describe(ZDO obj) => "protected " + (scene.GetPrefab(obj.GetPrefab())?.name ?? obj.GetPrefab().ToString()) +
            " at " + Coordinates(obj.GetPosition());
        if (EntranceBlocker(at, reach) is { } obstacle) { Reject(Describe(obstacle)); yield break; }
        var affected = new HashSet<Vector2s>(footprint.Zones);
        affected.UnionWith(cells);
        // A large location can extend into this area from a non-adjacent anchor.
        foreach (var pair in zones.m_locationInstances)
        {
            if (pair.Key == site.Zone) continue;
            var other = pair.Value;
            var radius = other.m_location?.m_exteriorRadius ?? 0;
            if (Flat(anchor, other.m_position) < (footprint.Radius + radius) * (footprint.Radius + radius) ||
                Flat(at, other.m_position) < (22 + radius) * (22 + radius))
            {
                Reject("overlapping location");
                yield break;
            }
        }
        var players = new HashSet<Vector2s>();
        GameWorld.CollectPlayerZones(players);
        if (players.Any(p => affected.Any(c => Math.Abs(c.x - p.x) <= 1 && Math.Abs(c.y - p.y) <= 1)))
        {
            Reject("player nearby");
            yield break;
        }
        var proxy = zones.m_locationProxyPrefab.name.GetStableHashCode();
        var proxies = footprint.Zones.SelectMany(GameWorld.GetZDOs).Where(z => z.GetPrefab() == proxy && footprint.Contains(z)).ToList();
        if (proxies.Count != 1 || !proxies[0].Persistent || !Surface(proxies[0].GetPosition()) ||
            proxies[0].GetInt("location".GetStableHashCode()) != name.GetStableHashCode() ||
            Flat(proxies[0].GetPosition(), anchor) > 1 || GameWorld.IsQueuedForDeletion(proxies[0]))
        {
            Reject("missing or conflicting dungeon proxy");
            yield break;
        }
        var pov = new PathOfValheimProtection();
        var snapshot = GameWorld.AllZDOs();
        foreach (var obj in snapshot)
        {
            if (!obj.IsValid()) continue;
            pov.IndexSavedObject(obj);
            if (hollow == null && OdinsHollowDungeons.HasSavedData(obj)) hollow = new OdinsHollowDungeons();
        }
        pov.FinishCapture(snapshot);
        hollow?.Capture(snapshot);
        bool Protected(ZDO obj) => protectedIds.Contains(obj.GetPrefab()) || obj.GetLong(ZDOVars.s_creator) != 0 ||
            obj.GetBool("tamed".GetStableHashCode()) || PathOfValheimProtection.IsEntranceObstacle(obj.GetPrefab()) ||
            pov.IsProtectedObject(obj) || pov.IsRetainedDungeonObject(obj) || hollow?.IsRetainedObject(obj) == true ||
            JotunInvasionProtection.IsProtectedObject(obj) || EpicLootProtection.IsProtectedObject(obj, true, true);
        var guard = new AlwaysProtectedObjects(Array.Empty<string>(), Protected);
        var blocker = affected.SelectMany(GameWorld.GetZDOs).FirstOrDefault(Protected);
        if (blocker != null)
        {
            Reject(Describe(blocker));
            yield break;
        }
        var control = "_ZoneCtrl".GetStableHashCode();
        var terrain = "_TerrainCompiler".GetStableHashCode();
        bool Selected(ZDO obj) => obj.GetPrefab() != control && obj.GetPrefab() != terrain && footprint.Contains(obj);
        var plan = new GameWorld.ZoneDeletionPlan(footprint.Zones, true, true, guard, selectObject: Selected);
        plan.Capture();
        placement.ValidateSpawn();
        if (!StillMissing(site)) yield break;
        if (!SameLocation() || network.IsSaving() || Time.timeScale <= 0)
        {
            Reject("world changed before deletion");
            yield break;
        }
        plan.Validate();
        // No coroutine yield or save between the verified removal and PoV's native spawn.
        RequireWorld();
        plan.Delete();
        if (!SameLocation() || !StillMissing(site) || !zones.m_locationInstances.Remove(site.Zone))
            throw new InvalidOperationException($"Halls {site.Id}: {name} removal interrupted. Inspect the saved world before retrying.");
        // RegisterLocation caches struct copies before placement, so m_placed can differ.
        void Forget(IEnumerable<List<ZoneSystem.LocationInstance>> lists)
        {
            foreach (var list in lists)
                list.RemoveAll(entry => ReferenceEquals(entry.m_location, original.m_location) &&
                    ZoneSystem.GetZone(entry.m_position) == site.Zone);
        }
        Forget(zones.m_locationIDCache.Values);
        Forget(zones.m_locationGroupCache.Values);
        Forget(zones.m_locationMaxGroupCache.Values);
        WriteHall(site, at, yaw, name);
    }
}
