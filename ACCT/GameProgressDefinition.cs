using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed class GameProgressDefinition
    {
        public const string FileName = "game_progress.json";
        public List<GameProgressTab> Tabs { get; set; }

        public static GameProgressDefinition Read(string json, JavaScriptSerializer serializer)
        {
            if (json == null) return new GameProgressDefinition();
            const string formatMessage = "Game Progress must define objectives inside Tabs and Sections.";
            // Earlier Workspace saves included an empty Entries array even when every objective was in Tabs.
            if (!(serializer.DeserializeObject(json) is Dictionary<string, object> profile) ||
                profile.Any(field => field.Key.Equals("Entries", StringComparison.OrdinalIgnoreCase) &&
                    (!(field.Value is object[] entries) || entries.Length != 0)) ||
                ObjectsIn(profile, "Tabs").SelectMany(tab => ObjectsIn(tab, "Sections")).Any(section =>
                    section.Any(field => field.Value != null &&
                        (field.Key.Equals("SourceKind", StringComparison.OrdinalIgnoreCase) ||
                         field.Key.Equals("SourcePhase", StringComparison.OrdinalIgnoreCase) ||
                         field.Key.Equals("SetupChoices", StringComparison.OrdinalIgnoreCase)))))
                throw new InvalidDataException(formatMessage);

            GameProgressDefinition definition;
            try { definition = serializer.ConvertToType<GameProgressDefinition>(profile); }
            catch (Exception ex) when (ex is FormatException || ex is OverflowException ||
                ex.InnerException is FormatException || ex.InnerException is OverflowException)
            {
                throw new InvalidDataException(ex.Message, ex);
            }
            if (definition.Tabs == null) throw new InvalidDataException(formatMessage);
            return definition;
        }

        private static IEnumerable<Dictionary<string, object>> ObjectsIn(Dictionary<string, object> container, string key) =>
            container.FirstOrDefault(field => field.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value is object[] values
                ? values.OfType<Dictionary<string, object>>() : Enumerable.Empty<Dictionary<string, object>>();

        public void ValidateLayout()
        {
            if (Tabs == null) return;
            if (Tabs.Count == 0) throw new InvalidDataException("Add at least one Game Progress tab.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
            var counterIds = new HashSet<string>(StringComparer.Ordinal);
            bool hasCampaignCounter = false;
            foreach (var tab in Tabs)
            {
                if (tab == null || string.IsNullOrWhiteSpace(tab.Title) || string.IsNullOrWhiteSpace(tab.Id) ||
                    !ids.Add(tab.Id) || tab.Sections == null)
                    throw new InvalidDataException("Each Game Progress tab needs a title and a unique ID.");
                foreach (var section in tab.Sections)
                {
                    if (section == null || string.IsNullOrWhiteSpace(section.Title) || string.IsNullOrWhiteSpace(section.Id) ||
                        !ids.Add(section.Id) || section.Objectives == null)
                        throw new InvalidDataException("Each Game Progress section needs a title and a unique ID.");
                    if (section.ShowCampaignClears)
                    {
                        if (hasCampaignCounter) throw new InvalidDataException("Add Campaign clears to only one section.");
                        hasCampaignCounter = true;
                    }
                    foreach (var objective in section.Objectives)
                    {
                        if (objective == null || string.IsNullOrWhiteSpace(objective.Id) || !objectiveIds.Add(objective.Id) ||
                            string.IsNullOrWhiteSpace(objective.Title) ||
                            (!objective.TrackEver && !objective.TrackCurrentPlaythrough && !objective.IsSetupChoice && !objective.IsInformation))
                            throw new InvalidDataException("Each objective in " + section.Title +
                                " needs a title, a unique ID and valid tracking settings.");
                        if (objective.Threshold < 0 || (objective.Threshold > 0 && section.Counter == null))
                            throw new InvalidDataException("A milestone in " + section.Title + " needs a section counter and a positive threshold.");
                        if (objective.EarnedAtMilestoneId != null &&
                            (objective.Threshold != 0 || !objective.TrackCurrentPlaythrough))
                            throw new InvalidDataException("A linked milestone reward in " + section.Title + " needs This run and cannot have its own threshold.");
                        if ((objective.EarnedAtDungeonId != null || objective.EarnedAtFloor != 0) &&
                            (string.IsNullOrWhiteSpace(objective.EarnedAtDungeonId) || objective.EarnedAtFloor <= 0 ||
                             objective.Threshold != 0 || objective.EarnedAtMilestoneId != null))
                            throw new InvalidDataException("Invalid floor reward for " + objective.Title + " in " + section.Title + ".");
                        if (objective.ManualSources == null || objective.ManualSources.Any(string.IsNullOrWhiteSpace) ||
                            objective.ManualSources.Distinct(StringComparer.OrdinalIgnoreCase).Count() != objective.ManualSources.Length)
                            throw new InvalidDataException("Invalid alternate acquisition sources for " + objective.Title + ".");
                        if (!section.ValidPrerequisite(objective))
                            throw new InvalidDataException("Invalid prerequisite for " + objective.Title + " in " + section.Title + ".");
                        if (!section.ValidCheckboxPlacement(objective))
                            throw new InvalidDataException("Choose one tracking scope for " + objective.Title + " to place its checkbox beside the title.");
                        if (!section.ValidObjectiveProgress(objective))
                            throw new InvalidDataException("Invalid progress counter for " + objective.Title + " in " + section.Title + ".");
                        if (!section.ValidCampaignClears(objective))
                            throw new InvalidDataException("Invalid Campaign clears effect for " + objective.Title + ".");
                        if (!section.ValidNumber(objective))
                            throw new InvalidDataException("A numeric objective needs exactly one tracking scope: " + objective.Title + ".");
                        if (!objective.ValidInformation)
                            throw new InvalidDataException("An informational entry cannot have tracking rules: " + objective.Title + ".");
                    }
                    var counter = section.Counter;
                    if (counter != null && (string.IsNullOrWhiteSpace(counter.Id) || !counterIds.Add(counter.Id) ||
                        counter.Target < 0 || counter.Ticks == null || counter.Ticks.Any(tick => tick <= 0) ||
                        (counter.Target == 0 && counter.Ticks.Length == 0 && !section.Objectives.Any(row => row.Threshold > 0))))
                        throw new InvalidDataException("The counter in " + section.Title +
                            " needs a unique ID and a positive bar target, tick or milestone.");
                }
            }
            if (!GameProgressLayout.ValidFloorRewardLinks(Tabs, objectiveIds))
                throw new InvalidDataException("Invalid Game Progress profile link or exclusive choice. Check the linked step, the objective type, and any reward floors or alternatives.");
            if (GameProgressLayout.InvalidCheckboxGroups(Tabs).Any())
                throw new InvalidDataException(GameProgressLayout.CheckboxGroupError);
            if (!GameProgressLayout.ValidCounterLinks(Tabs))
                throw new InvalidDataException("A counter link needs a valid counter and a tracked checkbox for the same scope.");
            if (GameProgressLayout.InvalidNumberRecords(Tabs).Any())
                throw new InvalidDataException("A grouped number needs historical tracking, a valid category source and, if selected, a valid setup source.");
            if (!GameProgressLayout.ValidSetupChoices(Tabs))
                throw new InvalidDataException("Each setup menu needs a unique ID, a title and choices with valid historical requirements.");
            if (!GameProgressLayout.ValidSetupBlockers(Tabs))
                throw new InvalidDataException("Setup blockers must refer to existing options and cannot form a cycle.");
            if (!GameProgressLayout.ValidHistoricalMirrors(Tabs))
                throw new InvalidDataException("A linked historical checkbox needs a standalone Ever-only source.");
            if (!GameProgressLayout.ValidHistoricalSummaries(Tabs))
                throw new InvalidDataException("A historical summary and its contributing checkboxes must be standalone Ever-only objectives.");
        }
    }

    internal sealed class GameProgressTab
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; }
        public List<GameProgressSection> Sections { get; set; } = new List<GameProgressSection>();
        public override string ToString() => Title;
    }

    internal sealed class GameProgressSection
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; }
        public bool Checklist { get; set; }
        public bool ShowCampaignClears { get; set; }
        public bool ShowEverCount { get; set; }
        public bool ShowEverCountAsTotal { get; set; }
        public bool ShowEverAndRunCounts { get; set; }
        public bool ShowRunCountOnly { get; set; }
        internal bool HasCustomHeaderCounts => ShowEverCount || ShowEverCountAsTotal || ShowEverAndRunCounts || ShowRunCountOnly;
        public bool IncludeHeaderTotal { get; set; }
        public bool? ShowFloorCaption { get; set; }
        public string ColumnHeading { get; set; }
        public GameProgressListOptions ListOptions { get; set; }
        public GameProgressCounter Counter { get; set; }
        public List<SimpleProgressObjective> Objectives { get; set; } = new List<SimpleProgressObjective>();
        public override string ToString() => Title;

        internal bool CheckboxBesideTitle(SimpleProgressObjective row) => row.CheckboxBesideTitle ?? Checklist;

        internal string HeadingOr(string fallback) => string.IsNullOrWhiteSpace(ColumnHeading) ? fallback : ColumnHeading.Trim();

        internal bool ValidCheckboxPlacement(SimpleProgressObjective row) =>
            !CheckboxBesideTitle(row) || !row.TrackEver || !row.TrackCurrentPlaythrough;

        internal bool ValidObjectiveProgress(SimpleProgressObjective row) =>
            row.ProgressMaximum >= 0 && row.ProgressTicks != null &&
            row.ProgressTicks.All(tick => tick > 0 && tick <= row.ProgressMaximum) &&
            (row.ProgressMaximum == 0 || (row.TrackCurrentPlaythrough && CanUseObjectiveProgress(row)));

        internal bool CanUseObjectiveProgress(SimpleProgressObjective row) =>
            !row.IsNumber && !row.IsSetupChoice && !row.IsInformation && row.MirrorsObjectiveId == null && row.Threshold == 0 &&
            row.EarnedAtMilestoneId == null && row.EarnedAtDungeonId == null && row.PrerequisiteObjectiveId == null &&
            !row.AffectsCampaignClears && !Objectives.Any(candidate => candidate.PrerequisiteObjectiveId == row.Id);

        internal bool CanAffectCampaignClears(SimpleProgressObjective row) =>
            !row.IsNumber && row.TrackEver && !row.TrackCurrentPlaythrough && row.Threshold == 0 && row.ProgressMaximum == 0 &&
            row.EarnedAtMilestoneId == null && row.EarnedAtDungeonId == null && row.PrerequisiteObjectiveId == null &&
            !Objectives.Any(candidate => candidate.PrerequisiteObjectiveId == row.Id);

        internal bool ValidCampaignClears(SimpleProgressObjective row) => row.CampaignClearContribution >= 0 &&
            (!row.AffectsCampaignClears || (CanAffectCampaignClears(row) &&
                (!row.CountsTowardCampaignMinimum || row.CampaignClearContribution == 0)));

        internal bool ValidNumber(SimpleProgressObjective row) => !row.IsNumber ||
            (row.TrackEver != row.TrackCurrentPlaythrough && !CheckboxBesideTitle(row) &&
             row.Threshold == 0 && row.ProgressMaximum == 0 && row.EarnedAtMilestoneId == null &&
             row.EarnedAtDungeonId == null && row.PrerequisiteObjectiveId == null &&
             !row.AffectsCampaignClears && !Objectives.Any(other => other.PrerequisiteObjectiveId == row.Id));

        public bool ValidPrerequisite(SimpleProgressObjective objective) => objective.PrerequisiteObjectiveId == null ||
            CanRequire(objective, Objectives.FirstOrDefault(row => row?.Id == objective.PrerequisiteObjectiveId));

        public bool CanRequire(SimpleProgressObjective objective, SimpleProgressObjective prerequisite)
        {
            if (prerequisite == null || objective == prerequisite || objective.Threshold != 0 || prerequisite.Threshold != 0 ||
                objective.IsNumber || prerequisite.IsNumber || objective.IsSetupChoice || prerequisite.IsSetupChoice ||
                objective.IsInformation || prerequisite.IsInformation ||
                objective.AffectsCampaignClears || prerequisite.AffectsCampaignClears ||
                objective.ProgressMaximum != 0 || prerequisite.ProgressMaximum != 0 ||
                objective.EarnedAtMilestoneId != null || prerequisite.EarnedAtMilestoneId != null ||
                objective.EarnedAtDungeonId != null || prerequisite.EarnedAtDungeonId != null ||
                (objective.TrackEver && !prerequisite.TrackEver) ||
                (objective.TrackCurrentPlaythrough && !prerequisite.TrackCurrentPlaythrough))
                return false;
            var visited = new HashSet<string>(StringComparer.Ordinal) { objective.Id };
            for (var row = prerequisite; row != null; row = row.PrerequisiteObjectiveId == null ? null :
                Objectives.FirstOrDefault(candidate => candidate?.Id == row.PrerequisiteObjectiveId))
                if (!visited.Add(row.Id)) return false;
            return true;
        }
    }

    internal sealed class GameProgressCounter
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Unit { get; set; }
        public int Target { get; set; }
        public int[] Ticks { get; set; } = Array.Empty<int>();
    }

    internal sealed class GameProgressListOptions
    {
        public string ColumnTitle { get; set; } = "Item";
        public bool FilterByCategory { get; set; } = true;
        public bool UseBadgesForCategories { get; set; }
        public bool FilterByStatus { get; set; } = true;
        public bool Search { get; set; } = true;
        public string AllCategoriesText { get; set; }
        public string SearchPlaceholder { get; set; }
    }

    internal sealed class SimpleProgressObjective
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string CompactTitle { get; set; }
        public string Description { get; set; }
        public string Source { get; set; }
        public string Acquisition { get; set; }
        public string[] Badges { get; set; } = Array.Empty<string>();
        public string Warning { get; set; }
        public bool Indented { get; set; }
        public bool? CheckboxBesideTitle { get; set; }
        public int ProgressMaximum { get; set; }
        public int[] ProgressTicks { get; set; } = Array.Empty<int>();
        public FloorRecruitment[] FloorRecruitments { get; set; } = Array.Empty<FloorRecruitment>();
        public ExclusiveFloorReward ExclusiveReward { get; set; }
        public ProfileRecruitmentLink ThisRunProfileLink { get; set; }
        public string[] CheckboxGroupMembers { get; set; }
        public bool TrackEver { get; set; }
        public bool TrackCurrentPlaythrough { get; set; }
        public bool IsNumber { get; set; }
        public bool OptionalNumber { get; set; }
        public NumberRecordGrouping NumberRecord { get; set; }
        public bool IsInformation { get; set; }
        public bool ExcludeFromHeaderCounts { get; set; }
        internal bool ValidInformation => !IsInformation ||
            (!TrackEver && !TrackCurrentPlaythrough && !IsNumber && !IsSetupChoice && CheckboxBesideTitle != true &&
             Threshold == 0 && ProgressMaximum == 0 && EarnedAtDungeonId == null && EarnedAtMilestoneId == null &&
             PrerequisiteObjectiveId == null && MirrorsObjectiveId == null && UnlocksEverObjectiveId == null && !AffectsCampaignClears);
        public AuthoredSetupChoice[] SetupOptions { get; set; }
        public Dictionary<string, string[]> SetupBlockedBy { get; set; }
        internal bool IsSetupChoice => SetupOptions != null;
        public ObjectiveCounterLink[] CounterLinks { get; set; } = Array.Empty<ObjectiveCounterLink>();
        public bool CountsTowardCampaignMinimum { get; set; }
        public int CampaignClearContribution { get; set; }
        internal bool AffectsCampaignClears => CountsTowardCampaignMinimum || CampaignClearContribution != 0;
        public int Threshold { get; set; }
        public string EarnedAtMilestoneId { get; set; }
        public string EarnedAtDungeonId { get; set; }
        public int EarnedAtFloor { get; set; }
        public string[] ManualSources { get; set; } = Array.Empty<string>();
        public string PrerequisiteObjectiveId { get; set; }
        public string MirrorsObjectiveId { get; set; }
        public string UnlocksEverObjectiveId { get; set; }
        public override string ToString() => string.IsNullOrWhiteSpace(Title) ? "(untitled objective)" : Title;
    }

    internal sealed class NumberRecordGrouping
    {
        public string CategorySectionId { get; set; }
        public NumberRecordCategory[] CustomCategories { get; set; }
        public string SetupObjectiveId { get; set; }
        public NumberRecordCategory[] CustomSetupValues { get; set; }
        public string CategoryLabel { get; set; }
        public string SetupLabel { get; set; }
    }

    internal sealed class NumberRecordCategory
    {
        public string Id { get; set; }
        public string Title { get; set; }
    }

    internal sealed class AuthoredSetupChoice
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string RequiresEverId { get; set; }
        public string RequiredCounterId { get; set; }
        public int CounterMinimum { get; set; }
    }

    internal sealed class ObjectiveCounterLink
    {
        public string CounterId { get; set; }
        public bool RaisesMinimum { get; set; }
    }

    internal sealed class ExclusiveFloorReward
    {
        public int Floor { get; set; }
        public string[] RewardIds { get; set; } = Array.Empty<string>();
        public Dictionary<string, MenuOnlyReward> MenuOnlyOptions { get; set; } =
            new Dictionary<string, MenuOnlyReward>();
        public Dictionary<string, string> OptionLabels { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, ProfileRecruitmentLink> RecruitmentLinks { get; set; } =
            new Dictionary<string, ProfileRecruitmentLink>();
        public Dictionary<string, ProfileRecruitmentLink[]> ProfileLinks { get; set; } =
            new Dictionary<string, ProfileRecruitmentLink[]>();

        internal IEnumerable<ProfileRecruitmentLink> LinksFor(string option) =>
            ProfileLinks.TryGetValue(option, out var links) ? links :
            RecruitmentLinks.TryGetValue(option, out var oldLink) ? new[] { oldLink } : Array.Empty<ProfileRecruitmentLink>();
    }

    internal sealed class MenuOnlyReward
    {
        public string Title { get; set; }
        public bool HideEverSuffix { get; set; }
    }

    internal enum ProfileLinkScope { Recruitment, Cg, CharacterClear }

    internal class ProfileRecruitmentLink
    {
        public string Character { get; set; }
        public string CaptureStep { get; set; }
        public string CaptureStepId { get; set; }
        public string ProfileCg { get; set; }
        public string ProfileCgId { get; set; }
        public string ProfileClear { get; set; }
        public string ProfileClearId { get; set; }
        public bool ConfirmRecruitmentLoss { get; set; }

        internal string StepId => ProfileCgId ?? ProfileClearId ?? CaptureStepId;
        internal string StepText => ProfileCg ?? ProfileClear ?? CaptureStep;
        internal bool HasSpecificStep => StepId != null || StepText != null;
        internal ProfileLinkScope Scope => ProfileCgId != null || ProfileCg != null ? ProfileLinkScope.Cg :
            ProfileClearId != null || ProfileClear != null ? ProfileLinkScope.CharacterClear : ProfileLinkScope.Recruitment;

        internal bool MatchesStep(string id, string description) =>
            StepId != null ? string.Equals(StepId, id, StringComparison.OrdinalIgnoreCase) :
            StepText == null || string.Equals(StepText, description, StringComparison.Ordinal);

        internal bool HasValidTarget(bool allowProfileSteps)
        {
            if (!HasSpecificStep) return true;
            if ((StepId != null && string.IsNullOrWhiteSpace(StepId)) ||
                (StepText != null && string.IsNullOrWhiteSpace(StepText))) return false;

            switch (Scope)
            {
                case ProfileLinkScope.Cg:
                    return allowProfileSteps && !ConfirmRecruitmentLoss && ProfileClear == null && ProfileClearId == null &&
                        CaptureStep == null && CaptureStepId == null;
                case ProfileLinkScope.CharacterClear:
                    return allowProfileSteps && !ConfirmRecruitmentLoss && CaptureStep == null && CaptureStepId == null;
                default:
                    return true;
            }
        }

        internal void UseStepId(string id)
        {
            switch (Scope)
            {
                case ProfileLinkScope.Cg: ProfileCgId = id; ProfileCg = null; break;
                case ProfileLinkScope.CharacterClear: ProfileClearId = id; ProfileClear = null; break;
                default: CaptureStepId = id; CaptureStep = null; break;
            }
        }

        internal bool ConflictsWith(ProfileRecruitmentLink other)
        {
            if (Scope != other.Scope || !string.Equals(Character, other.Character, StringComparison.OrdinalIgnoreCase)) return false;
            if (!HasSpecificStep || !other.HasSpecificStep) return true;
            return StepId != null && other.StepId != null
                ? string.Equals(StepId, other.StepId, StringComparison.OrdinalIgnoreCase)
                : StepText != null && StepText == other.StepText;
        }
    }

    internal sealed class FloorRecruitment : ProfileRecruitmentLink
    {
        public int Floor { get; set; }
    }

    internal static class GameProgressLayout
    {
        internal const string ProfileLinkConflict = "This checklist step already has a Game Progress link in \"{0}\".";
        internal const string SharedProfileLinkConflict =
            "This shared checklist step already has a Game Progress link in \"{0}\".";

        internal static IEnumerable<ProfileRecruitmentLink> ProfileRewardLinks(SimpleProgressObjective objective) =>
            (objective.FloorRecruitments ?? Array.Empty<FloorRecruitment>()).Cast<ProfileRecruitmentLink>()
                .Concat(objective.ExclusiveReward == null ? Enumerable.Empty<ProfileRecruitmentLink>() :
                    objective.ExclusiveReward.RewardIds.SelectMany(objective.ExclusiveReward.LinksFor))
                .Concat(objective.ThisRunProfileLink == null ? Enumerable.Empty<ProfileRecruitmentLink>() :
                    new[] { objective.ThisRunProfileLink });

        internal static bool CanLinkThisRunProfile(SimpleProgressObjective row, IEnumerable<SimpleProgressObjective> objectives) =>
            row.TrackCurrentPlaythrough && !row.IsNumber && !row.IsSetupChoice && !row.IsInformation &&
            row.ProgressMaximum == 0 && row.Threshold == 0 && row.EarnedAtDungeonId == null &&
            row.EarnedAtMilestoneId == null && row.PrerequisiteObjectiveId == null &&
            row.MirrorsObjectiveId == null && row.UnlocksEverObjectiveId == null &&
            !objectives.Any(other => other.PrerequisiteObjectiveId == row.Id ||
                other.ExclusiveReward?.RewardIds.Contains(row.Id) == true);

        internal static IEnumerable<(SimpleProgressObjective Row, string Message)> InvalidMilestoneRewards(IEnumerable<GameProgressTab> tabs)
        {
            var sections = tabs.SelectMany(tab => tab.Sections).ToList();
            var milestones = new HashSet<string>(sections.Where(section => section.Counter != null)
                .SelectMany(section => section.Objectives)
                .Where(row => row.Threshold > 0 && row.EarnedAtMilestoneId == null)
                .Select(row => row.Id), StringComparer.Ordinal);
            foreach (var reward in sections.SelectMany(section => section.Objectives))
                if (reward.EarnedAtMilestoneId != null && !milestones.Contains(reward.EarnedAtMilestoneId))
                    yield return (reward, $"Restore a positive threshold on the linked milestone (ID: {reward.EarnedAtMilestoneId}) " +
                        "or change the reward link.");
        }

        internal const string CheckboxGroupError =
            "Checkbox groups need standalone checkboxes with compatible tracking columns. Groups cannot contain other groups.";

        internal static bool HasCheckboxGroup(SimpleProgressObjective row) => row.CheckboxGroupMembers?.Length > 0;

        private static bool IsStandaloneGroupCheckbox(SimpleProgressObjective row) =>
            (row.TrackEver || row.TrackCurrentPlaythrough) && !row.IsNumber && !row.IsSetupChoice && !row.IsInformation &&
            row.ProgressMaximum == 0 && row.Threshold == 0 && row.EarnedAtDungeonId == null &&
            row.EarnedAtMilestoneId == null && row.PrerequisiteObjectiveId == null &&
            row.MirrorsObjectiveId == null && row.UnlocksEverObjectiveId == null && !row.AffectsCampaignClears &&
            row.ThisRunProfileLink == null && row.ExclusiveReward == null && row.CounterLinks?.Length == 0;

        internal static IEnumerable<SimpleProgressObjective> CheckboxGroupCandidates(SimpleProgressObjective summary,
            IReadOnlyList<SimpleProgressObjective> objectives)
        {
            if (!IsStandaloneGroupCheckbox(summary)) return Enumerable.Empty<SimpleProgressObjective>();
            var referenced = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in objectives)
            {
                referenced.Add(row.PrerequisiteObjectiveId);
                referenced.Add(row.MirrorsObjectiveId);
                referenced.Add(row.UnlocksEverObjectiveId);
                if (row.ExclusiveReward?.RewardIds != null) referenced.UnionWith(row.ExclusiveReward.RewardIds);
                if (row.SetupOptions != null)
                    referenced.UnionWith(row.SetupOptions.Where(option => option != null).Select(option => option.RequiresEverId));
            }
            if (referenced.Contains(summary.Id)) return Enumerable.Empty<SimpleProgressObjective>();
            return objectives.Where(row => row != summary && !HasCheckboxGroup(row) && IsStandaloneGroupCheckbox(row) &&
                !referenced.Contains(row.Id) && (!summary.TrackEver || row.TrackEver) &&
                (!summary.TrackCurrentPlaythrough || row.TrackCurrentPlaythrough));
        }

        internal static IEnumerable<SimpleProgressObjective> InvalidCheckboxGroups(IEnumerable<GameProgressTab> tabs)
        {
            var objectives = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            foreach (var row in objectives.Where(HasCheckboxGroup))
            {
                var candidates = new HashSet<string>(CheckboxGroupCandidates(row, objectives).Select(candidate => candidate.Id), StringComparer.Ordinal);
                if (row.CheckboxGroupMembers.Distinct(StringComparer.Ordinal).Count() != row.CheckboxGroupMembers.Length ||
                    row.CheckboxGroupMembers.Any(id => !candidates.Contains(id)))
                    yield return row;
            }
        }

        internal static bool CanUnlockSetup(SimpleProgressObjective row) =>
            row.TrackEver && !row.IsNumber && !row.IsSetupChoice;

        internal static bool CanMirrorHistory(SimpleProgressObjective row, IEnumerable<SimpleProgressObjective> objectives) =>
            CanUnlockSetup(row) && !row.TrackCurrentPlaythrough && row.Threshold == 0 && row.ProgressMaximum == 0 &&
            row.EarnedAtDungeonId == null && row.EarnedAtMilestoneId == null && row.PrerequisiteObjectiveId == null &&
            row.CampaignClearContribution == 0 && !objectives.Any(other => other.PrerequisiteObjectiveId == row.Id ||
                other.ExclusiveReward?.RewardIds.Contains(row.Id) == true);

        internal static bool CanLinkHistoricalMirror(SimpleProgressObjective mirror, SimpleProgressObjective source,
            IEnumerable<SimpleProgressObjective> objectives) =>
            mirror != source && source.MirrorsObjectiveId == null && !mirror.CountsTowardCampaignMinimum &&
            mirror.UnlocksEverObjectiveId == null && source.UnlocksEverObjectiveId == null &&
            !objectives.Any(row => row.MirrorsObjectiveId == mirror.Id ||
                row.UnlocksEverObjectiveId == mirror.Id || row.UnlocksEverObjectiveId == source.Id) &&
            CanMirrorHistory(mirror, objectives) && CanMirrorHistory(source, objectives);

        internal static bool ValidHistoricalMirrors(IEnumerable<GameProgressTab> tabs) => !InvalidHistoricalMirrors(tabs).Any();

        internal static IEnumerable<SimpleProgressObjective> InvalidHistoricalMirrors(IEnumerable<GameProgressTab> tabs)
        {
            var objectives = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            return objectives.Where(row => row.MirrorsObjectiveId != null && !objectives.Any(source =>
                source.Id == row.MirrorsObjectiveId && CanLinkHistoricalMirror(row, source, objectives)));
        }

        internal static bool CanLinkHistoricalSummary(SimpleProgressObjective source, SimpleProgressObjective summary,
            IEnumerable<SimpleProgressObjective> objectives) =>
            source != summary && source.MirrorsObjectiveId == null && summary.MirrorsObjectiveId == null &&
            summary.UnlocksEverObjectiveId == null &&
            (source.UnlocksEverObjectiveId == null || source.UnlocksEverObjectiveId == summary.Id) &&
            !objectives.Any(row => row.UnlocksEverObjectiveId == source.Id ||
                row.MirrorsObjectiveId == source.Id || row.MirrorsObjectiveId == summary.Id) &&
            CanMirrorHistory(source, objectives) && CanMirrorHistory(summary, objectives);

        internal static bool ValidHistoricalSummaries(IEnumerable<GameProgressTab> tabs) => !InvalidHistoricalSummaries(tabs).Any();

        internal static IEnumerable<SimpleProgressObjective> InvalidHistoricalSummaries(IEnumerable<GameProgressTab> tabs)
        {
            var objectives = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            return objectives.Where(source => source.UnlocksEverObjectiveId != null && !objectives.Any(summary =>
                summary.Id == source.UnlocksEverObjectiveId && CanLinkHistoricalSummary(source, summary, objectives)));
        }

        internal static bool ValidSetupChoices(IEnumerable<GameProgressTab> tabs) => !InvalidSetupChoices(tabs).Any();

        internal static IEnumerable<SimpleProgressObjective> InvalidSetupChoices(IEnumerable<GameProgressTab> tabs)
        {
            var objectives = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            var usable = new HashSet<string>(objectives.Where(CanUnlockSetup).Select(row => row.Id), StringComparer.Ordinal);
            var counters = new HashSet<string>(objectives.Where(row => row.IsNumber && row.NumberRecord == null)
                .Select(row => row.Id), StringComparer.Ordinal);
            return objectives.Where(row => row.IsSetupChoice && !(!row.IsNumber &&
                !row.TrackEver && !row.TrackCurrentPlaythrough && row.Threshold == 0 && row.ProgressMaximum == 0 &&
                row.EarnedAtDungeonId == null && row.EarnedAtMilestoneId == null && row.PrerequisiteObjectiveId == null &&
                row.SetupOptions.Length > 0 &&
                row.SetupOptions.All(option => option != null && !string.IsNullOrWhiteSpace(option.Id) &&
                    !string.IsNullOrWhiteSpace(option.Title) && (option.RequiresEverId == null || usable.Contains(option.RequiresEverId)) &&
                    (option.RequiredCounterId == null ? option.CounterMinimum == 0 :
                        option.CounterMinimum > 0 && counters.Contains(option.RequiredCounterId))) &&
                row.SetupOptions.Select(option => option.Id).Distinct(StringComparer.Ordinal).Count() == row.SetupOptions.Length));
        }

        internal static bool ValidSetupBlockers(IEnumerable<GameProgressTab> tabs) => !InvalidSetupBlockers(tabs).Any();

        internal static IEnumerable<SimpleProgressObjective> InvalidSetupBlockers(IEnumerable<GameProgressTab> tabs)
        {
            var menus = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives)
                .Where(row => row.IsSetupChoice).ToLookup(row => row.Id, StringComparer.Ordinal);
            var rows = menus.SelectMany(group => group).ToList();
            var invalid = new HashSet<SimpleProgressObjective>(rows.Where(row => menus[row.Id].Count() > 1 ||
                row.SetupBlockedBy != null && !row.SetupBlockedBy.All(blocker =>
                    blocker.Value != null && blocker.Value.Length > 0 &&
                    menus[blocker.Key].Any(source => blocker.Value.All(id => source.SetupOptions.Any(option => option?.Id == id))))));
            var blockers = menus.Where(group => group.Count() == 1).Select(group => group.First()).ToDictionary(row => row.Id,
                row => row.SetupBlockedBy?.Where(pair => menus[pair.Key].Count() == 1)
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal), StringComparer.Ordinal);
            if (SetupOrder(blockers) != null) return rows.Where(invalid.Contains);

            bool IsInCycle(SimpleProgressObjective row)
            {
                var visited = new HashSet<string>(StringComparer.Ordinal);
                var pending = new Stack<string>();
                pending.Push(row.Id);
                while (pending.Count > 0)
                {
                    string id = pending.Pop();
                    if (!visited.Add(id) || blockers[id] == null) continue;
                    foreach (string source in blockers[id].Keys)
                    {
                        if (source == row.Id) return true;
                        pending.Push(source);
                    }
                }
                return false;
            }
            return rows.Where(row => invalid.Contains(row) || IsInCycle(row));
        }

        internal static List<string> SetupOrder(IReadOnlyDictionary<string, Dictionary<string, string[]>> blockers)
        {
            var dependencies = blockers.ToDictionary(pair => pair.Key,
                pair => pair.Value?.Count ?? 0, StringComparer.Ordinal);
            var dependents = blockers.SelectMany(pair => (pair.Value?.Keys.AsEnumerable() ?? Enumerable.Empty<string>())
                .Select(source => (Source: source, Target: pair.Key))).ToLookup(link => link.Source, link => link.Target, StringComparer.Ordinal);
            var queue = new Queue<string>(dependencies.Where(pair => pair.Value == 0).Select(pair => pair.Key));
            var order = new List<string>();
            while (queue.Count > 0)
            {
                string source = queue.Dequeue();
                order.Add(source);
                foreach (string target in dependents[source])
                    if (--dependencies[target] == 0) queue.Enqueue(target);
            }
            return order.Count == blockers.Count ? order : null;
        }

        internal static bool CanLinkCounter(SimpleProgressObjective source, SimpleProgressObjective counter) =>
            !source.IsNumber && counter.IsNumber && counter.NumberRecord == null &&
            (counter.TrackEver ? source.TrackEver : source.TrackCurrentPlaythrough);

        internal static bool IsNumberRecordCategory(SimpleProgressObjective row) =>
            !row.IsNumber && !row.IsSetupChoice && !row.IsInformation && !string.IsNullOrWhiteSpace(row.Title);

        internal static IEnumerable<SimpleProgressObjective> InvalidNumberRecords(IEnumerable<GameProgressTab> tabs)
        {
            var sections = tabs.SelectMany(tab => tab.Sections).ToList();
            var objectives = sections.SelectMany(section => section.Objectives).ToList();
            return objectives.Where(row => row.NumberRecord != null && (!row.IsNumber || !row.TrackEver ||
                !ValidCategorySource(row.NumberRecord) || !ValidSetupSource(row.NumberRecord)));

            bool ValidCategorySource(NumberRecordGrouping grouping)
            {
                var categories = grouping.CustomCategories;
                if (categories == null)
                    return sections.Any(section => section.Id == grouping.CategorySectionId &&
                        section.Objectives.Any(IsNumberRecordCategory));
                return grouping.CategorySectionId == null && ValidCustomRecordValues(categories);
            }

            bool ValidSetupSource(NumberRecordGrouping grouping) => grouping.CustomSetupValues == null
                ? grouping.SetupObjectiveId == null ||
                    objectives.Any(menu => menu.Id == grouping.SetupObjectiveId && menu.SetupOptions?.Length > 0)
                : grouping.SetupObjectiveId == null && ValidCustomRecordValues(grouping.CustomSetupValues);
        }

        internal static bool ValidCustomRecordValues(NumberRecordCategory[] values) =>
            values.Length > 0 && values.All(value => value != null && !string.IsNullOrWhiteSpace(value.Id) &&
                !string.IsNullOrWhiteSpace(value.Title)) &&
            values.Select(value => value.Id).Distinct(StringComparer.Ordinal).Count() == values.Length &&
            values.Select(value => value.Title.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == values.Length;

        internal static bool ValidCounterLinks(IEnumerable<GameProgressTab> tabs) => !InvalidCounterLinks(tabs).Any();

        internal static IEnumerable<SimpleProgressObjective> InvalidCounterLinks(IEnumerable<GameProgressTab> tabs)
        {
            var rows = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            var counters = rows.Where(row => row.IsNumber).ToLookup(row => row.Id, StringComparer.Ordinal);
            return rows.Where(row => !(row.CounterLinks != null &&
                row.CounterLinks.All(link => link != null && !string.IsNullOrEmpty(link.CounterId) &&
                    counters[link.CounterId].Count() == 1 && CanLinkCounter(row, counters[link.CounterId].First())) &&
                row.CounterLinks.Select(link => link.CounterId).Distinct(StringComparer.Ordinal).Count() == row.CounterLinks.Length));
        }

        internal static bool CanBeExclusiveReward(GameProgressSection section, SimpleProgressObjective row) =>
            !row.IsNumber && row.TrackCurrentPlaythrough && row.Threshold == 0 && row.ProgressMaximum == 0 &&
            row.EarnedAtDungeonId == null && row.EarnedAtMilestoneId == null && row.PrerequisiteObjectiveId == null &&
            section.Objectives.Where(other => other.PrerequisiteObjectiveId == row.Id)
                .All(other => CanFollowChoice(section, other));

        internal static bool CanFollowChoice(GameProgressSection section, SimpleProgressObjective row) =>
            row.TrackCurrentPlaythrough && !section.Objectives.Any(other => other.PrerequisiteObjectiveId == row.Id);

        internal static bool ValidFloorRewardLinks(IEnumerable<GameProgressTab> tabs, HashSet<string> objectiveIds = null) =>
            !InvalidFloorRewardLinks(tabs, objectiveIds).Any();

        internal static IEnumerable<(SimpleProgressObjective Row, string Message)> InvalidFloorRewardLinks(IEnumerable<GameProgressTab> tabs,
            HashSet<string> objectiveIds = null)
        {
            var sections = tabs.SelectMany(tab => tab.Sections).ToList();
            objectiveIds = objectiveIds ?? new HashSet<string>(
                sections.SelectMany(section => section.Objectives).Select(row => row.Id), StringComparer.Ordinal);
            var eligible = new HashSet<string>(sections.SelectMany(section => section.Objectives
                .Where(row => CanBeExclusiveReward(section, row)).Select(row => row.Id)), StringComparer.Ordinal);
            var menuOnlyIds = new HashSet<string>(StringComparer.Ordinal);
            var linkedSteps = new List<ProfileRecruitmentLink>();
            bool ValidRecruitment(ProfileRecruitmentLink link, bool allowProfileSteps = false)
            {
                if (!(link != null &&
                !string.IsNullOrWhiteSpace(link.Character) &&
                link.HasValidTarget(allowProfileSteps) &&
                !linkedSteps.Any(link.ConflictsWith))) return false;
                linkedSteps.Add(link);
                return true;
            }
            var objectives = sections.SelectMany(section => section.Objectives).ToList();
            foreach (var source in objectives)
            {
                if (source.ThisRunProfileLink is ProfileRecruitmentLink directLink &&
                    (!CanLinkThisRunProfile(source, objectives) || directLink.ConfirmRecruitmentLoss ||
                     !directLink.HasSpecificStep ||
                     !ValidRecruitment(directLink, allowProfileSteps: true)))
                    yield return (source, "This run needs a normal checkbox and a unique, checkable profile step. Edit or remove its profile link.");
                if (source.FloorRecruitments == null || source.FloorRecruitments.Any(link =>
                    link == null || link.Floor < 1 || link.Floor > source.ProgressMaximum))
                    yield return (source, "Check the automatic reward floors in Reward links. They must fit within the progress bar.");
                if (source.FloorRecruitments != null && source.FloorRecruitments.Count(link => !ValidRecruitment(link, allowProfileSteps: true)) > 0)
                    yield return (source, "Check for an invalid or duplicate automatic profile link in Reward links.");
                var choice = source.ExclusiveReward;
                if (choice == null) continue;
                if (choice.Floor < 1 || choice.Floor > source.ProgressMaximum)
                    yield return (source, "Set the exclusive choice floor within the progress bar maximum.");
                if (choice.RewardIds == null || choice.RewardIds.Length < 2)
                {
                    yield return (source, "Select at least two alternatives in Exclusive choice.");
                    if (choice.RewardIds == null) continue;
                }
                if (choice.MenuOnlyOptions == null || choice.MenuOnlyOptions.Any(pair =>
                    string.IsNullOrWhiteSpace(pair.Key) || pair.Value == null || string.IsNullOrWhiteSpace(pair.Value.Title) ||
                    !choice.RewardIds.Contains(pair.Key) || objectiveIds.Contains(pair.Key) || !menuOnlyIds.Add(pair.Key)))
                    yield return (source, "Check the names and assignments of menu-only options in Exclusive choice.");
                if (choice.RewardIds.Distinct(StringComparer.Ordinal).Count() != choice.RewardIds.Length ||
                    choice.RewardIds.Count(id => string.IsNullOrWhiteSpace(id) ||
                        choice.MenuOnlyOptions?.ContainsKey(id) != true && !eligible.Remove(id)) > 0)
                    yield return (source, "Replace missing, duplicate or incompatible alternatives in Exclusive choice.");
                if (choice.OptionLabels == null || choice.OptionLabels.Any(pair =>
                    !choice.RewardIds.Contains(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)))
                    yield return (source, "Check the menu labels in Exclusive choice.");
                bool malformedProfileLinks = choice.RecruitmentLinks == null || choice.RecruitmentLinks.Any(pair => !choice.RewardIds.Contains(pair.Key) ||
                    choice.ProfileLinks?.ContainsKey(pair.Key) == true) ||
                    choice.ProfileLinks == null || choice.ProfileLinks.Any(pair => !choice.RewardIds.Contains(pair.Key) || pair.Value == null);
                if (malformedProfileLinks || choice.RewardIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)
                    .SelectMany(choice.LinksFor).Count(link => !ValidRecruitment(link, allowProfileSteps: true)) > 0)
                    yield return (source, "Check for an invalid or duplicate profile link in Exclusive choice.");
            }
        }

    }
}
