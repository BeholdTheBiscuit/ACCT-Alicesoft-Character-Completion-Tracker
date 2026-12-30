using System;
using System.Collections.Generic;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    internal static class ChecklistIdValidation
    {
        internal static IEnumerable<(string Path, string Message)> Check(IEnumerable<object> characters, Func<string, string> translate)
        {
            var ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int index = -1;
            foreach (var entry in characters)
            {
                index++;
                if (!(entry is Dictionary<string, object> character)) continue;
                foreach (string field in new[] { "CaptureRequirements", "Requirements", "CGList" })
                {
                    if (!TryGetJsonProperty(character, field, out object raw) || !(raw is System.Collections.IList steps)) continue;
                    for (int i = 0; i < steps.Count; i++)
                    {
                        if (!(steps[i] is Dictionary<string, object> step) ||
                            !TryGetJsonProperty(step, "Id", out object value) || value == null) continue;
                        string path = $"[{index}].{field}[{i}].Id";
                        if (!(value is string id) || string.IsNullOrWhiteSpace(id))
                            yield return (path, translate("A checklist step ID must be nonempty text."));
                        else if (ids.TryGetValue(id, out string first))
                            yield return (path, string.Format(translate("Duplicate checklist step ID “{0}” (first used at {1})."), id, first));
                        else
                            ids.Add(id, path);
                    }
                }
            }
        }

        private static bool TryGetJsonProperty(Dictionary<string, object> record, string name, out object value)
        {
            if (record.TryGetValue(name, out value)) return true;
            foreach (var pair in record)
            {
                if (!string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase)) continue;
                value = pair.Value;
                return true;
            }
            return false;
        }
    }
}
