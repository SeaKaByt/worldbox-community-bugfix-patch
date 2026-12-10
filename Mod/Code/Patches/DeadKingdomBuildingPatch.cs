using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CommunityBugfixPatch.Patches
{
    /// <summary>
    /// BUG-001 &amp; BUG-003: Fixes NullReferenceExceptions caused by orphan buildings whose
    /// kingdom reference is null or points to a disposed Kingdom (kingdom.data == null).
    ///
    /// - BUG-001: ChunkObjectContainer.addBuilding(Building) dereferences pBuilding.kingdom.id
    ///   (kingdom.data.id), causing Diplomacy Overhaul's SimZones_CheckBuildings.Prefix to pop up
    ///   a red error dialog and permanently disable sim_zones_buildings before Walls &amp; Sieges's
    ///   ZonesGuardFinalizer can rescue the building.
    /// - BUG-003: WildKingdomsManager.updateDirtyBuildings() iterates all live buildings and
    ///   directly reads b.kingdom.wild without checking b.kingdom != null. When an orphan building
    ///   has b.kingdom == null before dirty-chunk checks run, Diplomacy Overhaul's WildBuildings.Ensure()
    ///   catches the NullReferenceException, shows a red error popup, and permanently disables
    ///   wild_buildings_lazy optimization.
    ///
    /// Fix:
    /// 1. Lightweight Prefix on ChunkObjectContainer.addBuilding(Building): 2 pointer checks on the
    ///    fast path (zero allocations); rescues orphan buildings to "ruins" before kingdom.id is read.
    /// 2. Safe Prefix replacement on WildKingdomsManager.updateDirtyBuildings(): rescues any live
    ///    building with kingdom == null || kingdom.data == null to "ruins" before checking kingdom.wild.
    /// </summary>
    internal static class DeadKingdomBuildingPatch
    {
        private const int MaxDefaultLogs = 5;
        private static int _rescuedCount;

        public static bool Install(Harmony pHarmony)
        {
            int hooks = 0;

            MethodInfo addBuilding = AccessTools.Method(
                typeof(ChunkObjectContainer),
                nameof(ChunkObjectContainer.addBuilding),
                new[] { typeof(Building) });

            if (addBuilding != null)
            {
                pHarmony.Patch(
                    addBuilding,
                    prefix: new HarmonyMethod(typeof(DeadKingdomBuildingPatch), nameof(AddBuildingPrefix)));
                hooks++;
                Main.Info("BUG-001 installed: ChunkObjectContainer.addBuilding dead-kingdom building guard active.");
            }
            else
            {
                Main.Warn("BUG-001: Could not locate ChunkObjectContainer.addBuilding(Building); skipping hook.");
            }

            MethodInfo updateDirtyWild = AccessTools.Method(
                typeof(WildKingdomsManager),
                "updateDirtyBuildings");

            if (updateDirtyWild != null)
            {
                pHarmony.Patch(
                    updateDirtyWild,
                    prefix: new HarmonyMethod(typeof(DeadKingdomBuildingPatch), nameof(UpdateDirtyWildBuildingsPrefix)));
                hooks++;
                Main.Info("BUG-003 installed: WildKingdomsManager.updateDirtyBuildings null-kingdom guard active.");
            }
            else
            {
                Main.Warn("BUG-003: Could not locate WildKingdomsManager.updateDirtyBuildings(); skipping hook.");
            }

            return hooks > 0;
        }

        private static void TryRescueToRuins(Building pBuilding, string pSourceTag)
        {
            try
            {
                Kingdom ruins = World.world?.kingdoms_wild?.get("ruins");
                if (ruins != null && ruins.data != null)
                {
                    try
                    {
                        pBuilding.setKingdom(ruins);
                    }
                    catch
                    {
                        pBuilding.kingdom = ruins;
                    }
                }

                _rescuedCount++;
                if (PatchSettings.VerboseLog || _rescuedCount <= MaxDefaultLogs)
                {
                    string assetId = pBuilding.asset != null ? pBuilding.asset.id : "unknown";
                    Main.Info($"{pSourceTag} guard: reassigned orphan building '{assetId}' (null/disposed kingdom) to 'ruins' (total rescued: {_rescuedCount}).");
                }
            }
            catch (Exception e)
            {
                if (_rescuedCount <= MaxDefaultLogs)
                {
                    Main.Warn($"{pSourceTag} guard encountered an unexpected error while reassigning building: {e.Message}");
                }
            }
        }

        private static bool AddBuildingPrefix(Building pBuilding)
        {
            if (!PatchSettings.FixDeadKingdomBuildings) return true;
            if (pBuilding == null) return false;

            Kingdom currentKingdom = pBuilding.kingdom;
            if (currentKingdom != null && currentKingdom.data != null)
            {
                return true;
            }

            TryRescueToRuins(pBuilding, "BUG-001");

            // Never let addBuilding proceed if kingdom or kingdom.data is still null (e.g. during world teardown).
            return pBuilding.kingdom != null && pBuilding.kingdom.data != null;
        }

        private static bool UpdateDirtyWildBuildingsPrefix(WildKingdomsManager __instance)
        {
            if (!PatchSettings.FixDeadKingdomBuildings) return true;
            if (__instance == null || World.world == null || World.world.buildings == null) return true;

            __instance.clearAllBuildingLists();

            List<Building> buildings = World.world.buildings.getSimpleList();
            for (int i = 0; i < buildings.Count; i++)
            {
                Building building = buildings[i];
                if (building == null || !building.isAlive()) continue;

                Kingdom kingdom = building.kingdom;
                if (kingdom == null || kingdom.data == null)
                {
                    TryRescueToRuins(building, "BUG-003");
                    kingdom = building.kingdom;
                }

                if (kingdom != null && kingdom.wild)
                {
                    kingdom.listBuilding(building);
                }
            }

            return false;
        }
    }
}
