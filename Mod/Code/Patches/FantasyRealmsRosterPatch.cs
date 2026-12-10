using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CommunityBugfixPatch.Patches
{
    /// <summary>
    /// BUG-002: Fixes NullReferenceException in Fantasy Realms (algapriahmed7) when an adventurer
    /// dies between periodic AdventurerSystem roster passes.
    ///
    /// Context:
    /// - MedievalFantasy.AdventurerSystem.RosterOf(City) returns a cached List&lt;Actor&gt; rebuilt on
    ///   periodic passes. When a hero dies between passes, WorldBox clears hero.data (hero.data == null)
    ///   while the Actor instance still sits in the city's cached roster list.
    /// - GuildServicesSystem.Patrol(City, int, float) calls GuildOf(hero) BEFORE checking liveness,
    ///   dereferencing pHero.data and aborting all remaining guild services for that city on that tick.
    /// - HeistSystem also dereferences a.data before AdventureSystem.Idle(a, false) when scanning
    ///   AdventurerSystem.RosterOf(from).
    ///
    /// Fix:
    /// 1. Postfix on MedievalFantasy.AdventurerSystem.RosterOf(City): prunes dead/disposed actors
    ///    in-place from the returned city roster list, protecting Patrol, HeistSystem, and all callers.
    /// 2. Defense-in-depth Prefixes on GuildServicesSystem.GuildOf(Actor) and AdventurerSystem.Level(Actor)
    ///    so disposed actors never cause a NullReferenceException even if passed from another collection.
    /// </summary>
    internal static class FantasyRealmsRosterPatch
    {
        private const string FallbackGuildId = "adventurer";
        private const int MaxDefaultLogs = 5;
        private static int _prunedCount;

        public static bool Install(Harmony pHarmony)
        {
            Type adventurerSystemType = FindType("MedievalFantasy.AdventurerSystem");
            if (adventurerSystemType == null)
            {
                Main.Info("BUG-002: Fantasy Realms (MedievalFantasy) not detected — skipping patch.");
                return false;
            }

            int hooks = 0;

            MethodInfo rosterOf = AccessTools.Method(adventurerSystemType, "RosterOf", new[] { typeof(City) });
            if (rosterOf != null)
            {
                pHarmony.Patch(
                    rosterOf,
                    postfix: new HarmonyMethod(typeof(FantasyRealmsRosterPatch), nameof(RosterOfPostfix)));
                hooks++;
            }
            else
            {
                Main.Warn("BUG-002: MedievalFantasy.AdventurerSystem.RosterOf(City) not found.");
            }

            MethodInfo levelOf = AccessTools.Method(adventurerSystemType, "Level", new[] { typeof(Actor) });
            if (levelOf != null)
            {
                pHarmony.Patch(
                    levelOf,
                    prefix: new HarmonyMethod(typeof(FantasyRealmsRosterPatch), nameof(LevelPrefix)));
                hooks++;
            }

            Type guildServicesType = FindType("MedievalFantasy.GuildServicesSystem");
            if (guildServicesType != null)
            {
                MethodInfo guildOf = AccessTools.Method(guildServicesType, "GuildOf", new[] { typeof(Actor) });
                if (guildOf != null)
                {
                    pHarmony.Patch(
                        guildOf,
                        prefix: new HarmonyMethod(typeof(FantasyRealmsRosterPatch), nameof(GuildOfPrefix)));
                    hooks++;
                }
            }

            if (hooks == 0)
            {
                Main.Warn("BUG-002: Fantasy Realms detected, but target methods changed; no hooks applied.");
                return false;
            }

            Main.Info($"BUG-002 installed: Fantasy Realms dead-adventurer roster guards active ({hooks} hook(s)).");
            return true;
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
                    // Ignore dynamic/broken assemblies
                }
            }
            return null;
        }

        private static void RosterOfPostfix(IList<Actor> __result)
        {
            if (!PatchSettings.FixFantasyRealmsRoster) return;
            if (__result == null || __result.Count == 0 || __result.IsReadOnly) return;

            int removedNow = 0;
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                Actor hero = __result[i];
                if (hero == null || hero.data == null || !hero.isAlive())
                {
                    __result.RemoveAt(i);
                    removedNow++;
                }
            }

            if (removedNow > 0)
            {
                _prunedCount += removedNow;
                if (PatchSettings.VerboseLog || _prunedCount <= MaxDefaultLogs)
                {
                    Main.Info($"BUG-002 guard: pruned {removedNow} dead/disposed adventurer(s) from cached city roster (total pruned: {_prunedCount}).");
                }
            }
        }

        private static bool GuildOfPrefix(Actor pHero, ref string __result)
        {
            if (!PatchSettings.FixFantasyRealmsRoster) return true;
            if (pHero != null && pHero.data != null) return true;

            __result = FallbackGuildId;
            return false;
        }

        private static bool LevelPrefix(Actor pActor, ref int __result)
        {
            if (!PatchSettings.FixFantasyRealmsRoster) return true;
            if (pActor != null && pActor.data != null) return true;

            __result = 1;
            return false;
        }
    }
}
