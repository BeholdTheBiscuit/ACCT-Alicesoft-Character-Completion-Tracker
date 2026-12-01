using System;
using System.Collections.Generic;
using System.Linq;
using static AliceSoftCharacterCompletionTracker.Gallery.CharacterCompletion;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal sealed class GalleryFilters
    {
        internal HashSet<string> SelectedAffiliations { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal HashSet<string> SelectedRoutes { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal Dictionary<string, HashSet<string>> MetadataSelections { get; } =
            new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        internal string AffiliationFieldKey { get; set; }
        internal bool IncludeAllTags { get; set; }
        internal bool ExcludeAllTags { get; set; }
        internal AdvancedCompletionState? QuickCompletionStatus { get; set; }
        internal CompletionScope QuickCompletionScope { get; set; }
        internal Dictionary<CompletionScope, AdvancedCompletionState> AdvancedCompletionConditions { get; } =
            new Dictionary<CompletionScope, AdvancedCompletionState>();
        internal bool MatchAnyAdvancedCondition { get; set; }
        internal bool HasAdvancedCompletionConditions => AdvancedCompletionConditions.Count != 0;

        internal IEnumerable<Character> Apply(IEnumerable<Character> characters, string searchText, int availableRouteCount,
            Func<string, bool> isFavorite, bool useAffiliationFilter)
        {
            foreach (var character in characters)
            {
                if (!IsAvailableOnSelectedRoute(character, availableRouteCount)) continue;

                // Favorites bypass the other filters, but still respect the selected routes.
                if (isFavorite(character.Name) || MatchesFilters(character, searchText, useAffiliationFilter))
                    yield return character;
            }
        }

        private bool MatchesFilters(Character character, string searchText, bool useAffiliationFilter)
        {
            if (HasAdvancedCompletionConditions)
            {
                if (!MatchesAdvancedCompletionFilters(character)) return false;
            }
            else if (QuickCompletionStatus.HasValue && !MatchesQuickCompletionFilter(character))
                return false;

            if (useAffiliationFilter && SelectedAffiliations.Count > 0 && !GetCharacterAffiliations(character).Any(SelectedAffiliations.Contains))
                return false;

            if (!string.IsNullOrEmpty(searchText) && character.Name.IndexOf(searchText, StringComparison.OrdinalIgnoreCase) < 0)
                return false;

            return MetadataSelections.Count == 0 || MatchesMetadataFilters(character);
        }

        private bool MatchesMetadataFilters(Character character)
        {
            int included = 0, excluded = 0, matchedIncluded = 0, matchedExcluded = 0;
            foreach (var field in MetadataSelections)
            {
                int includeCount = field.Value.Count(tag => tag.StartsWith("+", StringComparison.Ordinal));
                included += includeCount;
                excluded += field.Value.Count - includeCount;
                foreach (string value in GetMetadataTagValues(character, field.Key))
                {
                    if (field.Value.Contains("+" + value)) matchedIncluded++;
                    if (field.Value.Contains("!" + value)) matchedExcluded++;
                }
            }
            bool passesInclusion = included == 0 ||
                (IncludeAllTags ? matchedIncluded == included : matchedIncluded > 0);
            bool passesExclusion = excluded == 0 ||
                (ExcludeAllTags ? matchedExcluded < excluded : matchedExcluded == 0);
            return passesInclusion && passesExclusion;
        }

        internal static IEnumerable<string> GetMetadataTagValues(Character character, string field)
        {
            var groupKeys = new HashSet<string>(character.MetadataFields.Where(definition =>
                definition.IncludeInFilters &&
                (string.IsNullOrEmpty(definition.FilterGroup) ? definition.Key : definition.FilterGroup) == field)
                .Select(definition => definition.Key));
            return character.Metadata.Where(entry => groupKeys.Contains(entry.Key))
                .SelectMany(entry => entry.Values).Select(value => value.Text)
                .Where(text => !string.IsNullOrWhiteSpace(text)).Distinct(StringComparer.OrdinalIgnoreCase);
        }

        internal IEnumerable<string> GetCharacterAffiliations(Character character)
        {
            if (AffiliationFieldKey == null || AffiliationFieldKey == "area")
            {
                var area = character.Metadata.FirstOrDefault(entry => entry.Key == "area");
                return new[] { area == null ? "General" : GetAreaGroup(string.Join(", ", area.Values.Select(value => value.Text))) };
            }

            return character.Metadata.Where(entry => entry.Key == AffiliationFieldKey)
                .SelectMany(entry => entry.Values)
                .Select(value => value.Text.Trim())
                .Where(value => value.Length > 0)
                .DefaultIfEmpty("General");
        }

        private bool IsAvailableOnSelectedRoute(Character character, int availableRouteCount)
        {
            if (SelectedRoutes.Count == 0 || SelectedRoutes.Count >= availableRouteCount ||
                character?.AvailableRoutes == null || character.AvailableRoutes.Count == 0)
                return true;
            return character.AvailableRoutes.Any(SelectedRoutes.Contains);
        }

        private static string GetAreaGroup(string area)
        {
            if (string.IsNullOrWhiteSpace(area))
                return string.Empty;

            // A slash separates an Independent Forces subregion from its top-level affiliation.
            int separatorIndex = area.IndexOf('/');
            return (separatorIndex >= 0 ? area.Substring(0, separatorIndex) : area).Trim();
        }

        private bool MatchesQuickCompletionFilter(Character character)
        {
            return GetAdvancedCompletionState(character, QuickCompletionScope) == QuickCompletionStatus;
        }

        private bool MatchesAdvancedCompletionFilters(Character character)
        {
            foreach (var condition in AdvancedCompletionConditions)
            {
                bool matches = (condition.Value & GetAdvancedMatchStates(character, condition.Key)) != 0;
                if (matches == MatchAnyAdvancedCondition) return matches;
            }
            return !MatchAnyAdvancedCondition;
        }

        private static AdvancedCompletionState GetAdvancedMatchStates(Character character, CompletionScope scope)
        {
            var state = GetAdvancedCompletionState(character, scope);
            if (scope == CompletionScope.All && !character.StartsRecruited && GetAllCheckableRequirements(character).Count == 0)
                state |= AdvancedCompletionState.NotApplicable;
            return state;
        }

        internal static bool HasNotApplicableCompletionState(IEnumerable<Character> characters, CompletionScope scope)
        {
            return characters.Any(character => (GetAdvancedMatchStates(character, scope) & AdvancedCompletionState.NotApplicable) != 0);
        }

        private static readonly AdvancedCompletionState[] SectionStates =
        {
            AdvancedCompletionState.NotStarted, AdvancedCompletionState.InProgress,
            AdvancedCompletionState.Completed, AdvancedCompletionState.NotApplicable
        };

        internal bool CanMatchAllAdvancedConditions(IEnumerable<Character> forcedCompletions,
            CompletionScope addedScope = CompletionScope.All, AdvancedCompletionState addedState = 0)
        {
            const AdvancedCompletionState allStates = AdvancedCompletionState.NotStarted | AdvancedCompletionState.InProgress |
                AdvancedCompletionState.Completed | AdvancedCompletionState.NotApplicable;
            AdvancedCompletionState Allowed(CompletionScope scope)
            {
                AdvancedCompletionConditions.TryGetValue(scope, out var states);
                if (scope == addedScope) states |= addedState;
                return states == 0 ? allStates : states;
            }

            var overall = Allowed(CompletionScope.All);
            var recruitment = Allowed(CompletionScope.Recruitment);
            var clear = Allowed(CompletionScope.CharacterClear);
            var cg = Allowed(CompletionScope.CG);
            foreach (var r in SectionStates.Where(state => (recruitment & state) != 0))
                foreach (var cl in SectionStates.Where(state => (clear & state) != 0))
                    foreach (var c in SectionStates.Where(state => (cg & state) != 0))
                        if ((overall & PossibleOverallStates(r, cl, c)) != 0) return true;

            // A profile can explicitly force overall completion independently of its checklists.
            return (overall & AdvancedCompletionState.Completed) != 0 && forcedCompletions.Any(character =>
                (recruitment & GetAdvancedMatchStates(character, CompletionScope.Recruitment)) != 0 &&
                (clear & GetAdvancedMatchStates(character, CompletionScope.CharacterClear)) != 0 &&
                (cg & GetAdvancedMatchStates(character, CompletionScope.CG)) != 0);
        }

        private static AdvancedCompletionState PossibleOverallStates(AdvancedCompletionState recruitment,
            AdvancedCompletionState clear, AdvancedCompletionState cg)
        {
            var applicable = (recruitment | clear | cg) & ~AdvancedCompletionState.NotApplicable;
            if (applicable == 0)
                return AdvancedCompletionState.NotApplicable | AdvancedCompletionState.NotStarted | AdvancedCompletionState.Completed;
            if (applicable == AdvancedCompletionState.Completed) return AdvancedCompletionState.Completed;

            bool hasChecklistProgress = (applicable & AdvancedCompletionState.InProgress) != 0 ||
                clear == AdvancedCompletionState.Completed || cg == AdvancedCompletionState.Completed;
            if (hasChecklistProgress) return AdvancedCompletionState.InProgress;

            // Completed recruitment can be automatic (at the start) or earned by ticking a step.
            return recruitment == AdvancedCompletionState.Completed
                ? AdvancedCompletionState.NotStarted | AdvancedCompletionState.InProgress
                : AdvancedCompletionState.NotStarted;
        }
    }
}
