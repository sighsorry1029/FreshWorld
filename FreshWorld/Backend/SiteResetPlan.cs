using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;

namespace FreshWorld.Backend;

/// <summary>
/// A provider owns its object list, reset transaction and persistence. FreshWorld owns the
/// run snapshot, sector reservations, protection decisions and schedule. Never retain a
/// provider, a callback or a ZDO across runs.
/// </summary>
internal sealed class SiteResetPlan
{
    private const string Api = "Sighsorry.Sites.SiteProvider";
    private const string Ocean = "sighsorry.CustomOcean";
    private const string NewWorld = "sighsorry.NewWorld";
    private static readonly int OceanMarker = "CO_SiteId".GetStableHashCode();
    private static readonly int NewWorldMarker = "sighsorry.NewWorld.site.slot".GetStableHashCode();
    private delegate bool Enumerate(Action<string, string, int[], int[]> visit);
    private delegate int Reset(string key, Func<int, int, bool> allowZone, Func<ZDO, bool> allowObject);

    internal static bool Tagged(ZDO zdo) => zdo.GetLong(OceanMarker) != 0 || zdo.GetLong(NewWorldMarker) != 0;
    internal readonly HashSet<Vector2s> Reserved = new();
    internal readonly Dictionary<string, List<Site>> Providers = new(StringComparer.Ordinal);

    internal sealed class Site
    {
        internal readonly string Key;
        internal readonly string Kind;
        internal readonly HashSet<Vector2s> Sectors;
        internal readonly Vector2s Representative;
        internal Site(string key, string kind, HashSet<Vector2s> sectors, Vector2s representative)
        {
            Key = key;
            Kind = kind;
            Sectors = sectors;
            Representative = representative;
        }
    }

    private readonly Dictionary<string, Reset> _resets = new(StringComparer.Ordinal);
    private readonly int _thread = Environment.CurrentManagedThreadId;

    // Bind in the owning plugin assembly. The two optional mods export the same public type name.
    private static T Bind<T>(Type type, string name) where T : Delegate
    {
        var signature = typeof(T).GetMethod("Invoke")!;
        var parameters = signature.GetParameters().Select(p => p.ParameterType).ToArray();
        var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly,
            null, parameters, null);
        if (method == null || method.IsGenericMethod || method.ReturnType != signature.ReturnType ||
            !method.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters))
            throw new MissingMethodException(Api, name);
        return (T)method.CreateDelegate(typeof(T));
    }

    internal void Capture(HashSet<Vector2s> generated, bool enabled, string[] ids, Action<string> log, Action<string> warn)
    {
        var filter = new HashSet<string>(ids, StringComparer.Ordinal);
        var seenKinds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var guid in new[] { Ocean, NewWorld })
        {
            if (!Chainloader.PluginInfos.TryGetValue(guid, out var plugin)) continue;
            try
            {
                var assembly = plugin.Instance.GetType().Assembly;
                var type = assembly.GetType(Api, throwOnError: true)!;
                if (type.Assembly != assembly || !type.IsPublic || !type.IsAbstract || !type.IsSealed)
                    throw new TypeLoadException($"Expected public static {Api} in {assembly.GetName().Name}.");
                var enumerate = Bind<Enumerate>(type, "EnumerateV1");
                _resets.Add(guid, Bind<Reset>(type, "ResetV1"));
                var keys = new HashSet<string>(StringComparer.Ordinal);
                var targets = new List<Site>();
                var active = true;
                string? invalid = null;
                void Visit(string key, string kind, int[] xs, int[] zs)
                {
                    if (!active || _thread != Environment.CurrentManagedThreadId)
                        throw new InvalidOperationException("Site enumeration must be synchronous on the host thread.");
                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(kind) || !keys.Add(key) ||
                        xs == null || zs == null || xs.Length == 0 || xs.Length != zs.Length)
                    {
                        invalid = "Invalid or duplicate site key, kind or sector list.";
                        return;
                    }
                    var sectors = new HashSet<Vector2s>();
                    for (var i = 0; i < xs.Length; i++)
                    {
                        if (!InRange(xs[i], zs[i])) { invalid = "Site sector outside native coordinate range."; return; }
                        sectors.Add(new Vector2s(xs[i], zs[i]));
                    }
                    Reserved.UnionWith(sectors);
                    seenKinds.Add(kind);
                    if (!enabled || filter.Count != 0 && !filter.Contains(kind)) return;
                    // A single draw represents this whole site. Ungenerated fringe sectors still
                    // participate in protection but cannot make a new site eligible.
                    var members = sectors.Where(generated.Contains).OrderBy(z => z.x).ThenBy(z => z.y).ToArray();
                    if (members.Length > 0) targets.Add(new Site(key, kind, sectors, members[0]));
                }
                try
                {
                    if (!enumerate(Visit)) throw new InvalidOperationException("Provider is not ready.");
                    if (invalid != null) throw new InvalidOperationException(invalid);
                }
                finally { active = false; }
                Providers.Add(guid, targets);
                log($"Site plan ({guid}): {keys.Count} materialized, {targets.Count} targeted.");
            }
            catch (Exception error)
            {
                throw new InvalidOperationException($"Cannot safely reserve sites for {guid} (Site V1). No reset started. {error.Message}", error);
            }
        }
        if (!enabled) return;
        if (Providers.Count == 0) warn("Site reset skipped: neither CustomOcean nor NewWorld is installed.");
        else
        {
            filter.ExceptWith(seenKinds);
            if (filter.Count > 0) warn("No materialized sites matched these SiteIds: " + string.Join(", ", filter) + ".");
        }
    }

    internal bool Renew(string guid, Site site, Func<Vector2s, bool> allowed, Func<ZDO, bool> canDelete)
    {
        var active = true;
        bool Current() => active && _thread == Environment.CurrentManagedThreadId;
        bool AllowZone(int x, int z) => Current() && InRange(x, z) && site.Sectors.Contains(new Vector2s(x, z)) &&
            allowed(new Vector2s(x, z));
        bool AllowObject(ZDO zdo) => Current() && zdo != null && zdo.IsValid() &&
            site.Sectors.Contains(ZoneSystem.GetZone(zdo.GetPosition())) && canDelete(zdo);
        try
        {
            // Validate even if the provider invokes its callbacks only for surviving objects.
            if (!Current() || !site.Sectors.All(allowed)) return false;
            var result = _resets[guid](site.Key, AllowZone, AllowObject);
            if (result != 0 && result != 1)
                throw new InvalidOperationException($"ResetV1 returned {result}.");
            return result == 1;
        }
        catch (Exception error)
        {
            throw new InvalidOperationException($"Site reset failed ({guid}, {site.Kind}, key={site.Key}). {error.Message}", error);
        }
        finally { active = false; }
    }

    private static bool InRange(int x, int z) => x >= short.MinValue && x <= short.MaxValue &&
        z >= short.MinValue && z <= short.MaxValue;
}
