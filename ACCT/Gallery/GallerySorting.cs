using System;
using System.Collections.Generic;
using System.Linq;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal static class GallerySorting
    {
        internal static List<Character> Order(IEnumerable<Character> characters, bool alphabetical, bool smartSortingEnabled,
            Func<string, bool> isFavorite, Func<string, bool> isSentToBottom, ProgressOverlayScope overlayScope,
            IReadOnlyDictionary<CompletionScope, AdvancedCompletionState> automaticBottomConditions)
        {
            var ordered = characters.OrderBy(character => isFavorite(character.Name) ? 0 : 1)
                .ThenBy(character => GetPriority(character, isSentToBottom, smartSortingEnabled, overlayScope, automaticBottomConditions));

            // LINQ's stable sort uses the database order when all sort keys are equal.
            if (alphabetical)
                ordered = ordered.ThenBy(character => character.Name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase);

            return ordered.ToList();
        }

        internal static bool MatchesAutomaticBottomRule(Character character,
            IReadOnlyDictionary<CompletionScope, AdvancedCompletionState> conditions) =>
            conditions.Any(condition =>
                (CharacterCompletion.GetAdvancedCompletionState(character, condition.Key) & condition.Value) != 0);

        private static int GetPriority(Character character, Func<string, bool> isSentToBottom, bool smartSortingEnabled,
            ProgressOverlayScope overlayScope, IReadOnlyDictionary<CompletionScope, AdvancedCompletionState> automaticBottomConditions)
        {
            // A rule adds a band above the existing bottom group, keeping completed
            // and manually moved characters at the end in their original order.
            if (isSentToBottom(character.Name) || character.IsCompleted) return 3;
            if (MatchesAutomaticBottomRule(character, automaticBottomConditions)) return 2;
            if (!smartSortingEnabled) return 1;
            return CharacterCompletion.IsHighlightedInGallery(character, overlayScope) ? 0 : 1;
        }
    }
}
