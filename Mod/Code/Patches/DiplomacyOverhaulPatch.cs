using System;
using System.Reflection;
using HarmonyLib;

namespace CommunityBugfixPatch.Patches
{
    /// <summary>
    /// BUG-004 &amp; BUG-005: Fixes NullReferenceExceptions in Diplomacy Overhaul (Lapis0x0) when
    /// clans or kingdoms are destroyed while cached branch/bloc structures still reference them.
    ///
    /// - BUG-004 (Branches.Dirty): In Branches.Run(), Seed(created) runs BEFORE Expire(). When a
    ///   newly split branch copies memories with peer branches in the same kingdom, _byId can still
    ///   contain a branch whose clan already died (clan.data == null). Branches.Dirty(pBranch, true)
    ///   then accesses pBranch.clan.id (CoreSystemObject.getID() -> data.id) and throws
    ///   NullReferenceException, aborting parliament branch settlement.
    /// - BUG-005 (BlocMapView.PlateName): While the Bloc map layer is open, if a bloc's kingdom
    ///   is destroyed between refreshes (pEntry.kingdom == null || pEntry.kingdom.data == null),
    ///   PlateName dereferences pEntry.kingdom.data.name and throws NullReferenceException.
    /// </summary>
    internal static class DiplomacyOverhaulPatch
    {
        private const int MaxDefaultLogs = 5;
        private static int _branchGuards;
        private static int _plateGuards;

        private static FieldInfo _branchClanField;
        private static FieldInfo _entryKingdomField;
        private static FieldInfo _entryBlocField;
        private static MethodInfo _blocsNameMethod;

        public static bool Install(Harmony pHarmony)
        {
            Type branchesType = FindType("DiplomacyOverhaul.Branches");
            Type blocMapViewType = FindType("DiplomacyOverhaul.BlocMapView");

            if (branchesType == null && blocMapViewType == null)
            {
                Main.Info("BUG-004/005: Diplomacy Overhaul not detected — skipping patch.");
                return false;
            }

            int hooks = 0;

            if (branchesType != null)
            {
                Type branchType = FindType("DiplomacyOverhaul.Branch");
                if (branchType != null)
                {
                    _branchClanField = AccessTools.Field(branchType, "clan");
                }

                MethodInfo dirtyMethod = AccessTools.Method(branchesType, "Dirty");
                if (dirtyMethod != null && _branchClanField != null)
                {
                    pHarmony.Patch(
                        dirtyMethod,
                        prefix: new HarmonyMethod(typeof(DiplomacyOverhaulPatch), nameof(BranchesDirtyPrefix)));
                    hooks++;
                    Main.Info("BUG-004 installed: DiplomacyOverhaul.Branches.Dirty dead-clan guard active.");
                }
                else
                {
                    Main.Warn("BUG-004: Could not locate DiplomacyOverhaul.Branches.Dirty or Branch.clan; skipping hook.");
                }
            }

            if (blocMapViewType != null)
            {
                Type entryType = blocMapViewType.GetNestedType("Entry", BindingFlags.Public | BindingFlags.NonPublic);
                if (entryType != null)
                {
                    _entryKingdomField = AccessTools.Field(entryType, "kingdom");
                    _entryBlocField = AccessTools.Field(entryType, "bloc");
                }

                Type blocsType = FindType("DiplomacyOverhaul.Blocs");
                if (blocsType != null)
                {
                    _blocsNameMethod = AccessTools.Method(blocsType, "Name");
                }

                MethodInfo plateNameMethod = AccessTools.Method(blocMapViewType, "PlateName");
                if (plateNameMethod != null && _entryKingdomField != null)
                {
                    pHarmony.Patch(
                        plateNameMethod,
                        prefix: new HarmonyMethod(typeof(DiplomacyOverhaulPatch), nameof(BlocPlateNamePrefix)));
                    hooks++;
                    Main.Info("BUG-005 installed: DiplomacyOverhaul.BlocMapView.PlateName null-kingdom guard active.");
                }
                else
                {
                    Main.Warn("BUG-005: Could not locate DiplomacyOverhaul.BlocMapView.PlateName or Entry.kingdom; skipping hook.");
                }
            }

            return hooks > 0;
        }

        private static Type FindType(string pFullName)
        {
            Type found = AccessTools.TypeByName(pFullName);
            if (found != null) return found;

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    found = asm.GetType(pFullName, false);
                    if (found != null) return found;
                }
                catch
                {
                    // Ignore dynamic/uninspectable assemblies
                }
            }
            return null;
        }

        private static bool BranchesDirtyPrefix(object pBranch)
        {
            if (!PatchSettings.FixDiplomacyOverhaul) return true;
            if (pBranch == null || _branchClanField == null) return false;

            try
            {
                Clan clan = _branchClanField.GetValue(pBranch) as Clan;
                if (clan != null && clan.data != null && clan.isAlive())
                {
                    return true;
                }

                _branchGuards++;
                if (PatchSettings.VerboseLog || _branchGuards <= MaxDefaultLogs)
                {
                    Main.Info($"BUG-004 guard: skipped Branches.Dirty on dead/disposed clan branch (total skipped: {_branchGuards}).");
                }
                return false;
            }
            catch (Exception e)
            {
                if (_branchGuards <= MaxDefaultLogs)
                {
                    Main.Warn($"BUG-004 guard error: {e.Message}");
                }
                return true;
            }
        }

        private static bool BlocPlateNamePrefix(object pEntry, ref string __result)
        {
            if (!PatchSettings.FixDiplomacyOverhaul) return true;
            if (pEntry == null)
            {
                __result = string.Empty;
                return false;
            }

            try
            {
                Kingdom kingdom = _entryKingdomField?.GetValue(pEntry) as Kingdom;
                if (kingdom != null && kingdom.data != null && kingdom.data.name != null)
                {
                    return true;
                }

                string fallback = string.Empty;
                if (_entryBlocField != null && _blocsNameMethod != null)
                {
                    object bloc = _entryBlocField.GetValue(pEntry);
                    if (bloc != null)
                    {
                        fallback = (_blocsNameMethod.Invoke(null, new[] { bloc }) as string) ?? string.Empty;
                    }
                }

                __result = fallback;
                _plateGuards++;
                if (PatchSettings.VerboseLog || _plateGuards <= MaxDefaultLogs)
                {
                    Main.Info($"BUG-005 guard: prevented BlocMapView.PlateName crash for disposed kingdom (total guarded: {_plateGuards}).");
                }
                return false;
            }
            catch (Exception e)
            {
                if (_plateGuards <= MaxDefaultLogs)
                {
                    Main.Warn($"BUG-005 guard error: {e.Message}");
                }
                __result = string.Empty;
                return false;
            }
        }
    }
}
