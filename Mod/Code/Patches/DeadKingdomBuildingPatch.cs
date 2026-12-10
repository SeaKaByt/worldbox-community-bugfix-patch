using System;
using System.Reflection;
using HarmonyLib;

namespace CommunityBugfixPatch.Patches
{
    /// <summary>
    /// BUG-001: Fixes NullReferenceException in ChunkObjectContainer.addBuilding(Building) when an
    /// orphan building still references a disposed Kingdom (kingdom == null || kingdom.data == null).
    ///
    /// Context &amp; Cross-Mod Interaction:
    /// - Walls &amp; Sieges (Rough_Sheriff42) attaches a Harmony Finalizer (ZonesGuardFinalizer) to
    ///   SimObjectsZones.checkBuildings that catches the crash after the fact and hands orphan buildings
    ///   over to the wild "ruins" kingdom.
    /// - Diplomacy Overhaul (Lapis0x0) attaches a Harmony Prefix (SimZones_CheckBuildings.Prefix) to
    ///   SimObjectsZones.checkBuildings for O(dirty chunks) indexing. When it calls
    ///   ChunkObjectContainer.addBuilding on an orphan building, it hits the NullReferenceException
    ///   first, triggers WorldBox's red error popup via Debug.LogError, and permanently disables its
    ///   sim_zones_buildings performance optimization for the rest of the session.
    ///
    /// Fix:
    /// - Lightweight Prefix on ChunkObjectContainer.addBuilding(Building): 2 pointer checks on the
    ///   fast path (zero allocations). Whenever a building has kingdom == null || kingdom.data == null,
    ///   immediately reassigns it to "ruins" before addBuilding dereferences kingdom.id.
    /// </summary>
    internal static class DeadKingdomBuildingPatch
    {
        private const int MaxDefaultLogs = 5;
        private static int _rescuedCount;

        public static bool Install(Harmony pHarmony)
        {
            MethodInfo target = AccessTools.Method(typeof(ChunkObjectContainer), nameof(ChunkObjectContainer.addBuilding), new[] { typeof(Building) });
            if (target == null)
            {
                Main.Warn("BUG-001: Could not locate ChunkObjectContainer.addBuilding(Building); skipping patch.");
                return false;
            }

            pHarmony.Patch(
                target,
                prefix: new HarmonyMethod(typeof(DeadKingdomBuildingPatch), nameof(AddBuildingPrefix)));

            Main.Info("BUG-001 installed: ChunkObjectContainer.addBuilding dead-kingdom building guard active.");
            return true;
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
                    Main.Info($"BUG-001 guard: reassigned orphan building '{assetId}' from disposed kingdom to 'ruins' (total rescued: {_rescuedCount}).");
                }
            }
            catch (Exception e)
            {
                if (_rescuedCount <= MaxDefaultLogs)
                {
                    Main.Warn($"BUG-001 guard encountered an unexpected error while reassigning building: {e.Message}");
                }
            }

            // Never let addBuilding proceed if kingdom or kingdom.data is still null (e.g. during world teardown).
            return pBuilding.kingdom != null && pBuilding.kingdom.data != null;
        }
    }
}
