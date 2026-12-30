using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using static AliceSoftCharacterCompletionTracker.Gallery.CharacterCompletion;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private bool pauseLinkedCheckboxUpdates;
        private ToolStripMenuItem pauseLinkedCheckboxUpdatesItem;

        private void InitializeLinkedCheckboxOption()
        {
            pauseLinkedCheckboxUpdatesItem = new ToolStripMenuItem();
            UpdateLinkedCheckboxOption();
            OptionsMenuItem.DropDownItems.Insert(OptionsMenuItem.DropDownItems.IndexOf(GameProgressMenuItem) + 1,
                pauseLinkedCheckboxUpdatesItem);
            pauseLinkedCheckboxUpdatesItem.Click += (sender, args) => ToggleLinkedCheckboxUpdates();
        }

        private void UpdateLinkedCheckboxOption()
        {
            pauseLinkedCheckboxUpdatesItem.Text = T("Don't update linked checkboxes");
            pauseLinkedCheckboxUpdatesItem.Checked = pauseLinkedCheckboxUpdates;
        }

        private void ToggleLinkedCheckboxUpdates()
        {
            bool paused = !pauseLinkedCheckboxUpdates;
            if (gameProgressForm != null && !gameProgressForm.IsDisposed &&
                !gameProgressForm.SetLinkedCheckboxUpdatesPaused(paused)) return;

            pauseLinkedCheckboxUpdates = paused;
            if (paused)
            {
                var marks = allCharacters.SelectMany(character => GetAllCheckableRequirements(character)
                    .Where(step => step.SharedStep != null || step.RecruitmentOverride.HasValue)
                    .Select(step => (Character: character, Step: step, Done: DisplayedChecklistMark(character, step)))).ToList();
                foreach (var mark in marks)
                {
                    mark.Step.SharedStep = null;
                    mark.Step.RecruitmentOverride = null;
                    mark.Step.IsDone = mark.Done;
                }
                linkedRecruitments.Clear();
                foreach (var character in marks.Select(mark => mark.Character).Distinct())
                    UpdateCharacterCompletionFromRequirements(character);
            }
            else
            {
                InitializeSharedChecklistSteps();
                LoadGameProgressRecruitment();
            }

            if (selectedCharacter != null) DisplayCharacterDetails(selectedCharacter);
            UpdateCharacterGalleryAfterProgressChange(refreshAllTileImages: true);
            UpdateLinkedCheckboxOption();
            SaveGameSelection();
            SaveProgress();
        }

        private void InitializeSharedChecklistSteps()
        {
            if (pauseLinkedCheckboxUpdates) return;
            var groups = allCharacters.SelectMany(character => GetAllCheckableRequirements(character)
                    .Where(step => !string.IsNullOrWhiteSpace(step.SharedStepId))
                    .Select(step => (Character: character, Step: step)))
                .GroupBy(member => member.Step.SharedStepId, StringComparer.Ordinal);

            var linkedCharacters = new HashSet<Character>();
            foreach (var group in groups)
            {
                var members = group.ToList();
                if (members.Count < 2) continue;
                _ = new SharedChecklistStep(members);
                linkedCharacters.UnionWith(members.Select(member => member.Character));
            }
            foreach (var character in linkedCharacters) UpdateCharacterCompletionFromRequirements(character);
        }

        private static IEnumerable<(Character Character, CharacterRequirement Step)> ChecklistMembers(
            Character character, CharacterRequirement step)
        {
            if (step.SharedStep != null) return step.SharedStep.Members;
            return new[] { (character, step) };
        }

        private static bool DisplayedChecklistMark(Character character, CharacterRequirement step) =>
            !step.PreservedAfterRunReset && step.RecruitmentOverride == false && step.SharedStep?.HasActiveReward != true &&
                character?.CaptureRequirements?.Contains(step) == true ? step.ManuallyDone : step.IsDone;

        private void RefreshLinkedChecklistControls(IEnumerable<CharacterRequirement> affected)
        {
            var steps = new HashSet<CharacterRequirement>(affected);
            bool wasApplying = isApplyingBulkCompletion;
            isApplyingBulkCompletion = true;
            try
            {
                foreach (CheckBox checkBox in GetDetailCheckBoxes())
                {
                    var step = checkBox.Tag as CharacterRequirement ??
                        (checkBox.Tag as Tuple<Character, CharacterRequirement>)?.Item2;
                    if (step == null || !steps.Contains(step)) continue;
                    checkBox.Checked = DisplayedChecklistMark(selectedCharacter, step);
                }
            }
            finally { isApplyingBulkCompletion = wasApplying; }
        }
    }
}
