using System;
using System.Collections.Generic;
using System.Linq;
using AliceSoftCharacterCompletionTracker.Gallery;
using static AliceSoftCharacterCompletionTracker.Gallery.CharacterCompletion;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private readonly HashSet<Character> selectedGalleryCharacters = new HashSet<Character>();
        private Character gallerySelectionAnchor;
        private bool HasGalleryRange => selectedGalleryCharacters.Count > 1;

        private List<Character> GetGalleryTileOrder() => FlowLayoutPanelCharacterGallery.Controls.OfType<GalleryTilePanel>()
            .Select(tile => (Character)tile.Tag).ToList();

        private IEnumerable<Character> GalleryActionTargets(Character character)
        {
            if (HasGalleryRange) return GetGalleryTileOrder().Where(selectedGalleryCharacters.Contains);
            return character == null ? Enumerable.Empty<Character>() : new[] { character };
        }

        private void SelectGalleryRange(Character character)
        {
            var order = GetGalleryTileOrder();
            int anchor = order.IndexOf(gallerySelectionAnchor);
            int end = order.IndexOf(character);
            if (anchor < 0 || end < 0)
            {
                SelectCharacter(character);
                return;
            }

            selectedGalleryCharacters.Clear();
            selectedGalleryCharacters.UnionWith(order.GetRange(Math.Min(anchor, end), Math.Abs(anchor - end) + 1));
            ShowGallerySelection(character);
        }

        private void ReconcileGallerySelection()
        {
            if (!HasGalleryRange) return;
            var order = GetGalleryTileOrder();
            selectedGalleryCharacters.IntersectWith(order);
            if (selectedGalleryCharacters.Count == 0)
            {
                SelectCharacter(order.FirstOrDefault());
                return;
            }
            if (!selectedGalleryCharacters.Contains(gallerySelectionAnchor))
                gallerySelectionAnchor = order.First(selectedGalleryCharacters.Contains);
            ShowGallerySelection(selectedGalleryCharacters.Contains(selectedCharacter) ? selectedCharacter : gallerySelectionAnchor);
        }

        private List<(Character Character, List<CharacterRequirement> Steps)> CompletionTargets(Character character) =>
            GalleryActionTargets(character).Where(target => !target.StartsCompleted)
                .Select(target => (Character: target, Steps: GetCompletionScopeRequirements(target, completionScope)))
                .Where(target => completionScope == CompletionScope.All || target.Steps.Count > 0)
                .ToList();

        private bool CompletionTargetIsComplete((Character Character, List<CharacterRequirement> Steps) target) =>
            completionScope == CompletionScope.All ? target.Character.IsCompleted : CharacterRequirement.SectionComplete(target.Steps);
    }
}
