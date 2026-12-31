#if UNITY_EDITOR
using SpaceAndCrafts.Core;

namespace SpaceAndCrafts.DebugTools
{
    public static class OptionalPlaytimeLedgerProbe
    {
        public static bool Run(out string report)
        {
            var r = new WorldPlaytimeRecord();
            OptionalPlaytimeLedger.AddSeconds(r, "garden", 2f);
            OptionalPlaytimeLedger.AddSeconds(r, "garden", 3f);
            OptionalPlaytimeLedger.AddSeconds(r, "yard", 4f);
            OptionalPlaytimeLedger.Complete(r, "garden");
            OptionalPlaytimeLedger.Complete(r, "garden");
            OptionalPlaytimeLedger.AddSeconds(r, "garden", 9f);
            OptionalPlaytimeLedger.AddSeconds(r, " ", 1f);
            OptionalPlaytimeLedger.AddSeconds(r, "yard", float.NaN);
            OptionalPlaytimeLedger.AddSeconds(r, "yard", float.PositiveInfinity);
            OptionalPlaytimeLedger.AddSeconds(r, "yard", -1f);
            r.firstClearSeconds = 15f;
            var legacy = new WorldPlaytimeRecord { firstClearSeconds = 30f };
            OptionalPlaytimeLedger.AddSeconds(legacy, "yard", 2f);
            var clamp = new WorldPlaytimeRecord { firstClearSeconds = 2f, firstClearOptionalSeconds = 5f };
            var passed = r.optionalTimingVersion == 1 && r.optionalActivities.Count == 2
                && r.optionalActivities[0].seconds == 5f && r.optionalActivities[0].completed
                && r.optionalActivities[1].seconds == 4f && !r.optionalActivities[1].completed
                && r.firstClearOptionalSeconds == 9f && OptionalPlaytimeLedger.MainSeconds(r) == 6f
                && legacy.optionalTimingVersion == 0 && legacy.firstClearOptionalSeconds == 2f
                && OptionalPlaytimeLedger.MainSeconds(clamp) == 0f
                && OptionalPlaytimeLedger.MainSeconds(null) == 0f;
            report = passed ? "Optional ledger accumulation, switching, completion, legacy and clamp passed."
                : "Optional ledger assertion failed.";
            return passed;
        }
    }
}
#endif
