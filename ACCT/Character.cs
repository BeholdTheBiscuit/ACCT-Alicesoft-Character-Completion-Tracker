using System.Collections.Generic;
using System.Linq;

namespace AliceSoftCharacterCompletionTracker
{
    // Optional crop adjustments for thumbnails generated from the full-size portrait.
    public class CharacterThumbnailSettings
    {
        public int CropOffsetX { get; set; }
        public int CropOffsetY { get; set; }
        public int CropSize { get; set; }
    }

    // A capture or character-clear step; notes and alternatives are informational where supported.
    public class CharacterRequirement
    {
        public string Id { get; set; }
        public string Description { get; set; } = "";
        private bool manuallyDone;
        internal bool? RecruitmentOverride { get; set; }
        internal bool PreservedAfterRunReset { get; set; }
        internal SharedChecklistStep SharedStep { get; set; }
        internal bool ManuallyDone => SharedStep?.Checked ?? manuallyDone;
        public bool IsDone
        {
            get => PreservedAfterRunReset || SharedStep?.HasActiveReward == true || (RecruitmentOverride ?? ManuallyDone);
            set
            {
                if (SharedStep == null) manuallyDone = value;
                else SharedStep.Checked = value;
            }
        }
        public bool IsNote { get; set; }
        public bool IsAlternative { get; set; }
        public string AlternativeScope { get; set; }
        public string SharedStepId { get; set; }

        internal bool ReplacesStep => HasScope("previousStep", "Alternative to the preceding step: ");
        internal bool ReplacesSection => HasScope("wholeSection", "Alternative to the entire checklist: ");
        internal bool IsCheckable => (!IsNote && !IsAlternative) || ReplacesStep || ReplacesSection;

        private bool HasScope(string scope, string legacyPrefix)
        {
            if (!string.IsNullOrEmpty(AlternativeScope)) return AlternativeScope == scope;
            return IsNote && !IsAlternative && Description != null &&
                Description.StartsWith(legacyPrefix, System.StringComparison.Ordinal);
        }

        internal static bool SectionComplete(IEnumerable<CharacterRequirement> entries)
        {
            bool hasStep = false, currentDone = false, earlierDone = true;
            foreach (var entry in entries)
            {
                if (entry == null || !entry.IsCheckable) continue;
                if (entry.ReplacesSection)
                {
                    if (entry.IsDone) return true;
                }
                else if (entry.ReplacesStep)
                {
                    currentDone |= entry.IsDone;
                }
                else
                {
                    if (hasStep) earlierDone &= currentDone;
                    hasStep = true;
                    currentDone = entry.IsDone;
                }
            }
            return hasStep && earlierDone && currentDone;
        }

        // Informational bullets attached to a checklist step; they do not create extra progress items.
        public List<string> SubNotes { get; set; } = new List<string>();
        public CharacterRequirement() { }
        public CharacterRequirement(string description, bool isDone = false) { Description = description; IsDone = isDone; }
    }

    internal sealed class SharedChecklistStep
    {
        internal List<(Character Character, CharacterRequirement Step)> Members { get; }
        internal bool Checked { get; set; }
        internal bool HasActiveReward => Members.Any(member => member.Step.RecruitmentOverride == true);

        internal SharedChecklistStep(List<(Character Character, CharacterRequirement Step)> members)
        {
            Members = members;
            Checked = members.Any(member => member.Step.ManuallyDone);
            foreach (var member in members) member.Step.SharedStep = this;
        }
    }

    // A skill name and its hover definition, stored separately from its tooltip description.
    public class CharacterSkill
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        // Optional game-specific skill metadata, rendered at the end of the shared skill tooltip.
        public Dictionary<string, object> Metadata { get; set; } = new Dictionary<string, object>();
    }

    // A text note or a rectangular table shown inside a character's collapsible statistics section.
    public class CharacterStatisticsBlock
    {
        public string Type { get; set; } = "";
        public string Title { get; set; } = "";
        public string Text { get; set; } = "";
        public bool ShadeFirstColumn { get; set; }
        public List<string> Columns { get; set; } = new List<string>();
        public List<List<string>> Rows { get; set; } = new List<List<string>>();
    }


    public class MetadataValue
    {
        public string Text { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class MetadataEntry
    {
        public string Key { get; set; } = "";
        public List<MetadataValue> Values { get; set; } = new List<MetadataValue>();
    }

    public class MetadataField
    {
        public string FilterGroup { get; set; } = "";
        public string Key { get; set; } = "";
        public Dictionary<string, string> Label { get; set; } = new Dictionary<string, string>();
        public bool VisibleInProfile { get; set; } = true;
        public bool BoldProfileLabel { get; set; }
        public bool VisibleInBiography { get; set; }
        public bool IncludeInFilters { get; set; } = true;
        internal int BiographyOrder { get; set; } = int.MaxValue;
        public string DisplayName => Label.ContainsKey("default") ? Label["default"] :
            Label.ContainsKey("en") ? Label["en"] : Label.Values.FirstOrDefault() ?? Key;
    }

    // JSON model for a character. Optional lists are initialized so omitted JSON properties are safe to use.
    public class Character
    {
        public string Name { get; set; } = "";
        public List<MetadataEntry> Metadata { get; set; } = new List<MetadataEntry>();
        public List<MetadataField> MetadataFields { get; set; } = new List<MetadataField>();
        // Route names from the game's routes.json. Empty or omitted means available on every route.
        public List<string> AvailableRoutes { get; set; } = new List<string>();
        public string HowToObtain { get; set; } = "";
        public List<CharacterSkill> Skills { get; set; } = new List<CharacterSkill>();
        // Accept legacy string entries and structured entries with notes; normalized to CGRequirements at load.
        public List<object> CGList { get; set; } = new List<object>();
        // Runtime checklist state generated from CGList; mutable progress is saved separately.
        public List<CharacterRequirement> CGRequirements { get; set; } = new List<CharacterRequirement>();
        public string OtherEvents { get; set; } = "";
        public string OtherNotes { get; set; } = "";
        // Optional informational section, displayed last and excluded from progress.
        public string Biography { get; set; } = "";
        public string ImagePath { get; set; } = "";
        // Optional background drawn behind transparent portrait pixels in both the gallery and details view.
        public string ImageBackground { get; set; } = "";
        // Optional portrait canvas for the character details panel; gallery thumbnails still use ImagePath.
        public string DetailImagePath { get; set; } = "";
        public string ThumbnailPath { get; set; } = "";
        public CharacterThumbnailSettings Thumbnail { get; set; } = new CharacterThumbnailSettings();
        // Ordered text and table blocks for games with richer statistics pages.
        public List<CharacterStatisticsBlock> StatisticsContent { get; set; } = new List<CharacterStatisticsBlock>();
        public List<CharacterRequirement> CaptureRequirements { get; set; } = new List<CharacterRequirement>();
        // Character-clear steps are persisted separately from capture requirements.
        public List<CharacterRequirement> Requirements { get; set; } = new List<CharacterRequirement>();
        // Allows games without a character-clear checklist to expose manual completion instead of auto-completing.
        public bool AllowManualCompletion { get; set; }
        // True when the character is already in the player's roster at the start of a run.
        public bool StartsRecruited { get; set; }
        // True when the game starts with this character already fully complete.
        public bool StartsCompleted { get; set; }
        public bool IsCompleted { get; set; }

        public override string ToString()
        {
            string prefix = IsCompleted
                ? "◽ "
                : (Requirements != null && Requirements.Any(requirement => requirement != null && requirement.IsDone) ? "🟢 " : "⚪ ");
            return prefix + Name;
        }
    }
}
