using System;
using System.Collections.Generic;
using System.Linq;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal static class GallerySorting
    {
        internal static List<Character> Order(IEnumerable<Character> characters, bool alphabetical, bool smartSortingEnabled,
            Func<string, bool> isFavorite, Func<string, bool> isSentToBottom, ProgressOverlayScope overlayScope)
        {
            var ordered = characters.OrderBy(character => isFavorite(character.Name) ? 0 : 1)
                .ThenBy(character => GetPriority(character, isSentToBottom, smartSortingEnabled, overlayScope));

            // LINQ's stable sort uses the database order when all sort keys are equal.
            if (alphabetical)
                ordered = ordered.ThenBy(character => character.Name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase);

            return ordered.ToList();
        }

        private static int GetPriority(Character character, Func<string, bool> isSentToBottom, bool smartSortingEnabled,
            ProgressOverlayScope overlayScope)
        {
            if (isSentToBottom(character.Name)) return 2;
            if (!smartSortingEnabled) return 1;
            if (character.IsCompleted) return 2;
            return CharacterCompletion.IsHighlightedInGallery(character, overlayScope) ? 0 : 1;
        }
    }
}
