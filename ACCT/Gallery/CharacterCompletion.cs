using System;
using System.Collections.Generic;
using System.Linq;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal enum CompletionScope { All, Recruitment, CharacterClear, CG }

    [Flags]
    internal enum AdvancedCompletionState
    {
        NotStarted = 1,
        InProgress = 2,
        Completed = 4,
        NotApplicable = 8
    }

    [Flags]
    internal enum ProgressOverlayScope
    {
        All = 0,
        Recruitment = 1,
        CharacterClear = 2,
        CG = 4,
        RecruitmentAndCharacterClear = Recruitment | CharacterClear,
        RecruitmentAndCG = Recruitment | CG,
        CharacterClearAndCG = CharacterClear | CG
    }

    internal static class CharacterCompletion
    {
        internal static List<CharacterRequirement> GetAllCheckableRequirements(Character character)
        {
            if (character == null) return new List<CharacterRequirement>();

            return (character.CaptureRequirements ?? new List<CharacterRequirement>())
                .Where(requirement => !character.StartsRecruited && requirement != null && requirement.IsCheckable)
                .Concat(GetCharacterClearRequirements(character))
                .Concat((character.CGRequirements ?? new List<CharacterRequirement>())
                    .Where(requirement => requirement != null && requirement.IsCheckable))
                .Distinct()
                .ToList();
        }

        internal static bool HasAnyCompletedRequirement(Character character)
        {
            return GetAllCheckableRequirements(character).Any(requirement => requirement.IsDone);
        }

        internal static CompletionVisualState GetGalleryCompletionVisualState(Character character)
        {
            if (character.IsCompleted) return CompletionVisualState.Completed;
            return HasAnyCompletedRequirement(character)
                ? CompletionVisualState.InProgress
                : CompletionVisualState.NotStarted;
        }

        internal static List<CharacterRequirement> GetProfileLinkRequirements(Character character, ProfileLinkScope scope) =>
            GetCompletionScopeRequirements(character, scope == ProfileLinkScope.Cg ? CompletionScope.CG :
                scope == ProfileLinkScope.CharacterClear ? CompletionScope.CharacterClear : CompletionScope.Recruitment);

        internal static List<CharacterRequirement> GetCompletionScopeRequirements(Character character, CompletionScope scope)
        {
            switch (scope)
            {
                case CompletionScope.Recruitment:
                    return (character.CaptureRequirements ?? new List<CharacterRequirement>())
                        .Where(requirement => !character.StartsRecruited && requirement != null && requirement.IsCheckable).ToList();
                case CompletionScope.CharacterClear:
                    return GetCharacterClearRequirements(character);
                case CompletionScope.CG:
                    return (character.CGRequirements ?? new List<CharacterRequirement>())
                        .Where(requirement => requirement != null && requirement.IsCheckable).ToList();
                default:
                    return GetAllCheckableRequirements(character);
            }
        }

        internal static List<CharacterRequirement> GetCharacterClearRequirements(Character character)
        {
            // "none" is the JSON marker for a character with no clear checklist.
            return (character.Requirements ?? new List<CharacterRequirement>())
                .Where(requirement => requirement != null && requirement.IsCheckable &&
                    !string.Equals((requirement.Description ?? string.Empty).Trim(), "none", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        internal static AdvancedCompletionState GetAdvancedCompletionState(Character character, CompletionScope scope)
        {
            // The overall filter follows the gallery. For a character who starts recruited
            // and has other objectives, only a checked objective counts as progress.
            if (scope == CompletionScope.All)
            {
                switch (GetGalleryCompletionVisualState(character))
                {
                    case CompletionVisualState.Completed: return AdvancedCompletionState.Completed;
                    case CompletionVisualState.InProgress: return AdvancedCompletionState.InProgress;
                    default: return AdvancedCompletionState.NotStarted;
                }
            }

            if (scope == CompletionScope.Recruitment && character.StartsRecruited)
                return AdvancedCompletionState.Completed;

            var steps = GetCompletionScopeRequirements(character, scope);
            if (steps.Count == 0) return AdvancedCompletionState.NotApplicable;
            if (CharacterRequirement.SectionComplete(steps)) return AdvancedCompletionState.Completed;
            return steps.Any(step => step.IsDone) ? AdvancedCompletionState.InProgress : AdvancedCompletionState.NotStarted;
        }

        internal static bool IsHighlightedInGallery(Character character, ProgressOverlayScope progressOverlayScope)
        {
            if (character.IsCompleted) return false;
            if (progressOverlayScope == ProgressOverlayScope.All) return HasAnyCompletedRequirement(character);

            return IsOverlayCategoryInProgress(character, progressOverlayScope, ProgressOverlayScope.Recruitment, CompletionScope.Recruitment)
                || IsOverlayCategoryInProgress(character, progressOverlayScope, ProgressOverlayScope.CharacterClear, CompletionScope.CharacterClear)
                || IsOverlayCategoryInProgress(character, progressOverlayScope, ProgressOverlayScope.CG, CompletionScope.CG);
        }

        private static bool IsOverlayCategoryInProgress(Character character, ProgressOverlayScope progressOverlayScope, ProgressOverlayScope category, CompletionScope checklist)
        {
            return (progressOverlayScope & category) != 0
                && GetAdvancedCompletionState(character, checklist) == AdvancedCompletionState.InProgress;
        }
    }
}
