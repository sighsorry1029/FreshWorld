using System.Reflection;
using PassiveTree;
using UnityEngine;

namespace FreshWorld.Engine;

// Only the external PoV calls are simulated. Site selection, save, loading, rechecks,
// recovery and verification all run through the source-linked FreshWorld code.
internal static class HallsPlacementApi
{
    internal static HallsPlacementStub? Current;
    internal static IHallsPlacement Bind(Assembly assembly) =>
        assembly == typeof(TestPlugin).Assembly && Current is { } api
            ? api : throw new NotSupportedException("PoV placement API unavailable.");
}

internal sealed class HallsPlacementStub : IHallsPlacement
{
    private int nextId = 30000;
    public int Spawns, KeyWrites;
    public bool OmitEdge;
    public Action? OnFit;
    public Func<Vector3, bool> Obstructed = _ => false;
    public Func<Vector3, float, Vector3?> Candidate = (anchor, spread) =>
        spread < 64 ? null : new Vector3(anchor.x + 64, 77, anchor.z);

    public float Reach(Heightmap.Biome biome, Vector2s site) => 9;
    public Vector3? Ground(Vector3 anchor, float spread, float radius, int tries, Random rng,
        float maxSlope, float reach, bool wildOk) => Candidate(anchor, spread);
    public bool Free(Vector3 point, float radius, float reach, bool wildOk) => !Obstructed(point);
    public bool LandFits(Vector3 point, float radius, float maxSlope, out float height)
    {
        height = WorldGenerator.instance.GetHeight(point.x, point.z);
        return true;
    }
    public bool HasPieces(Vector3 point) => false;
    public bool Blocked(Vector3 point, float reach) => Obstructed(point);
    public bool LoadedOnly, RejectReplacement, WetCenter;
    public void ValidateSpawn() { }
    public bool Fit(Vector3 point, Vector2s? zone, Heightmap.Biome biome, float reach,
        Vector3? hint, out Vector3 at, out float yaw, Vector2s? replacing = null, float maxShift = 9f)
    {
        OnFit?.Invoke();
        at = point;
        yaw = 45;
        if (replacing.HasValue)
        {
            if (WetCenter) at.x += 3;
            return !RejectReplacement && zone == replacing && (!WetCenter || maxShift >= 3);
        }
        return (!LoadedOnly || !zone.HasValue) && !Obstructed(point);
    }

    public ZDO AddEntrance(Vector2s site, Heightmap.Biome biome, Vector3 at, int level = 37, float yaw = 45)
    {
        ZDO Add(string name, Vector3 position)
        {
            var obj = new ZDO(nextId++, name, position) { Persistent = true };
            ZDOMan.instance.Add(obj);
            return obj;
        }
        var gate = Add("PoV_HallsGate", at);
        gate.Rotation = Quaternion.Euler(0, yaw, 0);
        gate.Set("h.gsite".GetStableHashCode(), $"{site.x}_{site.y}");
        gate.Set("h.gtheme".GetStableHashCode(), biome == Heightmap.Biome.BlackForest ? 1 : 2);
        gate.Set("h.gvar".GetStableHashCode(), (site.x + site.y) & 1);
        gate.Set("h.gseat".GetStableHashCode(), 1);
        gate.Set("pt.enc.lvl".GetStableHashCode(), level);
        Vector3 Offset(float z) => at + gate.Rotation * new Vector3(0, -.08f, z);
        Add("PoV_HallsPad", Offset(-1));
        Add("PoV_HallsPad", Offset(-5.5f));
        Add("PoV_HallsPadEdge", Offset(-4.5f));
        if (!OmitEdge) Add("PoV_HallsPadEdge", Offset(-12));
        return gate;
    }

    public void Spawn(Vector3 at, float yaw, Heightmap.Biome biome, Vector2s site)
    {
        RequireSave();
        Spawns++;
        AddEntrance(site, biome, at, yaw: yaw);
        var slug = $"{site.x}_{site.y}".Replace('-', 'm');
        SetKey($"pov_hallsgate_{slug} {Math.Round(at.x)}_{Math.Round(at.z)}_37");
    }
    public void SetKey(string line)
    {
        RequireSave();
        KeyWrites++;
        var prefix = line.Split(' ')[0] + " ";
        WorldKeys.Records.RemoveAll(old => old.StartsWith(prefix, StringComparison.Ordinal));
        WorldKeys.Records.Add(line);
    }
    private static void RequireSave()
    {
        if (ZNet.instance.SaveCalls == 0 || ZNet.instance.IsSaving())
            throw new InvalidOperationException("PoV write before save barrier");
    }
}
