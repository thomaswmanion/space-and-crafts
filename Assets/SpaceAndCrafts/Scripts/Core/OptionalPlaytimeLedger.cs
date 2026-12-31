using System.Collections.Generic;

namespace SpaceAndCrafts.Core
{
    /// <summary>Classifies observed first-clear time without reconstructing older sessions.</summary>
    public static class OptionalPlaytimeLedger
    {
        public static void AddSeconds(WorldPlaytimeRecord record, string id, float delta)
        {
            if (record == null || record.firstClearComplete || string.IsNullOrWhiteSpace(id)
                || float.IsNaN(delta) || float.IsInfinity(delta) || delta <= 0f) return;
            var entry = FindOrCreate(record, id);
            if (entry.completed) return;
            if (record.optionalTimingVersion == 0 && record.firstClearSeconds <= 0f)
                record.optionalTimingVersion = 1;
            entry.seconds += delta;
            record.firstClearOptionalSeconds += delta;
        }

        public static void Complete(WorldPlaytimeRecord record, string id)
        {
            if (record == null || record.firstClearComplete || string.IsNullOrWhiteSpace(id)) return;
            FindOrCreate(record, id).completed = true;
        }

        public static float MainSeconds(WorldPlaytimeRecord record)
        {
            if (record == null || float.IsNaN(record.firstClearSeconds)
                || float.IsInfinity(record.firstClearSeconds)) return 0f;
            var optional = record.firstClearOptionalSeconds;
            if (float.IsNaN(optional) || float.IsInfinity(optional)) optional = 0f;
            return System.Math.Max(0f, record.firstClearSeconds - System.Math.Max(0f, optional));
        }

        private static OptionalActivityPlaytime FindOrCreate(WorldPlaytimeRecord record, string id)
        {
            record.optionalActivities ??= new List<OptionalActivityPlaytime>();
            foreach (var entry in record.optionalActivities)
                if (entry != null && entry.activityId == id) return entry;
            var created = new OptionalActivityPlaytime { activityId = id };
            record.optionalActivities.Add(created);
            return created;
        }
    }
}
