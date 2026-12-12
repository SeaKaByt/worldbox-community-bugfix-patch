# Community Mod Bugfix & Compat Patch (WorldBox / NeoModLoader)

A lightweight, standalone **Harmony runtime bugfix & cross-mod compatibility patch** for popular *WorldBox - God Simulator* Workshop mods (`0.51.2` / `build-719`).

- **Zero asset redistribution:** Does not bundle or modify any upstream mod files. Subscribe to the original mods as usual.
- **Soft / conditional loading:** Automatically detects which supported mods are active and applies only the relevant fixes. Every fix can also be toggled live in **NeoModLoader Mod Settings**.
- **Balance-neutral:** Fixes crashes, `NullReferenceException` popups, and aborted simulation ticks without changing upstream gameplay balance.

---

## Credits & Upstream Mods

Full credit and thanks go to the original mod authors for creating these awesome mods. Upstream authors are completely welcome to adopt any of these fixes directly into their mods:

1. **[外交大修 Diplomacy Overhaul](https://steamcommunity.com/sharedfiles/filedetails/?id=3817246294)** by **Lapis0x0**
2. **[Walls & Sieges](https://steamcommunity.com/sharedfiles/filedetails/?id=3827596767)** by **Rough_Sheriff42**
3. **[Fantasy Realms](https://steamcommunity.com/sharedfiles/filedetails/?id=3851246002)** by **algapriahmed7**
4. **[逐鹿 ZhuluRebuild](https://steamcommunity.com/sharedfiles/filedetails/?id=3830289509)** by **Zhulu Team**

### Source Code & AI Attribution
- **GitHub Repository:** [SeaKaByt/worldbox-community-bugfix-patch](https://github.com/SeaKaByt/worldbox-community-bugfix-patch)
- **Tooling Credit:** Root-cause analysis, IL inspection, Harmony patch code, and bilingual documentation co-authored by **SeaKaByt** & **Google Gemini** (via Google Antigravity).

---

## Detailed Technical Changelog

### `v0.1.3`

#### `BUG-006` — `ArgumentException: Invalid city revenue input` in `ZhuluRebuild.Domain.CityRevenueSettlement.Calculate` (`按国系统 Treasury`)
- **Symptom:** Red error popup (`[ZhuluRebuild ERROR] [YearDriver] ✗ 按国系统 Treasury [...] 异常: Invalid city revenue input — System.ArgumentException at ZhuluRebuild.Domain.CityRevenueSettlement.Calculate <- TreasuryManager.CaptureCityRevenue <- TreasuryManager.TickKingdom`), aborting that kingdom's annual treasury tick.
- **Root Cause:** `CityRevenueSettlement.Calculate` enforces strict per-entry validation invariants (bounds on `AgeTaxPercent`, `EventTaxPercent`, `SteppeTaxPercent`, `CulturalTaxPercent`, `GovernancePercent`, `CollectionPercent <= Math.Max(0, PolicyPercent - GovernancePercent)`, `CityGovernance.Mode` enum range, non-NaN/Infinity, positive & unique `CityId`) and throws `ArgumentException` on any single out-of-range or duplicate entry.
- **Fix (`ZhuluRebuildPatch.CalculatePrefix`):** Soft-detects `ZhuluRebuild.Domain.CityRevenueSettlement` and attaches a Harmony `Prefix` to `Calculate` that sanitizes/clamps every `CityEntry` in-place (deduplicating `CityId`, stripping null/invalid IDs, clamping percentages and enum modes to the exact expected invariants) and logs the exact sanitized field/value to `Player.log` for upstream diagnostics.

---

### `v0.1.2`

#### `BUG-004` — Dead-Clan `NullReferenceException` in `DiplomacyOverhaul.Branches.Dirty` (`议会 · 支系认定`)
- **Symptom:** Red error popup (`[外交大修] 议会 · 支系认定 出错，已跳过，其余照常更新：System.NullReferenceException at CoreSystemObject.getID() <- DiplomacyOverhaul.Branches.Dirty <- Branches.Seed <- Branches.Run`).
- **Root Cause:** In `Branches.Run(bool pFull)`, `Seed(created)` runs at line 145 *before* `Expire()` at line 154 cleans up branches of extinct clans from `_byId`. When a newly split branch copies memories with peer branches in the same kingdom, `Copy(o, b)` calls `Dirty(o, true)` on a peer branch whose `clan` has already died (`clan.data == null`), throwing `NullReferenceException` when `Dirty` accesses `pBranch.clan.id`.
- **Fix (`DiplomacyOverhaulPatch.BranchesDirtyPrefix`):** Skips `Branches.Dirty` when `pBranch.clan == null || pBranch.clan.data == null || !pBranch.clan.isAlive()`, letting `Expire()` cleanly purge the extinct clan's branches immediately afterward.

#### `BUG-005` — Destroyed-Kingdom `NullReferenceException` in `DiplomacyOverhaul.BlocMapView.PlateName` (`界面显示 · 集团视图名牌`)
- **Symptom:** Red error popup (`[外交大修] 界面显示 · 集团视图名牌 出错，已跳过，其余照常更新：System.NullReferenceException at DiplomacyOverhaul.BlocMapView.PlateName <- Patch_BlocMapNameplates.Prefix`).
- **Root Cause:** `BlocMapView.PlateName(Entry)` directly reads `pEntry.kingdom.data.name`. If a kingdom collapses between Bloc map refreshes, `pEntry.kingdom` or `pEntry.kingdom.data` is `null`.
- **Fix (`DiplomacyOverhaulPatch.BlocPlateNamePrefix`):** Guards `PlateName` when `pEntry.kingdom?.data?.name == null`, returning `Blocs.Name(pEntry.bloc)` (or empty string) instead of crashing the nameplate pass.

---

### `v0.1.1`

#### `BUG-003` — Null-Kingdom Building Crash in `WildKingdomsManager.updateDirtyBuildings` (*Diplomacy Overhaul* `wild_buildings_lazy`)
- **Symptom:** Red error popup (`[外交大修] 性能优化 wild_buildings_lazy 出错，已关闭这一项，改用原版逻辑：System.NullReferenceException at WildKingdomsManager.updateDirtyBuildings() [0x00027] <- DiplomacyOverhaul.Perf.WildBuildings.Ensure()`), permanently disabling *Diplomacy Overhaul*'s lazy wild-building rebuild optimization for the session.
- **Root Cause:** Vanilla `WildKingdomsManager.updateDirtyBuildings()` iterates all live buildings (`World.world.buildings`) and directly reads `b.kingdom.wild` without checking `b.kingdom != null`. If any mod leaves a live building with `b.kingdom == null` before dirty-chunk checks run, `WildKingdomsManager.updateDirtyBuildings()` throws `NullReferenceException` when triggered by *Diplomacy Overhaul*'s `WildBuildings.Ensure()`.
- **Fix (`DeadKingdomBuildingPatch.UpdateDirtyWildBuildingsPrefix`):** Replaces `WildKingdomsManager.updateDirtyBuildings()` with a safe index loop over `World.world.buildings.getSimpleList()` that rescues any live building with `kingdom == null || kingdom.data == null` to `"ruins"` before reading `kingdom.wild`. Keeps *Diplomacy Overhaul*'s `wild_buildings_lazy` optimization active with zero red error popups.

---

### `v0.1.0`

### `BUG-001` — Orphan Dead-Kingdom Building Crash (*Diplomacy Overhaul* × *Walls & Sieges*)
- **Symptom:** Red error popup (`[外交大修] 性能优化 sim_zones_buildings 出错，已关闭这一项，改用原版逻辑：System.NullReferenceException at CoreSystemObject.getID() <- ChunkObjectContainer.addBuilding`), permanently disabling *Diplomacy Overhaul*'s `sim_zones_buildings` chunk-building optimization for the rest of the session whenever a kingdom collapses and leaves an orphan structure behind.
- **Root Cause:**
  1. When a kingdom is destroyed, an existing `Building` can briefly retain a reference to the disposed `Kingdom` object (`building.kingdom != null`, `building.kingdom.data == null`).
  2. `ChunkObjectContainer.addBuilding(Building)` indexes buildings by `pBuilding.kingdom.id` (`this.data.id`), which throws `NullReferenceException` when `kingdom.data` is `null`.
  3. *Walls & Sieges* (`Siege.ZonesGuardFinalizer`) patches `SimObjectsZones.checkBuildings` with a Harmony **Finalizer** that waits for the crash, swallows the exception, and reassigns orphan buildings to `"ruins"`.
  4. However, *Diplomacy Overhaul* (`SimZones_CheckBuildings.Prefix`) runs **first** as a Harmony **Prefix** on `SimObjectsZones.checkBuildings`. It hits the `NullReferenceException` inside its own `try/catch`, logs an error popup via `Debug.LogError`, permanently disables `Opt.sim_zones_buildings`, and falls back to vanilla—which then crashes a second time before *Walls & Sieges*'s Finalizer catches it.
- **Fix (`DeadKingdomBuildingPatch`):**
  - Attaches a lightweight, zero-allocation Harmony `Prefix` (two pointer checks on the hot path) to `ChunkObjectContainer.addBuilding(Building)`.
  - If `pBuilding.kingdom == null || pBuilding.kingdom.data == null`, immediately reassigns the building to the wild `"ruins"` kingdom *before* `kingdom.id` is read.
  - Result: No red error popup, no mid-frame zone abort, and *Diplomacy Overhaul* keeps its O(dirty chunks) building optimization active even on 20,000+ building maps alongside *Walls & Sieges*.

### `BUG-002` — Dead-Adventurer Cached Roster Crash (*Fantasy Realms*)
- **Symptom:** Background `NullReferenceException` in `Player.log`:
  `[Fantasy Realms]: guild services: System.NullReferenceException at MedievalFantasy.GuildServicesSystem.GuildOf(Actor) <- Patrol <- Serve <- Tick`, plus a latent twin crash in `HeistSystem`.
- **Root Cause:**
  1. `MedievalFantasy.AdventurerSystem.RosterOf(City)` returns a cached `List<Actor>` rebuilt on periodic world passes. When an adventurer dies in combat *between* passes, WorldBox clears `hero.data` (`hero.data == null`) while the `Actor` reference remains in the cached city roster until the next pass.
  2. Unlike `Bless`, `Potions`, `Mend`, and `Lessons` (which check `Mfe.IsAlive(hero)` first), `GuildServicesSystem.Patrol` evaluates `GuildOf(hero)` **before** `AdventureSystem.Idle(hero, false)`, dereferencing `pHero.data.get(...)` on the dead hero. Because `Serve(City)` wraps all guild services for a city in one `try/catch`, one dead hero in a city with a Hunter Guild aborts **all subsequent guild services** for that city on that tick (Merchant Counting House gold, Mage Guild wards/lessons, Magic Academy lessons, and Adventurer Guild bounties).
  3. Code audit also found the exact same unguarded `a.data.get(...)` before `AdventureSystem.Idle(a, false)` in `HeistSystem` (line 57).
- **Fix (`FantasyRealmsRosterPatch`):**
  - Attaches a Harmony `Postfix` to `MedievalFantasy.AdventurerSystem.RosterOf(City)` that prunes dead/disposed actors (`hero == null || hero.data == null || !hero.isAlive()`) in-place from the cached city roster list, protecting `Patrol`, `HeistSystem`, `QuestSystem`, `PartySystem`, and `CaravanSystem` simultaneously.
  - Adds defense-in-depth Harmony `Prefix` guards on `GuildServicesSystem.GuildOf(Actor)` and `AdventurerSystem.Level(Actor)` so disposed actors can never throw `NullReferenceException`.
