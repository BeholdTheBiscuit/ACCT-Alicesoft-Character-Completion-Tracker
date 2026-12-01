using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker.Gallery;
using static AliceSoftCharacterCompletionTracker.Gallery.CharacterCompletion;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private const string ResetRecruitmentTitle = "Reset recruitment";
        private const string ResetPartialCharacterClearTitle = "Reset unfinished Character Clears";
        private ToolStripMenuItem resetRecruitmentMenuItem;
        private ToolStripMenuItem resetPartialCharacterClearMenuItem;

        private void InitializeProgressReset()
        {
            resetRecruitmentMenuItem = new ToolStripMenuItem();
            resetPartialCharacterClearMenuItem = new ToolStripMenuItem();
            UpdateProgressResetMenuText();
            resetRecruitmentMenuItem.Click += (sender, args) => ResetChecklistProgress(CompletionScope.Recruitment);
            resetPartialCharacterClearMenuItem.Click += (sender, args) => ResetChecklistProgress(CompletionScope.CharacterClear);
            OptionsMenuItem.DropDownItems.Add(new ToolStripSeparator());
            OptionsMenuItem.DropDownItems.Add(resetRecruitmentMenuItem);
            OptionsMenuItem.DropDownItems.Add(resetPartialCharacterClearMenuItem);
            OptionsMenuItem.DropDownOpening += (sender, args) =>
            {
                resetRecruitmentMenuItem.Enabled = allCharacters.Any(character =>
                    GetChecklistStepsToReset(character, CompletionScope.Recruitment).Any());
                resetPartialCharacterClearMenuItem.Enabled = allCharacters.Any(character =>
                    GetChecklistStepsToReset(character, CompletionScope.CharacterClear).Any());
            };
        }

        private void UpdateProgressResetMenuText()
        {
            resetRecruitmentMenuItem.Text = T(ResetRecruitmentTitle) + "…";
            resetPartialCharacterClearMenuItem.Text = T(ResetPartialCharacterClearTitle) + "…";
        }

        private static IEnumerable<CharacterRequirement> GetChecklistStepsToReset(Character character, CompletionScope scope)
        {
            var steps = GetCompletionScopeRequirements(character, scope);
            if (scope == CompletionScope.CharacterClear && CharacterRequirement.SectionComplete(steps))
                return Enumerable.Empty<CharacterRequirement>();
            return steps.Where(step => step.IsDone);
        }

        private void ResetChecklistProgress(CompletionScope scope)
        {
            var changes = allCharacters.Select(character => new
            {
                Character = character,
                WasCompleted = character.IsCompleted,
                CheckedSteps = GetChecklistStepsToReset(character, scope).ToList()
            }).Where(change => change.CheckedSteps.Count > 0).ToList();
            if (changes.Count == 0) return;

            bool isRecruitment = scope == CompletionScope.Recruitment;
            string message = Text + Environment.NewLine + Environment.NewLine + T(isRecruitment
                ? "Clear every recruitment checkmark in the current profile? Characters who start recruited will stay recruited. Character Clear and CG or event progress will be kept."
                : "Clear checkmarks from every unfinished Character Clear in the current profile? Completed Character Clears, recruitment, and CG or event progress will be kept.");
            if (ShowMessageDialog(message, T(isRecruitment ? ResetRecruitmentTitle : ResetPartialCharacterClearTitle),
                MessageBoxIcon.Warning, T("Reset")) != DialogResult.OK)
                return;

            foreach (var change in changes)
            {
                foreach (var step in change.CheckedSteps) step.IsDone = false;
                change.Character.IsCompleted = change.Character.StartsCompleted || ApplicableSectionsComplete(change.Character);
            }

            try
            {
                WriteProgress();
            }
            catch (Exception ex)
            {
                foreach (var change in changes)
                {
                    foreach (var step in change.CheckedSteps) step.IsDone = true;
                    change.Character.IsCompleted = change.WasCompleted;
                }
                ShowErrorDialog("Could not save progress: " + ex.Message, "Save Error");
                return;
            }

            var selectedChange = changes.FirstOrDefault(change => ReferenceEquals(change.Character, selectedCharacter));
            if (selectedChange != null)
            {
                isApplyingBulkCompletion = true;
                try
                {
                    foreach (var checkBox in GetDetailCheckBoxes())
                        if (checkBox.Tag is CharacterRequirement step && selectedChange.CheckedSteps.Contains(step))
                            checkBox.Checked = false;
                }
                finally { isApplyingBulkCompletion = false; }
                UpdateCharacterCompletionFromRequirements(selectedCharacter);
            }
            UpdateCharacterGalleryAfterProgressChange(refreshAllTileImages: true);
        }

        private IEnumerable<CheckBox> GetDetailCheckBoxes()
        {
            return FlowLayoutPanelDetails.Controls.OfType<Panel>()
                .SelectMany(section => section.Controls.OfType<Panel>())
                .SelectMany(body => body.Controls.OfType<CheckBox>());
        }
    }
}
