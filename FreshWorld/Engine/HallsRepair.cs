using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace FreshWorld.Engine;

internal interface IHallsPlacement
{
    float Reach(Heightmap.Biome biome, Vector2s site);
    Vector3? Ground(Vector3 anchor, float spread, float radius, int tries, System.Random rng, float maxSlope, float reach, bool wildOk);
    bool Free(Vector3 point, float radius, float reach, bool wildOk);
    bool LandFits(Vector3 point, float radius, float maxSlope, out float height);
    bool HasPieces(Vector3 point);
    bool Blocked(Vector3 point, float reach);
    bool Fit(Vector3 point, Vector2s? zone, Heightmap.Biome biome, float reach, Vector3? hint,
        out Vector3 at, out float yaw, Vector2s? replacing = null, float maxShift = 9f);
    void ValidateSpawn();
    void Spawn(Vector3 at, float yaw, Heightmap.Biome biome, Vector2s site);
    void SetKey(string line);
}

internal sealed partial class PathOfValheimRepair
{
    private sealed class HallSite
    {
        public readonly string Id;
        public readonly Vector2s Zone;
        public readonly Heightmap.Biome Biome;
        public readonly int Theme, Mode;
        public int Variant => (Zone.x + Zone.y) & 1;
        public Record? Placement;
        public ZDO? Gate;
        public string Key => "pov_hallsgate_" + Id.Replace('-', 'm');

        public HallSite(string id, Vector2s zone, Heightmap.Biome biome, int theme, int mode)
        { Id = id; Zone = zone; Biome = biome; Theme = theme; Mode = mode; }
    }

    private static readonly int GateId = HallsGate.GetStableHashCode();
    private static readonly int Seated = "h.gseat".GetStableHashCode();
    private static readonly int Ward = "guard_stone".GetStableHashCode();
    private readonly Assembly assembly;
    private readonly HashSet<int> protectedIds = new() { "Player_tombstone".GetStableHashCode(), "Player".GetStableHashCode() };
    private readonly List<string> hallResults = new();
    private int keysRestored, unexplored, failed;
    private IHallsPlacement placement = null!;

    private void Report(HallSite site, string message) => Report($"Halls {site.Biome} {site.Id} — {message}");

    private void Report(string line)
    {
        hallResults.Add(line);
        log(line);
    }

    private void Fail(HallSite site, string message)
    {
        // The RCON status reply is bounded. Keep failed sites ahead of unexplored ones.
        var line = $"Halls {site.Biome} {site.Id} — failed: {message}";
        hallResults.Insert(failed++, line);
        log(line);
    }

    private static string Coordinates(Vector3 point) => FormattableString.Invariant($"X/Z=({point.x:0},{point.z:0})");
    private static bool Finite(float f) => !float.IsInfinity(f) && !float.IsNaN(f);
    private static bool Surface(Vector3 p) => Finite(p.x) && Finite(p.y) && Finite(p.z) &&
        Math.Abs(p.x) < 12000 && Math.Abs(p.z) < 12000 && p.y < 3000;
    private static double Flat(Vector3 a, Vector3 b) => Distance(a.x, a.z, b.x, b.z);

    // A retired or deferred site is still PoV's responsibility even when a gate key survives.
    private static bool Assigned(HallSite site, string[] lines)
    {
        var assigned = false;
        foreach (var line in lines)
        {
            if (line == null) continue;
            if (line == "pov_hallsplace" || line.StartsWith("pov_hallsplace ", StringComparison.Ordinal))
            {
                if (assigned || line != "pov_hallsplace 1") return false;
                assigned = true;
                continue;
            }
            var gone = line.StartsWith("pov_hallsgone ", StringComparison.Ordinal);
            if (!gone && !line.StartsWith("pov_hallsdefer ", StringComparison.Ordinal)) continue;
            foreach (var value in line.Substring(line.IndexOf(' ') + 1).Split('.'))
            {
                var row = value.Replace('m', '-');
                if (row == site.Id || row.StartsWith(site.Id + "_", StringComparison.Ordinal)) return false;
            }
        }
        return assigned;
    }

    private static bool SameGate(HallSite site, ZDO gate) => gate.IsValid() && !GameWorld.IsQueuedForDeletion(gate) &&
        gate.Persistent && gate.GetPrefab() == GateId && gate.GetString(GateSite) == site.Id &&
        gate.GetInt(GateTheme) == site.Theme && gate.GetInt(GateVariant) == site.Variant &&
        gate.GetInt(EncounterLevel) > 0 && Surface(gate.GetPosition());

    private static string KeyLine(HallSite site, ZDO gate)
    {
        var at = gate.GetPosition();
        return FormattableString.Invariant($"{site.Key} {Math.Round(at.x)}_{Math.Round(at.z)}_{gate.GetInt(EncounterLevel)}");
    }

    private static bool Ambiguous(HallSite site, List<HallSite> sites, List<ZDO> gates)
    {
        foreach (var other in gates)
        {
            if (other.GetString(GateSite) == site.Id) continue;
            var at = other.GetPosition();
            if (site.Placement is Record old && Distance(old.X, old.Z, at.x, at.z) <= 900) return true;
            if (string.IsNullOrEmpty(other.GetString(GateSite)) && ZoneSystem.GetZone(at) == site.Zone) return true;
        }
        return site.Placement is Record here && sites.Any(s => s.Id != site.Id && s.Placement is Record there &&
            Distance(here.X, here.Z, there.X, there.Z) <= 900);
    }

    private List<HallSite> PlanHalls(string[] snapshot)
    {
        var plan = new List<HallSite>();
        var errors = 0;
        var sites = ReadSites(snapshot, ref errors);
        invalid += errors;
        if (errors > 0) Report($"Halls — {errors} invalid or conflicting site/placement records ignored");
        else if (sites.Count == 0) Report("Halls — no sites recorded by PoV");
        if (sites.Count == 0) return plan;
        var gates = GameWorld.SavedByPrefab(GateId);
        foreach (var site in sites)
        {
            if (!Assigned(site, snapshot))
            {
                skipped++;
                Report(site, "skipped, PoV placement pending or site retired");
                continue;
            }
            var matches = gates.Where(z => z.GetString(GateSite) == site.Id).ToList();
            if (matches.Count > 1 || Ambiguous(site, sites, gates))
            {
                Fail(site, "ambiguous entrance or record");
                continue;
            }
            site.Gate = matches.SingleOrDefault();
            if (site.Gate != null)
            {
                if (!SameGate(site, site.Gate) || !ExistingSeat(site.Gate))
                {
                    Fail(site, "incomplete or conflicting gate, left intact");
                    continue;
                }
                if (site.Placement is Record saved)
                {
                    var point = site.Gate.GetPosition();
                    if (Distance(point.x, point.z, saved.X, saved.Z) > 4)
                    {
                        Fail(site, "gate at " + Coordinates(point) + " differs from record, left intact");
                        continue;
                    }
                    existing++;
                    Report(site, "standing " + Coordinates(site.Gate.GetPosition()));
                    continue;
                }
            }
            if (!Surface(ZoneSystem.GetZonePos(site.Zone)))
            {
                Fail(site, "invalid site coordinates");
                continue;
            }
            if (!GameWorld.IsGenerated(site.Zone))
            {
                unexplored++;
                Report(site, "unexplored, zone center " + Coordinates(ZoneSystem.GetZonePos(site.Zone)) + ", left to PoV");
                continue;
            }
            plan.Add(site);
        }
        if (plan.Count == 0) return plan;
        try
        {
            RequirePrefab(HallsGate);
            RequirePrefab("PoV_HallsPad");
            RequirePrefab("PoV_HallsPadEdge");
            placement = HallsPlacementApi.Bind(assembly);
        }
        catch (Exception ex)
        {
            foreach (var site in plan) Fail(site, "PoV placement unavailable: " + ex.GetBaseException().Message);
            plan.Clear();
        }
        return plan;
    }

    // Re-read both stores after the save and immediately before each write. A gate can
    // arrive from PoV naturally while a zone loads, even with the FreshWorld lease held.
    private bool StillMissing(HallSite site)
    {
        RequireWorld();
        var snapshot = ReadLines();
        var errors = 0;
        var sites = ReadSites(snapshot, ref errors);
        var now = sites.Find(candidate => candidate.Id == site.Id);
        var gates = GameWorld.SavedByPrefab(GateId);
        var matches = gates.Where(z => z.GetString(GateSite) == site.Id).ToList();
        if (now != null && now.Biome == site.Biome && Assigned(site, snapshot) &&
            GameWorld.IsGenerated(site.Zone) && !Ambiguous(site, sites, gates))
        {
            var standing = matches.Count == 1 && SameGate(site, matches[0]) && ExistingSeat(matches[0]);
            if (standing && snapshot.Contains(KeyLine(site, matches[0])))
            {
                existing++;
                Report(site, "already restored during search " + Coordinates(matches[0].GetPosition()));
                return false;
            }
            if (now.Mode == site.Mode && Nullable.Equals(now.Placement, site.Placement) &&
                (site.Gate == null ? matches.Count == 0 : standing && ReferenceEquals(matches[0], site.Gate)))
                return true;
        }
        skipped++;
        Report(site, "skipped, site or gate changed during repair");
        return false;
    }

    private IEnumerator RestoreHall(HallSite site)
    {
        if (!StillMissing(site)) yield break;
        if (site.Gate != null)
        {
            WriteHall(site, site.Gate.GetPosition(), 0);
            yield break;
        }
        yield return SearchHall(site);
    }

    private void WriteHall(HallSite site, Vector3 at, float yaw, string? replaced = null)
    {
        RequireWorld();
        if (network.IsSaving() || Time.timeScale <= 0f)
            throw new InvalidOperationException("PoV placement interrupted by a world save or pause.");
        try
        {
            if (site.Gate != null) placement.SetKey(KeyLine(site, site.Gate));
            else placement.Spawn(at, yaw, site.Biome, site.Zone);
        }
        catch (Exception ex)
        {
            Fail(site, (replaced == null ? "" : replaced + " removed at " + Coordinates(at) + ". ") +
                "PoV write interrupted, inspect before retrying: " + ex.GetBaseException().Message);
            if (replaced != null) throw;
            return;
        }
        RequireWorld();
        var gates = GameWorld.SavedByPrefab(GateId).Where(z => z.GetString(GateSite) == site.Id).ToList();
        if (gates.Count != 1 || !SameGate(site, gates[0]) || Flat(at, gates[0].GetPosition()) > 0.01 ||
            (site.Gate == null ? !CompleteSeat(gates[0]) : !ReferenceEquals(site.Gate, gates[0]) || !ExistingSeat(gates[0])) ||
            !ReadLines().Contains(KeyLine(site, gates[0])))
        {
            Fail(site, (replaced == null ? "" : replaced + " removed. ") +
                "gate, pads or key unverified at " + Coordinates(at) + ", inspect before retrying");
            if (replaced != null)
                throw new InvalidOperationException($"Halls {site.Id}: stopping after unverified replacement of {replaced}.");
            return;
        }
        if (site.Gate == null) restored++; else keysRestored++;
        Report(site, (site.Gate == null ? "restored " : "record restored ") + Coordinates(at) +
            (replaced == null ? "" : " (replaced " + replaced + ")"));
    }

    // PoV marks inspected older gates 3 or 4 when it leaves them standing without pads.
    private static bool ExistingSeat(ZDO gate) => gate.GetInt(Seated) is 3 or 4 || CompleteSeat(gate);

    private static bool CompleteSeat(ZDO gate)
    {
        if (gate.GetInt(Seated) is not (1 or 2)) return false;
        var origin = gate.GetPosition();
        var rotation = gate.GetRotation();
        bool HasPad(int prefab, float offset)
        {
            var target = origin + rotation * new Vector3(0, -0.08f, offset);
            return GameWorld.GetZDOs(ZoneSystem.GetZone(target)).Any(z => z.GetPrefab() == prefab &&
                z.Persistent && !GameWorld.IsQueuedForDeletion(z) && Flat(target, z.GetPosition()) < 0.09 &&
                Math.Abs(target.y - z.GetPosition().y) < 0.5f);
        }
        return HasPad(PathOfValheimDungeons.GatePad, -1) && HasPad(PathOfValheimDungeons.GatePad, -5.5f) &&
            HasPad(PathOfValheimDungeons.GateEdge, -4.5f) && HasPad(PathOfValheimDungeons.GateEdge, -12);
    }

    private Vector3 Anchor(HallSite site) => zones.m_locationInstances.TryGetValue(site.Zone, out var location)
        ? location.m_position : ZoneSystem.GetZonePos(site.Zone);

    // PoV's normal PlaceBeside passes, then a bounded sweep of generated ground. Returning
    // null on a miss lets the caller budget work even when every sample is unsuitable.
    private IEnumerable<Vector3?> Samples(HallSite site, Vector3 anchor, float reach)
    {
        var random = new System.Random((site.Zone.x * 92821) ^ (site.Zone.y * 68917) ^ 0x4A12);
        for (var pass = 0; pass < 3; ++pass)
        for (var j = 0; j < (pass == 0 ? 12 : 15); ++j)
            yield return placement.Ground(anchor, pass == 0 ? 45 + j * 5 : 60 + j * 10, pass == 2 ? 3.5f : 5,
                pass == 0 ? 24 : 32, random, pass == 2 ? 2.2f : 1.6f, reach, pass == 2);

        // Preserve the original sweep first. Only visit the intervening rings on a miss.
        for (var pass = 0; pass < 2; pass++)
        for (var radius = 24 + pass * 8; radius <= 250; radius += 16)
        {
            var steps = (int)Math.Ceiling(2 * Math.PI * radius / 16);
            for (var i = 0; i < steps; ++i)
            {
                var angle = 2 * Math.PI * (i + pass * 0.5) / steps;
                var seed = anchor + new Vector3(radius * (float)Math.Cos(angle), 0, radius * (float)Math.Sin(angle));
                yield return seed;
            }
        }
    }

    private static bool InRange(Vector3 at, Vector3 anchor, float reach) =>
        Surface(at) && Flat(at, anchor) >= (reach + 5) * (reach + 5) && Flat(at, anchor) <= 250 * 250;

    // Only report the last failed stage per distinct sample. Ground() can also return
    // no seed after a batch of random draws, so those misses are counted separately.
    private enum Miss { None, Ungenerated, Range, Terrain, PoVFree, Pieces, PoVFit, Obstructed, Protected, Footprint, Recheck }

    private Miss Fit(HallSite site, Vector3 anchor, Vector3 seed, float reach, out Vector3 at, out float yaw)
    {
        at = default;
        yaw = 0;
        var zone = ZoneSystem.GetZone(seed);
        if (!GameWorld.IsGenerated(zone)) return Miss.Ungenerated;
        if (!InRange(seed, anchor, reach)) return Miss.Range;
        if (!placement.LandFits(seed, 3.5f, 2.2f, out var height) || !Finite(height)) return Miss.Terrain;
        seed.y = height;
        var hint = seed - anchor;
        hint.y = 0;
        if (!placement.Free(seed, 3.5f, reach, true)) return Miss.PoVFree;
        if (placement.HasPieces(seed)) return Miss.Pieces;
        // PoV shifts the seat by up to 9 m. Check its full clearance at the final
        // position. Loaded terrain also supports PoV's alternate, non-grid fit.
        var result = TrySeat(zone, out at, out yaw);
        if (result == Miss.None || !zones.IsZoneLoaded(zone)) return result;
        return TrySeat(null, out at, out yaw);

        Miss TrySeat(Vector2s? grid, out Vector3 point, out float rotation)
        {
            if (!placement.Fit(seed, grid, site.Biome, reach, hint, out point, out rotation) || !Finite(rotation))
                return Miss.PoVFit;
            if (!InRange(point, anchor, reach) || ZoneSystem.GetZone(point) != zone) return Miss.Range;
            if (placement.Blocked(point, reach)) return Miss.Obstructed;
            if (EntranceBlocker(point, reach) != null) return Miss.Protected;
            if (!Footprint(point).All(GameWorld.IsGenerated)) return Miss.Footprint;
            return Miss.None;
        }
    }

    private ZDO? EntranceBlocker(Vector3 at, float reach)
    {
        var zone = ZoneSystem.GetZone(at);
        // Includes inactive neighbors. PoV clears wild objects along the approach and
        // shapes ground up to 12 + 9.5 m behind the gate. Never cross into virgin terrain.
        for (var x = zone.x - 1; x <= zone.x + 1; ++x)
        for (var z = zone.y - 1; z <= zone.y + 1; ++z)
        {
            var neighbor = new Vector2s(x, z);
            foreach (var obj in GameWorld.GetZDOs(neighbor))
            {
                var id = obj.GetPrefab();
                var range = id == GateId ? 60 : id == Ward ? 52 : Math.Max(22, reach);
                if (Flat(obj.GetPosition(), at) > range * range) continue;
                if (obj.GetLong(ZDOVars.s_creator) != 0 || id == Ward || protectedIds.Contains(id) ||
                    PathOfValheimProtection.IsEntranceObstacle(id) || JotunInvasionProtection.IsProtectedObject(obj) ||
                    EpicLootProtection.IsProtectedObject(obj, true, true)) return obj;
            }
        }
        return null;
    }

    private static IEnumerable<Vector2s> Footprint(Vector3 at)
    {
        var zone = ZoneSystem.GetZone(at);
        for (var x = zone.x - 1; x <= zone.x + 1; ++x)
        for (var z = zone.y - 1; z <= zone.y + 1; ++z)
        {
            var cell = new Vector2s(x, z);
            var center = ZoneSystem.GetZonePos(cell);
            var dx = Math.Max(0, Math.Abs(center.x - at.x) - 32);
            var dz = Math.Max(0, Math.Abs(center.z - at.z) - 32);
            if (dx * dx + dz * dz <= 22 * 22) yield return cell;
        }
    }

    private IEnumerator SearchHall(HallSite site)
    {
        var anchor = Anchor(site);
        var reach = placement.Reach(site.Biome, site.Zone);
        if (!Surface(anchor) || ZoneSystem.GetZone(anchor) != site.Zone || !Finite(reach) || reach < 1 || reach > 60)
        {
            Fail(site, "invalid site or entrance dimensions");
            yield break;
        }
        var frame = Stopwatch.StartNew();
        var samples = 0;
        var loads = 0;
        var visited = new HashSet<(int, int)>();
        var touched = new HashSet<Vector2s>();
        var rejected = new int[(int)Miss.Recheck + 1];
        var emptyDraws = 0;
        string Diagnostic()
        {
            var counts = Enumerable.Range(1, rejected.Length - 1).Where(i => rejected[i] > 0)
                .Select(i => $"{(Miss)i}={rejected[i]}");
            return $"search origin {Coordinates(anchor)}, seeds={visited.Count}, empty draws={emptyDraws}, " +
                string.Join(", ", counts);
        }
        try
        {
            foreach (var point in Samples(site, anchor, reach))
            {
                if (samples >= 12 || frame.ElapsedMilliseconds >= 4)
                {
                    yield return null;
                    yield return WaitForWorld();
                    samples = 0;
                    frame.Restart();
                }
                if (point is not Vector3 seed || !Surface(seed)) { emptyDraws++; samples++; continue; }
                if (!visited.Add(((int)Math.Round(seed.x), (int)Math.Round(seed.z)))) continue;
                var miss = Fit(site, anchor, seed, reach, out var at, out _);
                // Empty sectors need just a set lookup. Keep the frame time cap, but
                // reserve the sample budget for work that actually queries terrain.
                if (miss != Miss.Ungenerated) samples++;
                if (miss != Miss.None) { rejected[(int)miss]++; continue; }
                var cells = Footprint(at).ToArray();
                if (++loads > 12) break;
                var timer = Stopwatch.StartNew();
                while (!cells.All(zones.IsZoneLoaded))
                {
                    yield return WaitForWorld();
                    if (timer.Elapsed.TotalSeconds >= 15 || !cells.All(GameWorld.IsGenerated))
                    {
                        Fail(site, "terrain not ready near " + Coordinates(at) + ". " + Diagnostic());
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
                // Refit on loaded terrain and never poke a new sector based on a stale fit.
                miss = Fit(site, anchor, seed, reach, out at, out var yaw);
                if (miss != Miss.None || !Footprint(at).All(zone => GameWorld.IsGenerated(zone) && zones.IsZoneLoaded(zone)))
                {
                    rejected[(int)(miss == Miss.None ? Miss.Recheck : miss)]++;
                    continue;
                }
                if (!StillMissing(site)) yield break;
                if (Flat(Anchor(site), anchor) > 0.01)
                {
                    Fail(site, "anchor changed during search");
                    yield break;
                }
                WriteHall(site, at, yaw);
                yield break;
            }
            if (!StillMissing(site)) yield break;
            if (loads > 12) Fail(site, "terrain retry limit reached. " + Diagnostic());
            // Only PoV's late placement mode searches beside an existing dungeon.
            // Free ground (0) and first-generation replacement (1) do not authorize removal.
            else if (site.Mode == 2)
                yield return ReplaceDungeon(site, anchor, reach, touched, Diagnostic());
            else Fail(site, "no safe generated ground within 250m. " + Diagnostic());
        }
        finally
        {
            if (ReferenceEquals(zones, ZoneSystem.instance) && ReferenceEquals(scene, ZNetScene.instance) &&
                ReferenceEquals(manager, ZDOMan.instance))
                foreach (var cell in touched)
                    GameWorld.ReleaseZone(cell, obj => PathOfValheimDungeons.ProtectsSurfaceZone(obj.GetPrefab()) ||
                        PathOfValheimDungeons.IsRunPrefab(obj.GetPrefab()));
        }
    }
}
