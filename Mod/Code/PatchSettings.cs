using NeoModLoader.api;

namespace CommunityBugfixPatch
{
    /// <summary>
    /// Direct typed access to NML ModConfig items (default_config.json + saved player overrides).
    /// Caching ModConfigItem references avoids dictionary lookups on hot simulation paths while
    /// still reflecting live switch toggles made in the in-game NML Mod Settings window.
    /// </summary>
    public static class PatchSettings
    {
        public const string GroupFixes = "cbpatch_fixes";
        public const string GroupDiagnostics = "cbpatch_diagnostics";

        public const string KeyDeadKingdomBuildings = "cbpatch_dead_kingdom_buildings";
        public const string KeyFantasyRealmsRoster = "cbpatch_fantasy_realms_roster";
        public const string KeyDiplomacyOverhaul = "cbpatch_diplomacy_overhaul";
        public const string KeyZhuluRebuild = "cbpatch_zhulu_rebuild";
        public const string KeyVerboseLog = "cbpatch_verbose_log";

        private static ModConfigItem _deadKingdomBuildings;
        private static ModConfigItem _fantasyRealmsRoster;
        private static ModConfigItem _diplomacyOverhaul;
        private static ModConfigItem _zhuluRebuild;
        private static ModConfigItem _verboseLog;

        public static bool FixDeadKingdomBuildings => _deadKingdomBuildings == null || _deadKingdomBuildings.BoolVal;
        public static bool FixFantasyRealmsRoster => _fantasyRealmsRoster == null || _fantasyRealmsRoster.BoolVal;
        public static bool FixDiplomacyOverhaul => _diplomacyOverhaul == null || _diplomacyOverhaul.BoolVal;
        public static bool FixZhuluRebuild => _zhuluRebuild == null || _zhuluRebuild.BoolVal;
        public static bool VerboseLog => _verboseLog != null && _verboseLog.BoolVal;

        public static void Init(ModConfig pConfig)
        {
            if (pConfig == null) return;
            _deadKingdomBuildings = TryGetItem(pConfig, GroupFixes, KeyDeadKingdomBuildings);
            _fantasyRealmsRoster = TryGetItem(pConfig, GroupFixes, KeyFantasyRealmsRoster);
            _diplomacyOverhaul = TryGetItem(pConfig, GroupFixes, KeyDiplomacyOverhaul);
            _zhuluRebuild = TryGetItem(pConfig, GroupFixes, KeyZhuluRebuild);
            _verboseLog = TryGetItem(pConfig, GroupDiagnostics, KeyVerboseLog);
        }

        private static ModConfigItem TryGetItem(ModConfig pConfig, string pGroup, string pId)
        {
            try
            {
                return pConfig[pGroup][pId];
            }
            catch
            {
                return null;
            }
        }
    }
}
