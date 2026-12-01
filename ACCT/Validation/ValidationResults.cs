using System;
using System.Collections.Generic;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    // Keep separate budgets until source locations have been attached to the diagnostics.
    internal sealed class ValidationResults : List<string>
    {
        public const int MaximumDiagnostics = 100;
        private readonly Func<string, string> translate;
        private int errorCount;
        private int warningCount;

        public ValidationResults(Func<string, string> translate) { this.translate = translate; }
        public bool HasErrors => errorCount > 0;
        public int SuppressedCount { get; private set; }
        public bool HasReachedErrorLimit { get; private set; }
        public bool SkipAssetWarnings => SuppressedCount > 0 && warningCount + errorCount >= MaximumDiagnostics;

        public new void Add(string result)
        {
            if (result.StartsWith("ERROR:", StringComparison.Ordinal))
            {
                if (errorCount >= MaximumDiagnostics)
                {
                    HasReachedErrorLimit = true;
                    SuppressedCount++;
                    return;
                }
                errorCount++;
            }
            else if (result.StartsWith("WARNING:", StringComparison.Ordinal))
            {
                if (warningCount >= MaximumDiagnostics)
                {
                    SuppressedCount++;
                    return;
                }
                warningCount++;
            }
            base.Add(result);
        }

        public void ApplyDisplayLimit()
        {
            // Retain errors first. Discard the newest warnings only after all files have been checked.
            for (int i = Count - 1; i >= 0 && errorCount + warningCount > MaximumDiagnostics; i--)
            {
                if (!this[i].StartsWith("WARNING:", StringComparison.Ordinal)) continue;
                RemoveAt(i);
                warningCount--;
                SuppressedCount++;
            }
            if (SuppressedCount > 0)
                base.Add("INFO: " + translate("Further error and warning details were omitted after 100. Fix the listed issues and run validation again."));
        }
    }
}
