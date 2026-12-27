using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace FreshWorld.Engine;

/// <summary>Returns generated zones to their ungenerated state; ordinary world streaming regenerates them later.</summary>
internal class ResetZones : ZoneOperation
{
    private static readonly Action<Minimap, float> UpdateLocationPins =
        AccessTools.MethodDelegate<Action<Minimap, float>>(AccessTools.Method(typeof(Minimap), "UpdateLocationPins"));
    private readonly Dictionary<Vector2s, BorderDirection> _borders = new();
    private GameWorld.ZoneDeletionPlan.Workspace? _workspace;
    private int _reset;

    public ResetZones(Action<string> log, OperationParameters args, HashSet<Vector2s>? candidates = null) : base(log, args, candidates) { }

    protected override bool ExecuteZone(Vector2s zone)
    {
        HashSet<Vector2s>? members = null;
        var grouped = Args.ZoneGroups?.TryGetValue(zone, out members) == true;
        var surface = members ?? new HashSet<Vector2s> { zone };
        var dungeon = Args.PrepareDungeonReset?.Invoke(surface);
        var retain = dungeon?.RetainObject ?? Args.RetainObject;
        // A synchronous mod callback must never borrow the active plan's storage.
        var workspace = _workspace ?? new();
        _workspace = null;
        var plan = new GameWorld.ZoneDeletionPlan(surface, Args.ProtectEpicLoot, Args.ProtectEpicLootBounties,
            Args.AlwaysProtected, retain, dungeon?.AdditionalObjects, workspace: workspace);
        try
        {
            var objects = grouped ? null : GameWorld.ReadSector(zone, workspace.Sector);
            if (objects != null && dungeon == null && retain == null &&
                !objects.Exists(zdo => zdo.GetConnectionZDOID(ZDOExtraData.ConnectionType.SyncTransform) != ZDOID.None))
                plan.CaptureSingle(zone, objects, Args.CanDeleteObject);
            else
            {
                if (objects != null && Args.CanDeleteObject != null && objects.Exists(zdo => !Args.CanDeleteObject(zdo) && retain?.Invoke(zdo) != true))
                    throw new DungeonResetBlockedException($"Zone {zone} contains excluded objects; regeneration was skipped.");
                plan.CaptureSectors(objects);
                // Capture validates its snapshot. Only a dungeon callback intervenes here.
                if (dungeon != null)
                {
                    dungeon.Validate();
                    plan.Validate();
                }
                // Group members are reserved from individual resets and authorized as a unit.
                plan.ValidateZoneAttachments(grouped ? null : Args.CanDeleteObject);
            }
            plan.ClaimZoneObjects();
            OnMutationStarting();
            foreach (var sector in surface) RecordBorders(sector);
            plan.Delete();
            dungeon?.Complete();
        }
        catch (DungeonResetBlockedException) when (plan.Stage is "Plan" or "Preflight") { throw; }
        catch (Exception error)
        {
            var reported = plan.ReportFailure(Args.Warn ?? Log, Args.RunId, zone, grouped, error);
            bool canIsolate;
            try { canIsolate = reported && surface.Contains(zone) && plan.CanIsolate(error, surface); }
            catch (Exception verificationError)
            {
                throw new AggregateException("Could not verify the scope of the failed deletion plan.", error, verificationError);
            }
            if (canIsolate)
                throw new ZoneResetResidualException(this, surface.ToArray(), error, plan.OwnershipRefused);
            throw;
        }
        finally
        {
            _workspace = workspace.Release();
        }
        // A failure in dungeon finalization or in a later member's release is fatal.
        foreach (var sector in surface) ReleaseGeneration(sector);
        if (grouped) Log($"Location zone group at {zone}: {surface.Count} sectors reset together.");
        return true;
    }

    protected virtual void OnMutationStarting() { }

    private void RecordBorders(Vector2s zone)
    {
        // Deleting a TerrainCompiler may already change terrain before a later deletion/mod hook
        // fails. Record neighbors before the first destructive call so partial cleanup repairs them.
        AddBorder(zone.x, zone.y - 1, BorderDirection.North);
        AddBorder(zone.x - 1, zone.y, BorderDirection.East);
        AddBorder(zone.x, zone.y + 1, BorderDirection.South);
        AddBorder(zone.x + 1, zone.y, BorderDirection.West);
        AddBorder(zone.x + 1, zone.y - 1, BorderDirection.NorthWest);
        AddBorder(zone.x - 1, zone.y - 1, BorderDirection.NorthEast);
        AddBorder(zone.x + 1, zone.y + 1, BorderDirection.SouthWest);
        AddBorder(zone.x - 1, zone.y + 1, BorderDirection.SouthEast);
    }

    private void ReleaseGeneration(Vector2s zone)
    {
        var world = ZoneSystem.instance;
        if (world.m_locationInstances.TryGetValue(zone, out var location))
        {
            location.m_placed = false;
            var position = location.m_position;
            position.y = WorldGenerator.instance.GetHeight(position.x, position.z);
            location.m_position = position;
            world.m_locationInstances[zone] = location;
        }

        GameWorld.RemoveGeneratedZone(zone);
        _reset++;
    }

    private void AddBorder(int x, int y, BorderDirection direction)
    {
        if (x < short.MinValue || x > short.MaxValue || y < short.MinValue || y > short.MaxValue) return;
        var zone = new Vector2s(x, y);
        if (_borders.TryGetValue(zone, out var existing)) direction |= existing;
        _borders[zone] = direction;
    }

    protected override void OnEnd()
    {
        var borders = _borders.Where(entry => GameWorld.IsGenerated(entry.Key))
            .ToDictionary(entry => entry.Key, entry => entry.Value);
        if (borders.Count > 0) TerrainResetter.ResetBorders(borders, Args.CanResetTerrain);
        ClutterSystem.instance?.ClearAll();
        GameWorld.RecalculateTerrain();
        if (Minimap.instance != null) UpdateLocationPins(Minimap.instance, 1000);
        Log($"Zone reset: {_reset} zones reset.");
    }
}
