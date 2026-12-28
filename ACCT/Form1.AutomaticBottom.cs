using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker.Gallery;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private static readonly CompletionScope[] AutomaticBottomScopes =
            { CompletionScope.Recruitment, CompletionScope.CharacterClear, CompletionScope.CG };
        private const AdvancedCompletionState AutomaticBottomStates =
            AdvancedCompletionState.Completed | AdvancedCompletionState.NotApplicable;
        private readonly Dictionary<CompletionScope, AdvancedCompletionState> automaticBottomConditions =
            new Dictionary<CompletionScope, AdvancedCompletionState>();
        private ToolStripMenuItem automaticBottomMenu;
        private ToolStripMenuItem clearAutomaticBottomItem;
        private bool dimAutomaticallySortedPortraits;
        private bool dimManuallySortedPortraits;

        private void CreateAutomaticBottomMenu()
        {
            automaticBottomMenu = new ToolStripMenuItem();
            foreach (var scope in AutomaticBottomScopes)
            {
                if (automaticBottomMenu.DropDownItems.Count > 0) automaticBottomMenu.DropDownItems.Add(new ToolStripSeparator());
                foreach (var state in new[] { AdvancedCompletionState.Completed, AdvancedCompletionState.NotApplicable })
                {
                    var item = new ToolStripMenuItem { Tag = (Scope: scope, State: state) };
                    item.Click += (sender, args) =>
                    {
                        automaticBottomConditions.TryGetValue(scope, out var current);
                        var next = current ^ state;
                        if (next == 0) automaticBottomConditions.Remove(scope);
                        else automaticBottomConditions[scope] = next;
                        ApplyAutomaticBottomRule();
                    };
                    automaticBottomMenu.DropDownItems.Add(item);
                }
            }
            clearAutomaticBottomItem = new ToolStripMenuItem();
            clearAutomaticBottomItem.Click += (sender, args) =>
            {
                automaticBottomConditions.Clear();
                ApplyAutomaticBottomRule();
            };
            automaticBottomMenu.DropDownItems.Add(new ToolStripSeparator());
            automaticBottomMenu.DropDownItems.Add(clearAutomaticBottomItem);
            sortingMenuItem.DropDownItems.Add(automaticBottomMenu);
        }

        private void UpdateAutomaticBottomMenu()
        {
            automaticBottomMenu.Text = T("Automatically send to bottom");
            automaticBottomMenu.ToolTipText = T("Match any selected category and state.");
            automaticBottomMenu.Checked = automaticBottomConditions.Count > 0;
            clearAutomaticBottomItem.Text = T("Clear automatic rule");
            clearAutomaticBottomItem.Enabled = automaticBottomMenu.Checked;
            foreach (var item in automaticBottomMenu.DropDownItems.OfType<ToolStripMenuItem>())
            {
                if (!(item.Tag is ValueTuple<CompletionScope, AdvancedCompletionState> condition)) continue;
                item.Text = GetCompletionScopeLabel(condition.Item1) + " — " + GetAdvancedStateLabel(condition.Item2);
                item.Checked = automaticBottomConditions.TryGetValue(condition.Item1, out var states) &&
                    (states & condition.Item2) != 0;
            }
        }

        private void ApplyAutomaticBottomRule()
        {
            UpdateAutomaticBottomMenu();
            UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false);
            SaveGameSelection();
        }

        private bool ShouldDimPortrait(Character character) =>
            (dimAutomaticallySortedPortraits || dimManuallySortedPortraits) &&
            !hideProgressOverlays && !character.IsCompleted && !IsFavorite(character.Name) &&
            (IsSentToBottom(character.Name)
                ? dimManuallySortedPortraits
                : dimAutomaticallySortedPortraits && GallerySorting.MatchesAutomaticBottomRule(character, automaticBottomConditions));

        private void LoadAutomaticBottomSettings(Dictionary<string, string> settings)
        {
            foreach (var scope in AutomaticBottomScopes)
                if (settings.TryGetValue("AutomaticBottom" + scope, out string value) &&
                    Enum.TryParse(value, out AdvancedCompletionState states) &&
                    states != 0 && (states & ~AutomaticBottomStates) == 0)
                    automaticBottomConditions[scope] = states;
            dimAutomaticallySortedPortraits = settings.TryGetValue("DimAutomaticallySortedPortraits", out string saved) &&
                bool.TryParse(saved, out bool enabled) && enabled;
            dimManuallySortedPortraits = settings.TryGetValue("DimManuallySortedPortraits", out string manualSaved) &&
                bool.TryParse(manualSaved, out bool manualEnabled) && manualEnabled;
        }
    }
}
