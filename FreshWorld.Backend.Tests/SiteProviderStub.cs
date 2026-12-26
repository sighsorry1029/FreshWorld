namespace Sighsorry.Sites;

// Deliberately mirrors the public contract. Tests bind by reflection via this assembly.
public static class SiteProvider
{
    public static Func<Action<string, string, int[], int[]>, bool> Enumerate = null!;
    public static Func<string, Func<int, int, bool>, Func<ZDO, bool>, int> Reset = null!;
    public static bool EnumerateV1(Action<string, string, int[], int[]> visit) => Enumerate(visit);
    public static int ResetV1(string key, Func<int, int, bool> allowZone, Func<ZDO, bool> allowObject) =>
        Reset(key, allowZone, allowObject);

    public static void Register(string id = "sighsorry.CustomOcean")
    {
        BepInEx.Bootstrap.Chainloader.PluginInfos[id] = new() { Instance = new ZDO() };
        Enumerate = visit => { visit("opaque", "CO_Wreck", [0, 1], [0, 0]); return true; };
        Reset = (key, zone, obj) => { Fake.Calls.Add("renew:" + key); return 1; };
    }
}
