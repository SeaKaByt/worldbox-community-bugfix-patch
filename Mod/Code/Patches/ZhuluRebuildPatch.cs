using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace CommunityBugfixPatch.Patches
{
    /// <summary>
    /// BUG-006: Fixes ArgumentException ("Invalid city revenue input") in ZhuluRebuild's
    /// CityRevenueSettlement.Calculate (TreasuryManager.CaptureCityRevenue), which aborts
    /// annual kingdom treasury settlement when any CityEntry field drifts outside strict
    /// validation bounds or contains a duplicate/invalid CityId.
    ///
    /// Fix:
    /// - Soft-detects ZhuluRebuild.Domain.CityRevenueSettlement at runtime.
    /// - Attaches a Harmony Prefix to CityRevenueSettlement.Calculate that sanitizes and clamps
    ///   every CityEntry in-place (deduplicating CityId, removing null/non-positive CityId entries,
    ///   guarding NaN/Infinity, clamping tax/governance/collection percentages and enum modes)
    ///   and logs which field triggered the sanitization so upstream authors can trace the root cause.
    /// </summary>
    internal static class ZhuluRebuildPatch
    {
        private const int MaxDefaultLogs = 5;
        private static int _sanitizedCount;

        private static FieldInfo _fCityId;
        private static FieldInfo _fCityName;
        private static FieldInfo _fCreatedTime;
        private static FieldInfo _fPopulation;
        private static FieldInfo _fOrdered;
        private static FieldInfo _fEffective;
        private static FieldInfo _fOfficePercent;
        private static FieldInfo _fPolicyPercent;
        private static FieldInfo _fCollectionPercent;
        private static FieldInfo _fGovernancePercent;
        private static FieldInfo _fPolicyLoyalty;
        private static FieldInfo _fAgeTaxPercent;
        private static FieldInfo _fEventTaxPercent;
        private static FieldInfo _fSteppeTaxPercent;
        private static FieldInfo _fCulturalTaxPercent;
        private static Type _modeEnumType;

        public static bool Install(Harmony pHarmony)
        {
            Type settlementType = FindType("ZhuluRebuild.Domain.CityRevenueSettlement");
            if (settlementType == null)
            {
                Main.Info("BUG-006: ZhuluRebuild not detected — skipping patch.");
                return false;
            }

            Type entryType = settlementType.GetNestedType("CityEntry", BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo calcMethod = AccessTools.Method(settlementType, "Calculate");
            if (entryType == null || calcMethod == null)
            {
                Main.Warn("BUG-006: ZhuluRebuild detected, but CityRevenueSettlement.Calculate/CityEntry not found; skipping patch.");
                return false;
            }

            _fCityId = AccessTools.Field(entryType, "CityId");
            _fCityName = AccessTools.Field(entryType, "CityName");
            _fCreatedTime = AccessTools.Field(entryType, "CreatedTime");
            _fPopulation = AccessTools.Field(entryType, "Population");
            _fOrdered = AccessTools.Field(entryType, "Ordered");
            _fEffective = AccessTools.Field(entryType, "Effective");
            _fOfficePercent = AccessTools.Field(entryType, "OfficePercent");
            _fPolicyPercent = AccessTools.Field(entryType, "PolicyPercent");
            _fCollectionPercent = AccessTools.Field(entryType, "CollectionPercent");
            _fGovernancePercent = AccessTools.Field(entryType, "GovernancePercent");
            _fPolicyLoyalty = AccessTools.Field(entryType, "PolicyLoyalty");
            _fAgeTaxPercent = AccessTools.Field(entryType, "AgeTaxPercent");
            _fEventTaxPercent = AccessTools.Field(entryType, "EventTaxPercent");
            _fSteppeTaxPercent = AccessTools.Field(entryType, "SteppeTaxPercent");
            _fCulturalTaxPercent = AccessTools.Field(entryType, "CulturalTaxPercent");
            _modeEnumType = _fOrdered?.FieldType;

            if (_fCityId == null || _fCollectionPercent == null || _fGovernancePercent == null || _fPolicyPercent == null)
            {
                Main.Warn("BUG-006: ZhuluRebuild CityEntry fields changed; skipping patch.");
                return false;
            }

            pHarmony.Patch(
                calcMethod,
                prefix: new HarmonyMethod(typeof(ZhuluRebuildPatch), nameof(CalculatePrefix)));

            Main.Info("BUG-006 installed: ZhuluRebuild CityRevenueSettlement.Calculate input sanitizer active.");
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
                    // Ignore dynamic/uninspectable assemblies
                }
            }
            return null;
        }

        private static void CalculatePrefix(
            ref int year,
            ref int population,
            ref double baseline,
            object entries,
            ref double currencyCollectionFactor,
            ref int currencyCollectionYear)
        {
            if (!PatchSettings.FixZhuluRebuild) return;

            try
            {
                if (year < 0) year = 0;
                if (population < 0) population = 0;
                if (double.IsNaN(baseline) || double.IsInfinity(baseline) || baseline < 0) baseline = 0d;

                if (double.IsNaN(currencyCollectionFactor) || double.IsInfinity(currencyCollectionFactor))
                    currencyCollectionFactor = 1d;
                else if (currencyCollectionFactor < 0.82d)
                    currencyCollectionFactor = 0.82d;
                else if (currencyCollectionFactor > 1d)
                    currencyCollectionFactor = 1d;

                if (currencyCollectionYear == -1)
                {
                    if (currencyCollectionFactor != 1d) currencyCollectionFactor = 1d;
                }
                else if (currencyCollectionYear < 0 || currencyCollectionYear != year - 1)
                {
                    currencyCollectionYear = -1;
                    currencyCollectionFactor = 1d;
                }

                if (!(entries is IList list)) return;

                var seenIds = new HashSet<long>();
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    object entry = list[i];
                    if (entry == null)
                    {
                        list.RemoveAt(i);
                        RecordSanitize("null entry removed");
                        continue;
                    }

                    long cityId = (long)_fCityId.GetValue(entry);
                    if (cityId <= 0 || !seenIds.Add(cityId))
                    {
                        list.RemoveAt(i);
                        RecordSanitize($"invalid/duplicate CityId={cityId} removed");
                        continue;
                    }

                    SanitizeEntry(entry, cityId);
                }
            }
            catch (Exception e)
            {
                if (_sanitizedCount <= MaxDefaultLogs)
                {
                    Main.Warn($"BUG-006 guard error: {e.Message}");
                }
            }
        }

        private static void SanitizeEntry(object pEntry, long pCityId)
        {
            string cityName = (_fCityName?.GetValue(pEntry) as string) ?? pCityId.ToString();

            if (_fPopulation != null)
            {
                int pop = (int)_fPopulation.GetValue(pEntry);
                if (pop < 0)
                {
                    _fPopulation.SetValue(pEntry, 0);
                    RecordSanitize($"city '{cityName}' Population={pop} -> 0");
                }
            }

            SanitizeFiniteDouble(pEntry, _fCreatedTime, "CreatedTime", cityName);
            SanitizeFiniteDouble(pEntry, _fOfficePercent, "OfficePercent", cityName);
            double policyPct = SanitizeFiniteDouble(pEntry, _fPolicyPercent, "PolicyPercent", cityName);

            ClampDouble(pEntry, _fAgeTaxPercent, 0d, 10d, "AgeTaxPercent", cityName);
            ClampDouble(pEntry, _fEventTaxPercent, -5d, 5d, "EventTaxPercent", cityName);
            ClampDouble(pEntry, _fSteppeTaxPercent, -10d, 0d, "SteppeTaxPercent", cityName);
            ClampDouble(pEntry, _fCulturalTaxPercent, -12d, 0d, "CulturalTaxPercent", cityName);
            double govPct = ClampDouble(pEntry, _fGovernancePercent, -40d, 0d, "GovernancePercent", cityName);

            double maxCollection = Math.Max(0d, policyPct - govPct);
            ClampDouble(pEntry, _fCollectionPercent, 0d, maxCollection, "CollectionPercent", cityName);

            if (_fPolicyLoyalty != null)
            {
                float loyalty = (float)_fPolicyLoyalty.GetValue(pEntry);
                if (float.IsNaN(loyalty) || float.IsInfinity(loyalty))
                {
                    _fPolicyLoyalty.SetValue(pEntry, 0f);
                    RecordSanitize($"city '{cityName}' PolicyLoyalty={loyalty} -> 0");
                }
            }

            ClampModeEnum(pEntry, _fOrdered, "Ordered", cityName);
            ClampModeEnum(pEntry, _fEffective, "Effective", cityName);
        }

        private static double SanitizeFiniteDouble(object pEntry, FieldInfo pField, string pName, string pCityName)
        {
            if (pField == null) return 0d;
            double v = (double)pField.GetValue(pEntry);
            if (double.IsNaN(v) || double.IsInfinity(v))
            {
                pField.SetValue(pEntry, 0d);
                RecordSanitize($"city '{pCityName}' {pName}={v} -> 0");
                return 0d;
            }
            return v;
        }

        private static double ClampDouble(object pEntry, FieldInfo pField, double pMin, double pMax, string pName, string pCityName)
        {
            if (pField == null) return pMin;
            double v = (double)pField.GetValue(pEntry);
            if (double.IsNaN(v) || double.IsInfinity(v))
            {
                double fallback = Math.Max(pMin, Math.Min(pMax, 0d));
                pField.SetValue(pEntry, fallback);
                RecordSanitize($"city '{pCityName}' {pName}={v} -> {fallback}");
                return fallback;
            }
            if (v < pMin || v > pMax)
            {
                double clamped = v < pMin ? pMin : pMax;
                pField.SetValue(pEntry, clamped);
                RecordSanitize($"city '{pCityName}' {pName}={v:0.####} clamped to [{pMin:0.##}, {pMax:0.##}] -> {clamped:0.####}");
                return clamped;
            }
            return v;
        }

        private static void ClampModeEnum(object pEntry, FieldInfo pField, string pName, string pCityName)
        {
            if (pField == null || _modeEnumType == null) return;
            int raw = Convert.ToInt32(pField.GetValue(pEntry));
            // CityGovernance.Mode: Standard = 0 .. Levy = 2
            if (raw < 0 || raw > 2)
            {
                int clamped = raw < 0 ? 0 : 2;
                pField.SetValue(pEntry, Enum.ToObject(_modeEnumType, clamped));
                RecordSanitize($"city '{pCityName}' {pName}={raw} -> {clamped}");
            }
        }

        private static void RecordSanitize(string pReason)
        {
            _sanitizedCount++;
            if (PatchSettings.VerboseLog || _sanitizedCount <= MaxDefaultLogs)
            {
                Main.Info($"BUG-006 guard: sanitized ZhuluRebuild CityRevenueSettlement input ({pReason}; total sanitized: {_sanitizedCount}).");
            }
        }
    }
}
