# Changelog

## 1.2.10

- Zone resets now run faster and use less temporary memory, especially in areas with many unloaded objects. FreshWorld still checks ownership before deleting anything and skips zones where it can safely isolate an ownership failure.

## 1.2.9

- Fixed a zone reset failure when another mod redirects ownership of an attached object such as a Tick. FreshWorld retries only when the entire attachment chain can be safely removed together.
- Zone resets now check ownership before deleting anything. If the server cannot take ownership and the failure is safely contained, FreshWorld skips that zone or linked group for the rest of the run and continues elsewhere. Skipped zones are eligible again on the next run.

## 1.2.8

- **Back up your world before resetting sites.** Regular zone and location resets now protect CustomOcean and NewWorld sites even when `Sites` is disabled.
- Enable `Sites` to reset existing sites, and use `SiteIds` to limit which sites are included. Site resets are off by default, require providers with Site V1 support and respect zone protection.

## 1.2.7

- **Back up your world before running `freshworld pov`.** The command checks more spots within 250 m of a missing Halls entrance. If none fit, it can permanently replace the vanilla dungeon at that site and remove its contents. No zone list is needed. Scheduled resets and plain `freshworld` never use this fallback.
- Replacement skips sites with nearby players, protected objects or overlapping locations. If PoV fails to create a complete entrance after removal, the command stops before replacing another dungeon.
- `freshworld status` now lists failed sites first and explains why placement failed. When a protected object blocks replacement, the report includes its name or prefab ID and coordinates.
- Updated the embedded ServerSync library for Valheim 1.0.32 and improved checks for pending logins.

## 1.2.6

- On Path of Valheiman 7.5.7, run `freshworld pov` once to find and restore missing Halls of Oaths entrances on generated land. No player needs to visit the site. PoV places the entrance and its terrain pads at a safe spot within 250 m of the original site.
- If a gate is already standing but its coordinates are missing, FreshWorld restores the record without moving the gate. Unexplored sites, conflicting records and unsafe locations are left alone. Planned sites alone do not block resets.
- Use `freshworld status` in the console or over RCON to check the last PoV repair in the current world session. It now lists entrance coordinates and explains skipped or failed repairs.

## 1.2.5

- If a planned object survives deletion and FreshWorld can confirm the problem is confined to one zone or location group, maintenance skips that area for the rest of the run and continues elsewhere. Objects already removed stay removed. Check `freshworld status` for partial results. The next run checks the area again.
- Path of Valheiman mirror totems keep their levels and captures while nearby terrain can still reset. `BlightProtection` now protects zones containing an Altar of the Pact linked to an active Blight.

## 1.2.4

- Added `RunicVeinVegetation`, enabled by default. Path of Valheiman's ten natural runic ore deposits can now return when a fully reset zone generates again. Resource and location resets preserve existing deposits. Set the option to `false` to keep PoV's one-time placement.
- `AzuriteVegetation` now defaults to `true`. New configurations use zone vegetation for natural azurite while PoV still handles vein upgrades and Blight spawns. Existing cfg values are preserved.

## 1.2.3

- Fixed a Valheim 1.0.30 error that stopped maintenance after the world save when FreshWorld looked up location prefab names. Custom locations with a registered name remain eligible.
- Updated terrain restoration for Valheim 1.0.30. Resource and zone-border resets now preserve the snow timer in the new terrain save format and still support terrain saved in the previous format.

## 1.2.2

- Fixed a maintenance failure during Odin's Hollow detection when another location had an empty prefab reference.
- FreshWorld skips dungeon processing for an absent mod when its saved objects are also absent. After mod removal, recognized objects keep their protection. A placed Odin's Hollow entrance that needs the missing mod to resolve its interior stops the run before any reset.
- Path of Valheiman's `DungeonProtection` now covers Halls entrance terrain pads, including pads across a zone boundary. Each pad protects its own zone.
- On PoV versions that use terrain pads, `freshworld pov` leaves missing Halls gates to PoV. Visit the original site and keep it loaded so PoV can place the entrance. The command still restores missing Warden and Power altars.

## 1.2.1

- Added server-synced `DungeonProtection`, `MerchantProtection`, and `TreasureProtection` under `[Path of Valheiman]`, all enabled by default. Settings support host cfg hot reload and apply to the next run.
- Preserved PoV Halls entrances, personal sessions, dungeon interiors, and pending rewards during resets. Ground below sky interiors can still reset when other protection rules allow it. PoV continues to control completion, rewards, and cleanup.
- Protected Ragn, Sigrid, Wanderer, and closed or dispensing PoV treasure caches in their own zones, including saved objects in unloaded zones. Empty caches no longer reserve their zones on later runs.
- Extended `freshworld pov` to restore missing Halls entrances with valid placement records while preserving their original identity, theme, variant, and level. Existing entrances and ambiguous records are skipped; personal sessions and rewards are never recreated.
- Added Odin's Hollow support to clear saved multi-zone sky interiors when their registered entrance resets, without resetting the ground below neighboring sectors. Interiors remain protected when their entrance is retained. Unfinished deletion or uncertain dungeon data prevents unsafe regeneration.
- Added regression checks for dungeon separation, object retention, repair races, configuration sync, and native cleanup. Updated the compatibility guide with repair limits and gameplay checks.

## 1.2.0

- Allowed maintenance to continue in safe areas after a location prefab reaches its 30-second planning timeout. Every instance of that prefab is excluded with at least 3x3 zones of protection, expanded to cover larger known bounds and connected locations.
- Verified original location and AltBiome definitions before allowing a partial run. Unknown bounds or unverified asset-loading hooks still stop maintenance before resets begin.
- Applied planning exclusions to zone, resource, terrain and location resets, including SafeZones=0, and removed excluded targets from automatic percentage selection. Partial completion is reported clearly; exclusions last for one run and the next run tries loading the prefab again.
- Added low-frequency IsLoading and loading-progress diagnostics to failure and timeout warnings, including sample age and observed time without progress. Normal logs and the per-prefab timeout remain unchanged.
- Kept partial runs compatible with the game's normal ground-height updates and removal of unused unique-location instances. Added regression coverage for exclusions, metadata changes, AltBiome sources and diagnostic failures.
- Updated the BepInExPack dependency to 5.4.2360.

## 1.1.10

- Added server-synced `ResourceExcludedZones` under `[Protection]`. List zone coordinates as `12:-8,13:-8` to skip both resource reset groups during automatic and manual runs, even with `ResourceSafeZones=0`. Empty by default; the same coordinates apply to every world using the cfg.
- Excluded resource-only targets before automatic percentage selection. Resource terrain edits and recursive object deletion from neighboring zones also respect the list. Zone resets, location resets, and native placement across zone borders remain independent.
- Added coordinate validation and regression checks for cfg reload, administrator edits, immutable run settings, selection, and existing protection rules.

## 1.1.9

- Added optional maintenance coordination with ServerManager so tracked Upgrade World cron jobs and FreshWorld resets do not run at the same time. No new configuration fields or extra saves are required; FreshWorld keeps its existing pre-reset save.
- Shared the same execution lock with manual resets and Path of Valheiman restoration. World/session ownership and cleanup checks prevent premature release while work is still active. This prevents overlapping participating operations, not a dependency on a successful earlier reset; direct Upgrade World commands remain outside the integration.
- Added bounded diagnostics for location-zone deletion failures, including the run, stage, prefab, ZDO ID, position, protection and deletion path. Group-local preflight checks stop changed or unplanned objects from being silently removed or allowing unsafe regeneration.
- Added regression coverage for lock ownership, world changes, failure cleanup and residual objects. Existing reset protections and normal game saving remain in place.

## 1.1.8

- Removed the overall 180-second location planning limit so large location registries can finish loading without stopping normal progress.
- Kept the independent 30-second timeout for each prefab, pause handling, failure diagnostics, and reference cleanup. Reset and protection rules are unchanged.
- Added regression checks for long planning runs, individual prefab timeouts, readiness at the deadline, and paused loading.

## 1.1.7

- Added optional Path of Valheiman protection for Warden and Power altars and active Blight objectives, including saved objects in unloaded zones. Blight veins and ordinary mobs do not reserve zones by themselves.
- Added `freshworld pov` to restore missing Warden and Power altars from PoV's recorded coordinates after a successful world save. Existing objects and ambiguous matches are skipped.
- Added server-synced `AzuriteVegetation`, disabled by default. Natural azurite can regenerate through vegetation while keeping PoV promotion and Blight spawning. Existing nearby veins prevent overlapping placement; enabling the option does not remove old duplicates or restore mined grades.
- Preserved Expand World Data vegetation metadata during resource resets, respected disabled definitions, and rejected mixed-prefab entries before deletion when safe replacement cannot be verified.
- Moved `EpicLootProtection` and `EpicLootBountyProtection` from `[Protection]` to `[EpicLoot]`. Move custom values to the new section; they are not migrated automatically. Configuration Manager now orders General, Reset, Protection, EpicLoot, and Path of Valheiman. Earlier PoV preview settings use `[Path of Valheiman]` instead of `[Path of Valheim]`.

## 1.1.6

- Added a location planning report on failure or cancellation, including the current prefab or anchor, processing stage, progress, stage timings, and slowest completed prefab.
- Added definition count and elapsed time to the existing planning summary, without per-frame logging or extra asset queries. Restoration rules and time limits are unchanged.

## 1.1.5

- Fixed FreshWorld blocking world saves after an Upgrade World update. Compatibility now checks the relevant cleanup logic and active patches instead of a fixed DLL identity; Upgrade World 1.85 and 1.86 share the recognized implementation.
- Unrecognized or incomplete combinations now disable FreshWorld maintenance and save changes without cancelling world saves. Authenticated status commands report the reason; resolving the conflict and restarting re-enables FreshWorld.
- Added safe cancellation of active maintenance, including pending zone, deletion and login cleanup before removing operational patches. Disabled leftover configuration-change callbacks.
- Added regression checks for unrelated rebuilds, changed cleanup logic, partial patches, repeated chunk saves and disabled-state cleanup. Previously unsaved progress or damaged saves still require separate recovery.

## 1.1.4

- Fixed an empty-chunk save conflict with Upgrade World 1.85 that could leave missing chunk files and prevent the world from loading. FreshWorld now lets its verified cleanup patches handle empty chunks when both mods are installed.
- Kept FreshWorld's existing save correction when those Upgrade World patches are absent. Incomplete or unrecognized combinations now block new world saves before preparation and log the conflicting patches.
- Added isolated checks for load order, partial patch registration, repeated chunk saves and the original missing-file failure. Existing damaged saves still require separate recovery.

## 1.1.3

- Added full-radius location restoration across zone boundaries and server-synced `LocationResetRadii`, defaulting to `MWL_AshlandsFort4=40`.
- Reset connected location sectors as one zone group. Every member must pass `ZoneSafeZones` and independent protection checks; protected groups are skipped by the zone stage.
- Allowed selected locations in skipped groups to restore using `LocationSafeZones`. A value of 0 can remove player buildings inside the location radius; player, absolute, Jotun and enabled EpicLoot protection still apply.
- Prevented additional location resets after a successful zone reset, even if the area generates again during the same run. Automatic runs use one percentage draw per connected group.
- Reserved managed location areas from separate resource resets and outside border repairs. Added checks for changed location definitions, unfinished loads and overlapping radius restores, and completed queued host-side deletions before grouped zones can regenerate.

## 1.1.2

- Added server-synced `AutomaticResetPercent` (0–100, default 100). Automatic runs randomly select a rounded percentage of eligible zones once and share that selection across all reset stages.
- Kept manual `freshworld` runs at full eligible scope and preserved all protection rules. Later protection skips are not replaced, and reset zones remain outside the candidate pool until generated again.
- Documented that each run draws independently: repeated partial runs do not guarantee that every zone will reset.

## 1.1.1

- Narrowed Jotun invasion protection to the 1x1 zones containing `BlackIce_Core` or `BlackIce_Core_outer`, including their terrain tiles and border repairs. Both objects remain protected from direct and recursive deletion.
- Made objective protection independent of event records. Remaining ice protects its own zone; observed zones stay protected until the current run ends. Missing or invalid event metadata no longer stops maintenance.
- Added `freshworld invasions` to inspect active events and objective objects without changing the world. Results are shown to the requester and written to the host log.
- Added `TheHole01` and `MorkBorg` to the default location list. Existing cfg selections are preserved, and location restoration remains disabled by default.

## 1.1.0

- Restricted `ZoneSafeZones` to 1 or 2. Existing values of 0 must be changed before maintenance can run; resource and location protection still allow 0.
- Added server-synced `AlwaysProtectedPrefabs`, defaulting to `Player_tombstone`. Listed objects and their own zones are protected regardless of SafeZones or PieceBlacklist, without requiring a Piece component or creator.
- Protected listed objects from direct and recursive deletion, and their terrain tiles from restoration and border repairs, including requests from neighboring zones. Native placement from neighboring zones can still cross the boundary.
- Kept observed zones protected until the run ends and applied config changes to the next run. Existing tombstone marker protection and EpicLoot settings remain unchanged.

## 1.0.10

- Protected active Jotun invasion areas from direct resets, terrain restoration, and border repairs, regardless of SafeZones settings.
- Prevented FreshWorld from deleting invasion cores and their outer ice. Newly started invasions are detected during maintenance; observed areas stay protected until the run ends.
- Stopped maintenance when persistent event data is unavailable or invalid. This update does not restore previously lost invasion objectives.
- Updated the BepInExPack dependency to 5.4.2351.

## 1.0.9

- Added independent, server-synced `EpicLootBountyProtection`, disabled by default. When enabled, pending bounty controllers, targets, and their adds protect their own zones and cannot be deleted by FreshWorld.
- Simplified run option selection while preserving accepted manual settings and current automatic settings.

## 1.0.8

- Protected unfound EpicLoot treasure chests and pending treasure controllers in their own zones, with a server-synced `EpicLootProtection` switch enabled by default.
- Skipped zones that remain unavailable after a bounded load wait, reported their status, and cleaned up deferred zone releases without aborting the rest of maintenance.

## 1.0.7

- Fixed a startup error caused by Harmony treating ordinary cleanup methods as patch hooks.
- Embedded ServerSync so administrators can apply Configuration Manager edits to the server while keeping ordinary clients optional.
- Protected player-built Pieces automatically and replaced `PlayerPlacedObjects` with `PieceBlacklist`, defaulting to `fire_pit`. Existing whitelist entries are not converted.
- Kept tombstones as built-in protection markers, independent of the Piece blacklist.
- Simplified internal reset tracking without changing restoration order or stage protection settings.

## 1.0.6

- Ensured completely cleared chunks replace their old chunk files during normal saves, preventing deleted world objects from returning and stacking after a reload.

## 1.0.5

- Added `Cart` to the default `PlayerPlacedObjects` list.

## 1.0.4

- Protected each player's zone and its eight neighbors from direct resets for the rest of a run.
- Added `Raft`, `Karve`, `VikingShip`, and `VikingShip_Ashlands` to the default `PlayerPlacedObjects` list.

## 1.0.3

- Simplified reset tracking and removed redundant candidate and state handling.
- Reduced allocations during large zone and world-object resets.
- Hardened plugin shutdown cleanup and pinned Harmony shutdown overloads.

## 1.0.2

- Added `freshworld` command support for dedicated server consoles and authenticated RCON tools.
- Kept connected-player administrator checks and blocked remote commands from inheriting server-console authority.

## 1.0.1

- Updated for Valheim 1.0.7.
- Updated zone coordinates, world object lookup, console command registration, and terrain refresh handling for the new game APIs.
- Preserved portal cleanup and prevented zone-coordinate wrapping at world boundaries.

## 1.0.0

- Initial release.
