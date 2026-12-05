using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker.Gallery;

namespace AliceSoftCharacterCompletionTracker
{
    public partial class Form1
    {
        private static readonly CompletionScope[] AdvancedScopes =
        {
            CompletionScope.All, CompletionScope.Recruitment, CompletionScope.CharacterClear, CompletionScope.CG
        };

        private static readonly AdvancedCompletionState[] AdvancedStates =
        {
            AdvancedCompletionState.NotStarted, AdvancedCompletionState.InProgress,
            AdvancedCompletionState.Completed, AdvancedCompletionState.NotApplicable
        };

        private SingleClickButton quickStatusButton, quickScopeButton;
        private Button advancedStatusFilterButton;
        private Label quickStatusLabel, quickScopeLabel;
        private ContextMenuStrip quickCompletionPopup;
        private ToolStripDropDown advancedCompletionPopup;

        private readonly Timer quickFilterHoverTimer = new Timer { Interval = 100 };
        private readonly ThemeToolTip quickFilterHint = new ThemeToolTip { ShowAlways = true };
        private readonly System.Diagnostics.Stopwatch quickFilterHover = new System.Diagnostics.Stopwatch();
        private bool quickFilterHintShown;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        private void InitializeQuickFilterHint()
        {
            quickFilterHoverTimer.Tick += (sender, args) => CheckQuickFilterHover(Cursor.Position);
            Deactivate += (sender, args) => HideQuickFilterHint();
            PanelStatusFilter.Disposed += (sender, args) =>
            {
                quickFilterHoverTimer.Dispose();
                quickFilterHint.Dispose();
            };
        }

        private void UpdateQuickFilterHint()
        {
            HideQuickFilterHint();
            quickFilterHoverTimer.Enabled = galleryFilters.HasAdvancedCompletionConditions;
        }

        private void CheckQuickFilterHover(Point cursor)
        {
            var quickButtons = new Rectangle(0, 0, quickScopeButton.Right, PanelStatusFilter.ClientSize.Height);
            if (anchorFilterMouseHook != null || !PanelStatusFilter.Visible || !PanelStatusFilter.IsHandleCreated ||
                !quickButtons.Contains(PanelStatusFilter.PointToClient(cursor)) ||
                WindowFromPoint(cursor) != PanelStatusFilter.Handle)
            {
                HideQuickFilterHint();
                return;
            }

            // Native tooltip tracking cannot hover a disabled child control. Use the
            // visible parent strip as the tooltip owner while leaving the radios disabled.
            if (!quickFilterHover.IsRunning) quickFilterHover.Start();
            if (quickFilterHintShown || quickFilterHover.ElapsedMilliseconds < uiToolTip.InitialDelay) return;

            quickFilterHintShown = true;
            quickFilterHint.Show(
                string.Format(T("Advanced conditions are active. Open the … menu and choose “{0}” to re-enable the quick filters."), T("Reset filters")),
                PanelStatusFilter, 0, PanelStatusFilter.Height + 3, uiToolTip.AutoPopDelay);
        }

        private void HideQuickFilterHint()
        {
            quickFilterHover.Reset();
            if (!quickFilterHintShown) return;

            quickFilterHintShown = false;
            quickFilterHint.Hide(PanelStatusFilter);
        }

        private void CreateQuickCompletionFilters()
        {
            quickStatusLabel = new Label { TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            quickScopeLabel = new Label { TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
            quickStatusButton = CreateQuickCompletionButton("QuickStatusButton", 1);
            quickScopeButton = CreateQuickCompletionButton("QuickScopeButton", 2);
            PanelStatusFilter.Controls.AddRange(new Control[] { quickStatusLabel, quickScopeLabel, quickStatusButton, quickScopeButton });
        }

        private SingleClickButton CreateQuickCompletionButton(string name, int tabIndex)
        {
            var button = new SingleClickButton
            {
                Name = name, TabIndex = tabIndex, TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false, Padding = new Padding(1, 0, 11, 0), AutoEllipsis = true,
                SingleLineCaption = true, DrawDropDownArrow = true
            };
            button.Click += (sender, args) => ToggleQuickCompletionPopup(button);
            return button;
        }

        private void LayoutStatusFilters()
        {
            const int labelGap = 2;
            const int groupGap = 4;
            int height = PanelStatusFilter.ClientSize.Height;
            int statusLabelWidth = TextRenderer.MeasureText(quickStatusLabel.Text, quickStatusLabel.Font).Width;
            int scopeLabelWidth = TextRenderer.MeasureText(quickScopeLabel.Text, quickScopeLabel.Font).Width;
            int available = PanelStatusFilter.ClientSize.Width - height - statusLabelWidth - scopeLabelWidth - 2 * (labelGap + groupGap);
            if (available < 2) return;

            int StatusTextWidth(string text) => TextRenderer.MeasureText(text, quickStatusButton.Font).Width;
            int ScopeTextWidth(string text) => TextRenderer.MeasureText(text, quickScopeButton.Font).Width;
            int statusPreferred = AdvancedStates.Select(state => GetQuickStatusLabel(state)).Append(GetQuickStatusLabel(null))
                .Max(StatusTextWidth) + quickStatusButton.Padding.Horizontal;
            int scopePreferred = AdvancedScopes.Select(GetQuickScopeButtonLabel).Max(ScopeTextWidth) + quickScopeButton.Padding.Horizontal;
            int preferredTotal = statusPreferred + scopePreferred;
            int statusWidth = available >= preferredTotal
                ? statusPreferred + (available - preferredTotal) / 2
                : Math.Max(1, available * statusPreferred / preferredTotal);

            quickStatusLabel.SetBounds(0, 0, statusLabelWidth, height);
            quickStatusButton.SetBounds(quickStatusLabel.Right + labelGap, 0, statusWidth, height);
            quickScopeLabel.SetBounds(quickStatusButton.Right + groupGap, 0, scopeLabelWidth, height);
            quickScopeButton.SetBounds(quickScopeLabel.Right + labelGap, 0, available - statusWidth, height);
            advancedStatusFilterButton.SetBounds(quickScopeButton.Right + groupGap, 0, height, height);
        }

        private void UpdateStatusFilterAppearance()
        {
            bool enabled = !galleryFilters.HasAdvancedCompletionConditions;
            quickStatusLabel.Text = T("Filter status");
            quickScopeLabel.Text = T("Filter scope");
            quickStatusLabel.ForeColor = quickScopeLabel.ForeColor = darkTheme
                ? (enabled ? Color.FromArgb(229, 235, 243) : Color.FromArgb(163, 177, 195))
                : (enabled ? Color.FromArgb(48, 60, 66) : SystemColors.GrayText);
            quickStatusButton.Text = GetQuickStatusLabel(galleryFilters.QuickCompletionStatus);
            quickScopeButton.Text = GetQuickScopeButtonLabel(galleryFilters.QuickCompletionScope);
            quickStatusButton.AccessibleName = quickStatusLabel.Text + " — " + quickStatusButton.Text;
            quickScopeButton.AccessibleName = quickScopeLabel.Text + " — " + GetAdvancedScopeLabel(galleryFilters.QuickCompletionScope);
            uiToolTip?.SetToolTip(quickScopeButton, galleryFilters.QuickCompletionScope == CompletionScope.CharacterClear ? GetAdvancedScopeLabel(galleryFilters.QuickCompletionScope) : "");
            foreach (var button in new[] { quickStatusButton, quickScopeButton })
            {
                if (darkTheme)
                {
                    button.FlatStyle = FlatStyle.Flat;
                    button.UseVisualStyleBackColor = false;
                    button.BackColor = enabled ? Color.FromArgb(23, 28, 35) : Color.FromArgb(38, 45, 54);
                    button.ForeColor = Color.FromArgb(229, 235, 243);
                    button.FlatAppearance.BorderColor = DarkControlBorder;
                    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(54, 68, 87);
                }
                else
                {
                    StyleAdvancedFilterChoice(button, false);
                    button.BackColor = enabled ? Color.White : Color.FromArgb(232, 236, 240);
                }
                button.Enabled = enabled;
            }
            UpdateQuickFilterHint();
            StyleAdvancedFilterButton();
        }

        private string GetQuickScopeButtonLabel(CompletionScope scope)
        {
            return scope == CompletionScope.CharacterClear ? "CL" : GetAdvancedScopeLabel(scope);
        }

        private string GetQuickStatusLabel(AdvancedCompletionState? state)
        {
            return state.HasValue ? GetAdvancedStateLabel(state.Value) : T("All");
        }

        private void ToggleQuickCompletionPopup(Button anchor)
        {
            if (!anchor.Enabled) return;
            if (quickCompletionPopup?.Visible == true && quickCompletionPopup.SourceControl == anchor)
            {
                quickCompletionPopup.Close();
                return;
            }

            CloseFilterPopups();
            var popup = new ContextMenuStrip { AutoClose = false, Renderer = CreateAppMenuCheckRenderer() };
            quickCompletionPopup = popup;
            popup.Closed += (sender, args) =>
            {
                quickCompletionPopup = null;
                BeginInvoke(new Action(popup.Dispose));
            };

            void AddChoice(string label, bool selected, Action apply)
            {
                var item = new ToolStripMenuItem(label) { Checked = selected };
                item.Click += (sender, args) =>
                {
                    popup.Close();
                    apply();
                    UpdateStatusFilterAppearance();
                    UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false);
                };
                popup.Items.Add(item);
            }

            if (anchor == quickStatusButton)
            {
                AddChoice(GetQuickStatusLabel(null), !galleryFilters.QuickCompletionStatus.HasValue, () => galleryFilters.QuickCompletionStatus = null);
                foreach (var state in AdvancedStates.Where(state => state != AdvancedCompletionState.NotApplicable || galleryFilters.QuickCompletionScope != CompletionScope.All))
                    AddChoice(GetQuickStatusLabel(state), galleryFilters.QuickCompletionStatus == state, () => galleryFilters.QuickCompletionStatus = state);
            }
            else
            {
                foreach (var scope in AdvancedScopes)
                    AddChoice(GetAdvancedScopeLabel(scope), galleryFilters.QuickCompletionScope == scope, () =>
                    {
                        galleryFilters.QuickCompletionScope = scope;
                        if (scope == CompletionScope.All && galleryFilters.QuickCompletionStatus == AdvancedCompletionState.NotApplicable)
                            galleryFilters.QuickCompletionStatus = null;
                    });
            }

            if (darkTheme) ApplyMenuInk(popup.Items);
            ShowFilterPopup(popup, anchor);
            StartFilterPopupMonitor();
        }

        private string GetAdvancedScopeLabel(CompletionScope scope)
        {
            return scope == CompletionScope.All ? T("Overall") : GetCompletionScopeLabel(scope);
        }

        private string GetAdvancedStateLabel(AdvancedCompletionState state)
        {
            switch (state)
            {
                case AdvancedCompletionState.NotStarted: return T("Not Started");
                case AdvancedCompletionState.InProgress: return T("In Progress");
                case AdvancedCompletionState.Completed: return T("Completed");
                default: return "N/D";
            }
        }

        private string GetAdvancedCompletionSummary()
        {
            if (!galleryFilters.HasAdvancedCompletionConditions) return T("No advanced conditions");
            var conditions = AdvancedScopes.Where(galleryFilters.AdvancedCompletionConditions.ContainsKey).Select(scope =>
            {
                var states = AdvancedStates.Where(state => (galleryFilters.AdvancedCompletionConditions[scope] & state) != 0)
                    .Select(GetAdvancedStateLabel).ToArray();
                string joined = string.Join(T(" or "), states);
                return GetAdvancedScopeLabel(scope) + " — " + (states.Length == 1 ? joined : "(" + joined + ")");
            });

            return string.Join(galleryFilters.MatchAnyAdvancedCondition ? T(" or ") : T(" and "), conditions);
        }

        private void StyleAdvancedFilterButton()
        {
            if (advancedStatusFilterButton == null) return;

            StyleAdvancedFilterChoice(advancedStatusFilterButton, galleryFilters.HasAdvancedCompletionConditions, darkTheme);
            uiToolTip?.SetToolTip(advancedStatusFilterButton, galleryFilters.HasAdvancedCompletionConditions
                ? GetAdvancedCompletionSummary()
                : T("Advanced completion filters"));
        }

        private static void StyleAdvancedFilterChoice(ButtonBase button, bool selected, bool dark = false)
        {
            Color blue = Color.FromArgb(49, 112, 181);
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            Color background = selected ? blue : Color.White;
            Color foreground = selected ? Color.White : Color.FromArgb(48, 60, 66);
            button.BackColor = dark ? ThemePalette.Surface(background) : background;
            button.ForeColor = dark ? ThemePalette.Ink(foreground) : foreground;
            button.FlatAppearance.BorderColor = dark ? DarkControlBorder
                : selected ? blue : Color.FromArgb(213, 222, 226);
            button.FlatAppearance.CheckedBackColor = dark ? Color.FromArgb(70, 88, 112) : button.BackColor;
            button.FlatAppearance.MouseOverBackColor = dark ? Color.FromArgb(54, 68, 87)
                : selected ? Color.FromArgb(42, 96, 154) : Color.FromArgb(239, 246, 255);
            button.FlatAppearance.MouseDownBackColor = dark ? Color.FromArgb(70, 88, 112)
                : selected ? Color.FromArgb(33, 79, 128) : Color.FromArgb(221, 235, 250);
        }

        private void ToggleAdvancedCompletionPopup()
        {
            if (advancedCompletionPopup?.Visible == true)
            {
                advancedCompletionPopup.Close();
                return;
            }

            CloseFilterPopups();
            ShowAdvancedCompletionPopup();
        }

        private void ShowAdvancedCompletionPopup()
        {
            const int width = 424;
            const int contentWidth = width - 20;
            Color text = Color.FromArgb(48, 60, 66);
            var content = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 5, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(width, 0), Padding = new Padding(9), BackColor = Color.FromArgb(246, 248, 251),
                ForeColor = text, Font = PanelStatusFilter.Font
            };
            var popup = CreateFilterPopup(content, darkTheme);
            var host = popup.Items[0];

            var summary = new Label
            {
                AutoSize = true, MaximumSize = new Size(contentWidth, 0), MinimumSize = new Size(contentWidth, 30),
                Padding = new Padding(7, 4, 7, 4), Margin = new Padding(0, 0, 0, 8), TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.FromArgb(225, 236, 248), UseMnemonic = false
            };
            content.Controls.Add(summary, 0, 0);

            var mode = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Size = new Size(contentWidth, 32), Margin = new Padding(0, 0, 0, 8) };
            mode.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            mode.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var all = new SingleClickStatusButton
            {
                Name = "MatchAllAdvancedConditions", Text = T("All conditions"), Appearance = Appearance.Button,
                Checked = !galleryFilters.MatchAnyAdvancedCondition, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Margin = Padding.Empty
            };
            var any = new SingleClickStatusButton
            {
                Name = "MatchAnyAdvancedCondition", Text = T("At least one condition"), Appearance = Appearance.Button,
                Checked = galleryFilters.MatchAnyAdvancedCondition, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Margin = Padding.Empty
            };
            mode.Controls.Add(all, 0, 0);
            mode.Controls.Add(any, 1, 0);
            content.Controls.Add(mode, 0, 1);

            var grid = new TableLayoutPanel
            {
                ColumnCount = 5, RowCount = 5, Size = new Size(contentWidth, 136),
                Padding = new Padding(5, 3, 5, 3), Margin = new Padding(0, 0, 0, 8), BackColor = Color.White
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
            for (int i = 0; i < AdvancedStates.Length; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            for (int i = 0; i < AdvancedScopes.Length; i++)
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            for (int i = 0; i < AdvancedStates.Length; i++)
                grid.Controls.Add(new Label
                {
                    Text = GetAdvancedStateLabel(AdvancedStates[i]), TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill, Margin = Padding.Empty, UseMnemonic = false
                }, i + 1, 0);

            bool resetting = false;
            var checkBoxes = new Dictionary<ModernCheckBox, (CompletionScope Scope, AdvancedCompletionState State)>();
            var scopesWithNotApplicable = new HashSet<CompletionScope>(AdvancedScopes.Where(scope =>
                GalleryFilters.HasNotApplicableCompletionState(allCharacters, scope)));
            for (int row = 0; row < AdvancedScopes.Length; row++)
            {
                CompletionScope scope = AdvancedScopes[row];
                string sectionName = GetAdvancedScopeLabel(scope);
                var sectionLabel = new Label
                {
                    Text = sectionName, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill,
                    Margin = Padding.Empty, UseMnemonic = false
                };
                if (scope == CompletionScope.All)
                    uiToolTip?.SetToolTip(sectionLabel,
                        T("Overall follows the gallery status. N/D finds characters with no applicable checklist.") +
                        Environment.NewLine + Environment.NewLine +
                        string.Format(T("With “{0}”, selecting “{1}” in {2} and “{3}” in {4} matches only characters who start recruited, have other objectives, and have no checkmarks yet. Recruiting a character during play counts as progress."),
                            T("All conditions"), GetAdvancedStateLabel(AdvancedCompletionState.NotStarted), sectionName,
                            GetAdvancedStateLabel(AdvancedCompletionState.Completed),
                            GetAdvancedScopeLabel(CompletionScope.Recruitment)));
                grid.Controls.Add(sectionLabel, 0, row + 1);
                for (int column = 0; column < AdvancedStates.Length; column++)
                {
                    AdvancedCompletionState state = AdvancedStates[column];
                    var checkBox = new ModernCheckBox
                    {
                        Size = new Size(20, 22), Anchor = AnchorStyles.None, Margin = Padding.Empty,
                        AccessibleName = sectionName + " — " + GetAdvancedStateLabel(state),
                        UseDarkPalette = () => darkTheme,
                        Checked = galleryFilters.AdvancedCompletionConditions.TryGetValue(scope, out var selected) && (selected & state) != 0
                    };
                    checkBox.CheckedChanged += (sender, args) =>
                    {
                        galleryFilters.AdvancedCompletionConditions.TryGetValue(scope, out var current);
                        current = checkBox.Checked ? current | state : current & ~state;
                        if (current == 0) galleryFilters.AdvancedCompletionConditions.Remove(scope);
                        else galleryFilters.AdvancedCompletionConditions[scope] = current;
                        ApplyConditions();
                    };
                    checkBoxes.Add(checkBox, (scope, state));
                    grid.Controls.Add(checkBox, column + 1, row + 1);
                }
            }
            content.Controls.Add(grid, 0, 2);

            var reset = new SingleClickButton
            {
                Name = "ResetAdvancedCompletionFilters", Text = T("Reset filters"),
                Size = new Size(contentWidth, 30), Margin = new Padding(0, 0, 0, 7)
            };
            StyleAdvancedFilterChoice(reset, false);
            content.Controls.Add(reset, 0, 3);
            string clearScope = GetAdvancedScopeLabel(CompletionScope.CharacterClear);
            string cgScope = GetAdvancedScopeLabel(CompletionScope.CG);
            string paragraphBreak = Environment.NewLine + Environment.NewLine;
            content.Controls.Add(new Label
            {
                Text = T("States in one row are alternatives. The match mode combines rows.") + paragraphBreak +
                    string.Format(T("For example, with “All conditions”, the filter shows characters with {0} completed and {1} either not started or in progress."),
                        clearScope, cgScope) + " " +
                    string.Format(T("In this example, tick “{2}” in {0}, and both “{3}” and “{4}” in {1}."),
                        clearScope, cgScope, GetAdvancedStateLabel(AdvancedCompletionState.Completed),
                        GetAdvancedStateLabel(AdvancedCompletionState.NotStarted),
                        GetAdvancedStateLabel(AdvancedCompletionState.InProgress)) + paragraphBreak +
                    T("N/D is available when at least one character in the profile has no applicable checklist for that category. Starting recruits count as completed for recruitment."),
                AutoSize = true, MaximumSize = new Size(contentWidth, 0), Margin = Padding.Empty, UseMnemonic = false
            }, 0, 4);

            void UpdatePopup()
            {
                summary.Text = GetAdvancedCompletionSummary();
                bool matchAny = galleryFilters.MatchAnyAdvancedCondition;
                var forcedCompletions = allCharacters.Where(character => character.StartsCompleted).ToList();
                if (!matchAny && !galleryFilters.CanMatchAllAdvancedConditions(forcedCompletions))
                    summary.Text += Environment.NewLine + T("These conditions cannot be met together.");
                foreach (var cell in checkBoxes)
                {
                    var scope = cell.Value.Scope;
                    var state = cell.Value.State;
                    bool available = state != AdvancedCompletionState.NotApplicable || scopesWithNotApplicable.Contains(scope);
                    cell.Key.Enabled = cell.Key.Checked || (available &&
                        (matchAny || galleryFilters.CanMatchAllAdvancedConditions(forcedCompletions, scope, state)));
                }
                StyleAdvancedFilterChoice(all, all.Checked);
                StyleAdvancedFilterChoice(any, any.Checked);
                if (darkTheme)
                {
                    ThemeControlTree(all);
                    ThemeControlTree(any);
                }
                content.PerformLayout();
                host.Size = content.GetPreferredSize(new Size(width, 0));
                PositionFilterPopup(popup, advancedStatusFilterButton);
            }
            void ApplyConditions()
            {
                if (resetting) return;
                UpdatePopup();
                UpdateStatusFilterAppearance();
                UpdateCharacterGalleryAfterProgressChange(refreshTileImages: false);
            }
            all.CheckedChanged += (sender, args) => { if (all.Checked) { galleryFilters.MatchAnyAdvancedCondition = false; ApplyConditions(); } };
            any.CheckedChanged += (sender, args) => { if (any.Checked) { galleryFilters.MatchAnyAdvancedCondition = true; ApplyConditions(); } };
            reset.Click += (sender, args) =>
            {
                resetting = true;
                foreach (var checkBox in checkBoxes.Keys) checkBox.Checked = false;
                galleryFilters.AdvancedCompletionConditions.Clear();
                galleryFilters.MatchAnyAdvancedCondition = false;
                all.Checked = true;
                resetting = false;
                ApplyConditions();
            };

            void CloseOnEscape(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Escape) return;
                e.SuppressKeyPress = true;
                popup.Close();
            }
            popup.KeyDown += CloseOnEscape;
            all.KeyDown += CloseOnEscape;
            any.KeyDown += CloseOnEscape;
            reset.KeyDown += CloseOnEscape;
            foreach (var checkBox in checkBoxes.Keys) checkBox.KeyDown += CloseOnEscape;

            advancedCompletionPopup = popup;
            popup.Closed += (sender, args) =>
            {
                advancedCompletionPopup = null;
                BeginInvoke(new Action(popup.Dispose));
            };
            if (darkTheme)
            {
                ThemeControlTree(popup);
                ThemeControlTree(content);
            }
            UpdatePopup();
            ShowFilterPopup(popup, advancedStatusFilterButton);
            StartFilterPopupMonitor();
            (galleryFilters.MatchAnyAdvancedCondition ? any : all).Focus();
        }
    }
}
