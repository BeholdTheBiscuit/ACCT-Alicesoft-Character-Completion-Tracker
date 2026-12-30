using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker.Gallery;
using static AliceSoftCharacterCompletionTracker.Gallery.CharacterCompletion;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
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
            resetRecruitmentMenuItem.Text = GetChecklistResetTitle(CompletionScope.Recruitment) + "…";
            resetPartialCharacterClearMenuItem.Text = GetChecklistResetTitle(CompletionScope.CharacterClear) + "…";
        }

        private string GetChecklistResetTitle(CompletionScope scope) =>
            string.Format(T(scope == CompletionScope.Recruitment ? "Reset “{0}”" : "Reset unfinished “{0}”"),
                GetCompletionScopeLabel(scope));

        private static IEnumerable<CharacterRequirement> GetChecklistStepsToReset(Character character, CompletionScope scope)
        {
            var steps = GetCompletionScopeRequirements(character, scope);
            if (scope != CompletionScope.Recruitment && CharacterRequirement.SectionComplete(steps))
                return Enumerable.Empty<CharacterRequirement>();

            return steps.Where(step => step.IsDone);
        }

        private void ResetChecklistProgress(CompletionScope scope)
        {
            var selected = allCharacters.SelectMany(character => GetChecklistStepsToReset(character, scope)
                .Select(step => (Character: character, Step: step))).ToList();
            if (selected.Count == 0) return;
            var affected = selected.SelectMany(member => ChecklistMembers(member.Character, member.Step)).Distinct().ToList();
            var previousSteps = affected.ToDictionary(member => member.Step, member => (member.Step.ManuallyDone, member.Step.PreservedAfterRunReset));
            var previousCompletion = affected.Select(member => member.Character).Distinct()
                .ToDictionary(character => character, character => character.IsCompleted);

            bool isRecruitment = scope == CompletionScope.Recruitment;
            var otherScope = isRecruitment ? CompletionScope.CharacterClear : CompletionScope.Recruitment;
            string message = string.Format(T(isRecruitment
                    ? "Clear all checkmarks in “{0}”? Characters who start recruited will stay recruited. Progress in “{1}” and “{2}” will be kept."
                    : "Clear checkmarks in every unfinished “{0}” checklist? Finished checklists and progress in “{1}” and “{2}” will be kept."),
                GetCompletionScopeLabel(scope), GetCompletionScopeLabel(otherScope), GetCompletionScopeLabel(CompletionScope.CG));
            if (affected.Count > selected.Count)
                message += Environment.NewLine + Environment.NewLine + T("Shared checkmarks will also be cleared in their linked checklists.");
            using (var dialog = CreateResetConfirmationDialog(
                GetChecklistResetTitle(scope), Text, message))
            {
                if (ShowWithAnchorOwner(owner => dialog.ShowDialog(owner)) != DialogResult.OK)
                    return;
            }

            foreach (var member in affected)
            {
                member.Step.IsDone = false;
                member.Step.PreservedAfterRunReset = false;
            }
            foreach (var character in previousCompletion.Keys)
                character.IsCompleted = character.StartsCompleted || ApplicableSectionsComplete(character);

            try
            {
                WriteProgress();
            }
            catch (Exception ex)
            {
                foreach (var previous in previousSteps)
                {
                    previous.Key.IsDone = previous.Value.ManuallyDone;
                    previous.Key.PreservedAfterRunReset = previous.Value.PreservedAfterRunReset;
                }
                foreach (var previous in previousCompletion) previous.Key.IsCompleted = previous.Value;
                ShowErrorDialog(T("Could not save progress:") + " " + ex.Message, T("Save Error"));
                return;
            }

            if (selectedCharacter != null && previousCompletion.ContainsKey(selectedCharacter))
            {
                RefreshLinkedChecklistControls(affected.Select(member => member.Step));
                UpdateCharacterCompletionFromRequirements(selectedCharacter);
            }
            UpdateCharacterGalleryAfterProgressChange(refreshAllTileImages: true);
        }

        private Form CreateResetConfirmationDialog(string title, string profile, string message)
        {
            const int dialogWidth = 400;
            const int padding = 20;
            const int contentWidth = dialogWidth - 2 * padding;
            var dialog = CreateCompactDialog(title);
            var headingFont = interfaceFonts.Get(dialog.Font.SizeInPoints, FontStyle.Bold);
            var heading = new Label
            {
                AutoEllipsis = true,
                UseMnemonic = false,
                Text = profile,
                Font = headingFont,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(padding, 16),
                Size = new Size(contentWidth, 28)
            };
            int messageHeight = TextRenderer.MeasureText(message, dialog.Font, new Size(contentWidth, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 4;
            var description = new Label
            {
                UseMnemonic = false,
                Text = message,
                Location = new Point(padding, heading.Bottom + 8),
                Size = new Size(contentWidth, messageHeight)
            };
            int buttonTop = description.Bottom + 12;
            var cancelButton = new Button
            {
                Text = T("Cancel"),
                DialogResult = DialogResult.Cancel,
                Size = new Size(86, 28),
                Location = new Point(dialogWidth - padding - 86, buttonTop)
            };
            var resetButton = new Button
            {
                Text = T("Reset"),
                DialogResult = DialogResult.OK,
                Size = cancelButton.Size,
                Location = new Point(cancelButton.Left - cancelButton.Width - 8, buttonTop)
            };
            dialog.BodySize = new Size(dialogWidth, cancelButton.Bottom + 13);
            dialog.Body.Controls.AddRange(new Control[] { heading, description, cancelButton, resetButton });
            dialog.AcceptButton = cancelButton;
            dialog.CancelButton = cancelButton;
            dialog.ActiveControl = cancelButton;
            ApplyReportDialogTheme(dialog, cancelButton, resetButton);
            return dialog;
        }

        private IEnumerable<CheckBox> GetDetailCheckBoxes()
        {
            return FlowLayoutPanelDetails.Controls.OfType<Panel>()
                .SelectMany(section => section.Controls.OfType<Panel>())
                .SelectMany(body => body.Controls.OfType<CheckBox>());
        }
    }
}
