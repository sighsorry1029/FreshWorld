using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FreshWorld.Engine;

/// <summary>Bound once per repair. PoV owns the gate, terrain pads, site identity and world key.</summary>
internal sealed class HallsPlacementApi : IHallsPlacement
{
    private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic;
    private delegate bool CheckLand(Vector3 point, float radius, float slope, out float height);
    private readonly Func<Heightmap.Biome, Vector2s, float> reach;
    private readonly Func<Vector3, float, float, int, System.Random, float, float, bool, Vector3?> ground;
    private readonly CheckLand landFits;
    private readonly Func<Vector3, float, float, bool, bool> free;
    private readonly Func<Vector3, float, bool> builtOver;
    private readonly Func<Vector3, float, bool, bool> obstructed;
    private readonly Func<Vector3, float, Heightmap.Biome, Vector2s, ZoneSystem.SpawnMode, List<GameObject>?, GameObject> spawn;
    private readonly Action<string> setKey;
    private readonly MethodInfo fit;
    private readonly FieldInfo position, heading, gatePrefab, pad, edge;
    private readonly List<MethodInfo> methods = new();
    private readonly List<Piece> pieces = new();

    internal static HallsPlacementApi Bind(Assembly assembly) => new(assembly);

    private HallsPlacementApi(Assembly assembly)
    {
        const string ns = "PassiveTree.Encounters.";
        var gate = assembly.GetType(ns + "Halls.HallsGate", true)!;
        var seat = assembly.GetType(ns + "Halls.HallsSeat", true)!;
        var theme = assembly.GetType(ns + "Halls.Theme", true)!;
        var spot = seat.GetNestedType("Spot", BindingFlags.Public) ?? throw new TypeLoadException("HallsSeat.Spot");
        var encounter = assembly.GetType(ns + "Encounter", true)!;
        var maps = assembly.GetType(ns + "TreasureMaps", true)!;
        var keys = assembly.GetType("PassiveTree.WorldKeys", true)!;
        if (!typeof(MonoBehaviour).IsAssignableFrom(gate) || !theme.IsEnum || !spot.IsClass)
            throw new NotSupportedException("PoV gate, theme or terrain spot type changed.");
        position = Field(spot, "Pos", typeof(Vector3), BindingFlags.Instance);
        heading = Field(spot, "Yaw", typeof(float), BindingFlags.Instance);
        gatePrefab = Field(gate, "prefab", typeof(GameObject), BindingFlags.Static);
        pad = Field(seat, "pad", typeof(GameObject), BindingFlags.Static);
        edge = Field(seat, "edge", typeof(GameObject), BindingFlags.Static);

        reach = BindMethod<Func<Heightmap.Biome, Vector2s, float>>(gate, "Reach");
        ground = BindMethod<Func<Vector3, float, float, int, System.Random, float, float, bool, Vector3?>>(encounter, "Ground");
        landFits = BindMethod<CheckLand>(encounter, "LandFits");
        free = BindMethod<Func<Vector3, float, float, bool, bool>>(encounter, "Free");
        builtOver = BindMethod<Func<Vector3, float, bool>>(maps, "BuiltOver");
        obstructed = BindMethod<Func<Vector3, float, bool, bool>>(encounter, "Obstructed");
        fit = Method(seat, "Fit", spot, typeof(Vector3), typeof(float), typeof(Vector2s?), typeof(Heightmap.Biome),
            typeof(float), typeof(Vector3?), typeof(Vector2s?), typeof(string));
        spawn = BindMethod<Func<Vector3, float, Heightmap.Biome, Vector2s, ZoneSystem.SpawnMode, List<GameObject>?, GameObject>>(gate, "Spawn");
        Method(keys, "Lines", typeof(IReadOnlyList<string>));
        Method(keys, "get_Synced", typeof(bool));
        setKey = BindMethod<Action<string>>(keys, "Set");

        // Check the actual path used by PlaceBeside, including the mutation order. SpawnAt
        // makes a temporary identity and cannot replace a natural entrance.
        var beside = Method(gate, "PlaceBeside", typeof(bool), typeof(Vector2s), typeof(Vector3), typeof(Heightmap.Biome), typeof(bool));
        var setup = gate.GetMethod("Setup", Declared | BindingFlags.Instance | BindingFlags.ExactBinding, null,
            new[] { theme, typeof(int), typeof(string) }, null);
        if (setup == null || setup.ReturnType != typeof(void) || setup.ContainsGenericParameters)
            throw new MissingMethodException(gate.FullName, "Setup");
        methods.Add(setup);
        var themeOf = Method(assembly.GetType(ns + "Halls.HallsDefs", true)!, "ThemeOf", theme, typeof(Heightmap.Biome));
        var levelAt = Method(encounter, "LevelAt", typeof(int), typeof(Vector3));
        var level = Method(encounter, "Level", typeof(int), typeof(ZNetView));
        var writeInt = typeof(ZDO).GetMethod("Set", new[] { typeof(string), typeof(int) })
            ?? throw new MissingMethodException("ZDO.Set(string,int)");
        var writeId = typeof(ZDO).GetMethod("Set", new[] { typeof(string), typeof(string) })
            ?? throw new MissingMethodException("ZDO.Set(string,string)");
        var seating = Method(seat, "Seat", typeof(void), typeof(GameObject), typeof(ZoneSystem.SpawnMode), typeof(List<GameObject>), typeof(int));
        var padAt = Method(seat, "PadAt", typeof(void), typeof(Vector3), typeof(float), typeof(ZoneSystem.SpawnMode), typeof(List<GameObject>));
        var clear = Method(seat, "ClearWild", typeof(int), typeof(Vector3), typeof(float));
        var serverApply = Method(keys, "ServerApply", typeof(void), typeof(string), typeof(string), typeof(bool));
        var apply = Method(keys, "Apply", typeof(bool), typeof(string), typeof(string), typeof(bool));
        var allowed = Method(seat, "Allowed", typeof(bool), typeof(Vector3), typeof(Vector2s?), typeof(Vector3),
            typeof(float), typeof(Vector2s?), typeof(List<Vector3>));
        var nearby = Method(encounter, "NearLocation", typeof(bool), typeof(Vector3), typeof(float), typeof(Vector2s?));
        var built = Method(encounter, "Built", typeof(bool), typeof(Vector3), typeof(float));
        CheckHooks();
        Require(beside, reach.Method, ground.Method, fit, builtOver.Method, obstructed.Method, spawn.Method);
        Require(ground.Method, landFits.Method, free.Method);
        Require(free.Method, nearby, built, obstructed.Method);
        Require(fit, allowed);
        Require(allowed, nearby, built);
        Require(builtOver.Method, built, "guard_stone");
        Require(spawn.Method, gatePrefab, themeOf, setup, seating, levelAt, "pov_hallsgate_", setKey.Method);
        Require(setup, "h.gtheme", writeInt, "h.gvar", writeInt, "h.gsite", writeId, level);
        Require(level, levelAt, "pt.enc.lvl", writeInt);
        Require(seating, padAt, clear, "h.gseat", writeInt);
        Require(padAt, pad, edge);
        Require(setKey.Method, serverApply);
        Require(serverApply, apply, "PoV_WorldKeyDelta");
    }

    private static FieldInfo Field(Type owner, string name, Type type, BindingFlags scope)
    {
        var field = owner.GetField(name, Declared | scope);
        return field?.FieldType == type ? field : throw new MissingFieldException(owner.FullName, name);
    }

    private MethodInfo Method(Type owner, string name, Type result, params Type[] args)
    {
        var method = owner.GetMethod(name, Declared | BindingFlags.Static | BindingFlags.ExactBinding, null, args, null);
        if (method == null || method.ReturnType != result || method.ContainsGenericParameters)
            throw new MissingMethodException(owner.FullName, name);
        methods.Add(method);
        return method;
    }

    private T BindMethod<T>(Type owner, string name) where T : Delegate
    {
        var signature = typeof(T).GetMethod("Invoke")!;
        var args = signature.GetParameters();
        var method = Method(owner, name, signature.ReturnType, args.Select(p => p.ParameterType).ToArray());
        if (!method.GetParameters().Select(p => p.IsOut).SequenceEqual(args.Select(p => p.IsOut)))
            throw new MissingMethodException(owner.FullName, name);
        return (T)method.CreateDelegate(typeof(T));
    }

    private static void Require(MethodInfo method, params object[] ordered)
    {
        int next = 0;
        foreach (var instruction in PathOfValheimAzurite.Instructions(method))
        {
            if (ordered[next] is MethodInfo call ? !instruction.Calls(call) : !Equals(instruction.operand, ordered[next])) continue;
            if (++next == ordered.Length) return;
        }
        throw new NotSupportedException($"PoV {method.DeclaringType?.Name}.{method.Name} changed near {ordered[next]}.");
    }

    // Harmony can change a method after the pre-repair save. Only check these PoV helpers.
    private void CheckHooks()
    {
        foreach (var method in methods)
            if (Harmony.GetPatchInfo(method)?.Owners.Count > 0)
                throw new NotSupportedException($"PoV {method.DeclaringType?.Name}.{method.Name} is patched.");
    }

    public float Reach(Heightmap.Biome biome, Vector2s site) => reach(biome, site);
    public Vector3? Ground(Vector3 anchor, float spread, float radius, int tries, System.Random rng, float maxSlope,
        float reach, bool wildOk) => ground(anchor, spread, radius, tries, rng, maxSlope, reach, wildOk);
    public bool Free(Vector3 point, float radius, float reach, bool wildOk) => free(point, radius, reach, wildOk);
    public bool LandFits(Vector3 point, float radius, float maxSlope, out float height) => landFits(point, radius, maxSlope, out height);

    public bool HasPieces(Vector3 point)
    {
        pieces.Clear();
        Piece.GetAllPiecesInRadius(point, 14f, pieces);
        return pieces.Count > 0;
    }

    public bool Blocked(Vector3 point, float reach) =>
        HasPieces(point) || builtOver(point, 20f) || obstructed(point, reach, true);

    public bool Fit(Vector3 point, Vector2s? zone, Heightmap.Biome biome, float reach, Vector3? hint,
        out Vector3 at, out float yaw, Vector2s? replacing = null, float maxShift = 9f)
    {
        var spot = fit.Invoke(null, new object?[] { point, maxShift, zone, biome, reach, hint, replacing, null });
        at = spot == null ? default : (Vector3)position.GetValue(spot)!;
        yaw = spot == null ? default : (float)heading.GetValue(spot)!;
        return spot != null;
    }

    private static void RequirePrefab(FieldInfo field, string name, Type component)
    {
        var value = (GameObject?)field.GetValue(null);
        if (value == null || value.name != name || ZNetScene.instance.GetPrefab(name.GetStableHashCode()) != value ||
            value.GetComponent(component) == null || value.GetComponent<ZNetView>()?.m_persistent != true)
            throw new InvalidOperationException("Missing or incompatible PoV prefab: " + name);
    }

    public void ValidateSpawn()
    {
        CheckHooks();
        RequirePrefab(gatePrefab, "PoV_HallsGate", gatePrefab.DeclaringType!);
        RequirePrefab(pad, "PoV_HallsPad", typeof(TerrainModifier));
        RequirePrefab(edge, "PoV_HallsPadEdge", typeof(TerrainModifier));
    }

    public void Spawn(Vector3 at, float yaw, Heightmap.Biome biome, Vector2s site)
    {
        ValidateSpawn();
        if (spawn(at, yaw, biome, site, ZoneSystem.SpawnMode.Full, null) == null)
            throw new InvalidOperationException("PoV did not return a Halls entrance.");
    }

    public void SetKey(string line)
    {
        CheckHooks();
        if (!line.StartsWith("pov_hallsgate_", StringComparison.Ordinal))
            throw new ArgumentException("Expected a Halls entrance key.", nameof(line));
        setKey(line);
    }
}
