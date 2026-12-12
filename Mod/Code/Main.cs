using System;
using HarmonyLib;
using NeoModLoader.api;

namespace CommunityBugfixPatch
{
    /// <summary>
    /// NeoModLoader entry point for Community Mod Bugfix &amp; Compat Patch.
    /// Applies surgical, non-intrusive Harmony runtime fixes for community mods
    /// when present, without redistributing upstream assets or altering game balance.
    /// </summary>
    public class Main : BasicMod<Main>
    {
        public const string HarmonyId = "seakabyt.worldbox.community_bugfix_patch";

        private Harmony _harmony;

        protected override void OnModLoad()
        {
            PatchSettings.Init(GetConfig());
            _harmony = new Harmony(HarmonyId);

            int applied = 0;
            int skipped = 0;

            if (TryInstall("BUG-001/003 (Orphan Dead-Kingdom Building Guard)", () => Patches.DeadKingdomBuildingPatch.Install(_harmony)))
                applied++;
            else
                skipped++;

            if (TryInstall("BUG-002 (Fantasy Realms Dead-Adventurer Roster Guard)", () => Patches.FantasyRealmsRosterPatch.Install(_harmony)))
                applied++;
            else
                skipped++;

            if (TryInstall("BUG-004/005 (Diplomacy Overhaul Dead-Clan & Bloc Plate Guard)", () => Patches.DiplomacyOverhaulPatch.Install(_harmony)))
                applied++;
            else
                skipped++;

            if (TryInstall("BUG-006 (ZhuluRebuild CityRevenueSettlement Input Guard)", () => Patches.ZhuluRebuildPatch.Install(_harmony)))
                applied++;
            else
                skipped++;

            LogInfo($"Loaded v{GetDeclaration().Version} — active patch modules: {applied}, skipped (target mod not active): {skipped}.");
        }

        private static bool TryInstall(string pModuleName, Func<bool> pInstaller)
        {
            try
            {
                return pInstaller();
            }
            catch (Exception e)
            {
                LogWarning($"Failed to install {pModuleName} (skipping safely): {e}");
                return false;
            }
        }

        internal static void Info(string pMessage) => LogInfo(pMessage);
        internal static void Warn(string pMessage) => LogWarning(pMessage);
    }
}
