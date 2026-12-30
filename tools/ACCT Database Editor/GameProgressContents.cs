using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    internal sealed class GameProgressContents : UserControl
    {
        private sealed class AddMenuButton : Button, IMessageFilter
        {
            private const int MouseDownMessage = 0x0201;
            private const int MouseDoubleClickMessage = 0x0203;
            private readonly ContextMenuStrip menu = new ContextMenuStrip { ShowImageMargin = false };

            public AddMenuButton()
            {
                ContextMenuStrip = menu;
                menu.Opened += (sender, args) => Application.AddMessageFilter(this);
                menu.Closing += (sender, args) =>
                {
                    // The click can reach WinForms' popup handler before our message filter.
                    // Keep the popup open over its own button so the click can close it once.
                    if (args.CloseReason == ToolStripDropDownCloseReason.AppClicked && IsHandleCreated &&
                        ClientRectangle.Contains(PointToClient(MousePosition)))
                        args.Cancel = true;
                };
                menu.Closed += (sender, args) => Application.RemoveMessageFilter(this);
                EnabledChanged += (sender, args) => { if (!Enabled) menu.Close(); };
                VisibleChanged += (sender, args) => { if (!Visible) menu.Close(); };
            }

            protected override void OnClick(EventArgs e)
            {
                base.OnClick(e);
                if (menu.Visible) menu.Close();
                else menu.Show(this, new Point(0, Height));
            }

            public bool PreFilterMessage(ref Message message)
            {
                // Consume the owner's click before the popup can dismiss itself and the button can reopen it.
                if (!menu.Visible || !IsHandleCreated || message.HWnd != Handle ||
                    (message.Msg != MouseDownMessage && message.Msg != MouseDoubleClickMessage)) return false;
                menu.Close();
                return true;
            }

            protected override void WndProc(ref Message message)
            {
                if (message.Msg == MouseDoubleClickMessage) message.Msg = MouseDownMessage;
                base.WndProc(ref message);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    Application.RemoveMessageFilter(this);
                    menu.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        private readonly List<GameProgressTab> tabs;
        private readonly Func<string, bool> hasLinkedReward;
        private readonly Func<string, int> lastLinkedFloor;
        private readonly Func<string, bool> isChoiceReward;
        private readonly Action<GameProgressContents, SimpleProgressObjective> editRewards;
        private GameProgressSection section;
        private List<SimpleProgressObjective> Objectives => section?.Objectives;
        private readonly Label sectionHeading = new Label
        {
            AutoSize = true, Dock = DockStyle.Fill, UseMnemonic = false, AccessibleName = "Contents section"
        };
        private readonly Button sectionCounter = new Button { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Button campaignCounter = new Button { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Button listSettings = new Button { Text = "List and filters…", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Button columnHeading = new Button { Text = "First column heading…", AutoSize = true };
        private readonly Button setupChoices = new Button { Text = "Edit choices…", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly Button numberSettings = new Button { Text = "Number settings…", AutoSize = true };
        private readonly Button setupBlockers = new Button { Text = "Blocked by…", AutoSize = true };
        private readonly Button historicalSummary = new Button { Text = "Historical summary…", AutoSize = true };
        private readonly ComboBox headerCounts = new ComboBox
        {
            AccessibleName = "Header counts", DropDownStyle = ComboBoxStyle.DropDownList, Width = 148
        };
        private readonly CheckBox showFloorCaption = new CheckBox { Text = "This run / floor", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly CheckBox excludeFromHeaderCounts = new CheckBox { Text = "Exclude from header counts", AutoSize = true };
        private readonly Label rosterLabel = new Label { Text = "Objectives", AutoSize = true };
        private readonly TextBox objectiveSearch = new TextBox
        {
            Dock = DockStyle.Fill, AccessibleName = "Search this section by name or badge"
        };
        private readonly TextBox counterLabel = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Counter label" };
        private readonly TextBox counterUnit = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Counter unit" };
        private readonly NumericUpDown counterTarget = new NumericUpDown
        {
            Width = 70, Maximum = int.MaxValue, AccessibleName = "Bar target"
        };
        private readonly Panel counterSettings = new Panel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        private readonly Button ticks = new Button { Text = "Ticks…", AutoSize = true };
        private readonly Label thresholdLabel = new Label { Text = "Threshold (0 = manual)", AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly NumericUpDown threshold = new NumericUpDown
        {
            Width = 70, Maximum = int.MaxValue, AccessibleName = "Milestone threshold"
        };
        private readonly ListBox list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Objectives" };
        private readonly TextBox title = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Objective title" };
        private readonly TextBox compactTitle = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Compact title" };
        private readonly TextBox source = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Category or source" };
        private readonly Label sourceLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
        private readonly ToolTip fieldTips = new ToolTip();
        private readonly TextBox acquisition = new TextBox { Dock = DockStyle.Fill, AccessibleName = "How to obtain" };
        private readonly TextBox description = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
            AccessibleName = "Objective description"
        };
        private readonly TextBox badges = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
            AccessibleName = "Objective badges"
        };
        private readonly TextBox warning = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
            AccessibleName = "Objective warning"
        };
        private readonly CheckBox ever = new CheckBox { Text = "Ever", AutoSize = true };
        private readonly CheckBox current = new CheckBox { Text = "This run", AutoSize = true };
        private readonly RadioButton inlineEver = new RadioButton { Text = "Ever", AutoSize = true };
        private readonly RadioButton inlineCurrent = new RadioButton { Text = "This run", AutoSize = true };
        private readonly CheckBox indent = new CheckBox { Text = "Indented", AutoSize = true };
        private readonly CheckBox checkboxBesideTitle = new CheckBox { Text = "Checkbox beside title", AutoSize = true };
        private readonly Button objectiveProgress = new Button { Text = "Add progress bar…", AutoSize = true };
        private readonly ComboBox prerequisite = new ComboBox
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Prerequisite"
        };
        private readonly ComboBox historicalMirror = new ComboBox
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Mirror “Ever” checkbox",
            DisplayMember = "Value"
        };
        private readonly ComboBox campaignEffect = new ComboBox
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Campaign clear effect"
        };
        private readonly Button remove = new Button { Text = "Remove", AutoSize = true };
        private readonly Button rewards = new Button { Text = "Reward links…", AutoSize = true };
        private readonly Button acquisitionSources = new Button { Text = "Obtained via…", AutoSize = true };
        private readonly Button counterLinks = new Button { Text = "Counter links…", AutoSize = true };
        private readonly Button checkboxGroup = new Button { Text = "Checkbox group…", AutoSize = true };
        private readonly FlowLayoutPanel objectiveActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty, AccessibleName = "Selected objective actions"
        };
        private readonly FlowLayoutPanel milestoneThreshold = new FlowLayoutPanel
        {
            AutoSize = true, Margin = Padding.Empty, WrapContents = false
        };
        private readonly AddMenuButton add = new AddMenuButton { Text = "Add…", AutoSize = true, AccessibleName = "Add objective" };
        private readonly Button moveUp = new Button { Text = "↑", Width = 27, AccessibleName = "Move objective up", Enabled = false };
        private readonly Button moveDown = new Button { Text = "↓", Width = 27, AccessibleName = "Move objective down", Enabled = false };
        private readonly Label status = new Label { AutoSize = true, Dock = DockStyle.Fill };
        private readonly TableLayoutPanel fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, RowCount = 11
        };
        private bool loading;
        private SimpleProgressObjective Selected => list.SelectedItem as SimpleProgressObjective;
        public event Action DraftChanged;
        internal static string ObjectiveCaption(GameProgressSection section, SimpleProgressObjective row)
        {
            if (!string.IsNullOrWhiteSpace(row.Title)) return row.Title;
            int index = section?.Objectives.IndexOf(row) ?? -1;
            if (index < 0) return row.ToString();
            int number = section.Objectives.Take(index).Count(objective => string.IsNullOrWhiteSpace(objective.Title)) + 1;
            return $"(untitled objective {number})";
        }

        public static bool ValidObjective(SimpleProgressObjective row) =>
            !string.IsNullOrWhiteSpace(row.Title) && (row.IsSetupChoice || row.IsInformation || row.TrackEver || row.TrackCurrentPlaythrough);
        public static bool ValidCounter(GameProgressSection section) => section.Counter == null ||
            section.Counter.Target > 0 || section.Counter.Ticks.Length > 0 ||
            section.Objectives.Any(row => row.Threshold > 0 && ValidObjective(row));

        public GameProgressContents(List<GameProgressTab> tabs,
            Func<string, bool> hasLinkedReward, Func<string, int> lastLinkedFloor, Func<string, bool> isChoiceReward,
            Action<GameProgressContents, SimpleProgressObjective> editRewards)
        {
            this.tabs = tabs;
            this.hasLinkedReward = hasLinkedReward;
            this.lastLinkedFloor = lastLinkedFloor;
            this.isChoiceReward = isChoiceReward;
            this.editRewards = editRewards;
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AccessibleName = "Game Progress contents";

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(sectionHeading, 0, 0);
            layout.SetColumnSpan(sectionHeading, 2);
            var counterArea = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
            var sectionActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
            headerCounts.Items.AddRange(new[] { "Automatic", "Ever (x/y)", "Ever and This run", "Ever, This run, total", "Ever only", "This run only" });
            sectionActions.Controls.AddRange(new Control[] { sectionCounter, columnHeading, listSettings, campaignCounter });
            var indicators = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
            indicators.Controls.AddRange(new Control[]
            {
                new Label { Text = "Header counts", AutoSize = true, Anchor = AnchorStyles.Left }, headerCounts, showFloorCaption
            });
            setupChoices.Click += (sender, args) => EditSetupChoices();
            numberSettings.Click += (sender, args) => EditNumberSettings();
            setupBlockers.Click += (sender, args) => EditSetupBlockers();
            historicalSummary.Click += (sender, args) => EditHistoricalSummary();
            headerCounts.SelectedIndexChanged += (sender, args) =>
            {
                if (loading || section == null) return;
                section.ShowEverCount = headerCounts.SelectedIndex == 1 || headerCounts.SelectedIndex == 4;
                section.ShowEverCountAsTotal = headerCounts.SelectedIndex == 4;
                section.ShowEverAndRunCounts = headerCounts.SelectedIndex == 2 || headerCounts.SelectedIndex == 3;
                section.ShowRunCountOnly = headerCounts.SelectedIndex == 5;
                section.IncludeHeaderTotal = headerCounts.SelectedIndex == 3;
                RefreshValidation();
                DraftChanged?.Invoke();
            };
            showFloorCaption.CheckedChanged += (sender, args) =>
            {
                if (loading || section == null) return;
                section.ShowFloorCaption = showFloorCaption.Checked;
                DraftChanged?.Invoke();
            };
            counterArea.Controls.Add(sectionActions);
            counterArea.Controls.Add(indicators);
            var counterFields = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Margin = Padding.Empty };
            counterFields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            counterFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
            counterFields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            counterFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            counterFields.Controls.Add(new Label { Text = "Label", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            counterFields.Controls.Add(counterLabel, 1, 0);
            counterFields.Controls.Add(new Label { Text = "Unit (Compact)", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 0);
            counterFields.Controls.Add(counterUnit, 3, 0);
            var goal = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
            var targetLabel = new Label { Text = "Bar fills at (0 = auto)", AutoSize = true, Anchor = AnchorStyles.Left };
            const string targetHelp = "With 0, the bar fills at the last tick or milestone, whichever is higher. " +
                "A higher value extends the bar. The bar still includes every tick and milestone.";
            fieldTips.SetToolTip(targetLabel, targetHelp);
            fieldTips.SetToolTip(counterTarget, targetHelp);
            counterTarget.AccessibleDescription = targetHelp;
            Disposed += (sender, args) => fieldTips.Dispose();
            goal.Controls.Add(targetLabel);
            goal.Controls.Add(counterTarget);
            goal.Controls.Add(ticks);
            counterFields.Controls.Add(goal, 0, 1);
            counterFields.SetColumnSpan(goal, 4);
            counterSettings.Controls.Add(counterFields);
            counterArea.Controls.Add(counterSettings);
            layout.Controls.Add(counterArea, 0, 1);
            layout.SetColumnSpan(counterArea, 2);
            var roster = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            roster.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            roster.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            roster.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            roster.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            roster.Controls.Add(rosterLabel, 0, 0);
            roster.Controls.Add(objectiveSearch, 0, 1);
            roster.Controls.Add(list, 0, 2);
            var rosterActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            rosterActions.Controls.AddRange(new Control[] { add, remove, moveUp, moveDown });
            roster.Controls.Add(rosterActions, 0, 3);
            layout.Controls.Add(roster, 0, 2);

            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Font.Height * 7 + 10));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Font.Height * 5 + 10));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, Font.Height * 5 + 10));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(new Label { Text = "Title", AutoSize = true }, 0, 0);
            fields.Controls.Add(title, 0, 1);
            var compactTitleEditor = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
            compactTitleEditor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            compactTitleEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            compactTitleEditor.Controls.Add(new Label { Text = "Compact title (optional)", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            compactTitleEditor.Controls.Add(compactTitle, 1, 0);
            compactTitleEditor.Controls.Add(sourceLabel, 0, 1);
            compactTitleEditor.Controls.Add(source, 1, 1);
            compactTitleEditor.Controls.Add(new Label { Text = "How to obtain", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            compactTitleEditor.Controls.Add(acquisition, 1, 2);
            fields.Controls.Add(compactTitleEditor, 0, 2);
            fields.Controls.Add(new Label { Text = "Description", AutoSize = true, Margin = new Padding(3, 10, 3, 3) }, 0, 3);
            fields.Controls.Add(description, 0, 4);
            fields.Controls.Add(new Label { Text = "Badges (one per line)", AutoSize = true, Margin = new Padding(3, 10, 3, 3) }, 0, 5);
            fields.Controls.Add(badges, 0, 6);
            fields.Controls.Add(new Label { Text = "Warning", AutoSize = true, Margin = new Padding(3, 10, 3, 3) }, 0, 7);
            fields.Controls.Add(warning, 0, 8);
            var scopes = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            scopes.Controls.AddRange(new Control[] { ever, current, inlineEver, inlineCurrent, indent, checkboxBesideTitle, excludeFromHeaderCounts });
            fields.Controls.Add(scopes, 0, 9);
            var prerequisiteEditor = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
            prerequisiteEditor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            prerequisiteEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            prerequisiteEditor.Controls.Add(new Label { Text = "Requires", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            prerequisiteEditor.Controls.Add(prerequisite, 1, 0);
            fieldTips.SetToolTip(prerequisiteEditor.GetControlFromPosition(0, 0),
                "Checking this objective also checks its prerequisite. Clearing the prerequisite clears this objective. Historical summaries use separate links.");
            prerequisiteEditor.Controls.Add(new Label { Text = "Campaign clears", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            campaignEffect.Items.AddRange(new[] { "None", "Counts toward the minimum", "Adds one clear" });
            prerequisiteEditor.Controls.Add(campaignEffect, 1, 1);
            prerequisiteEditor.Controls.Add(new Label { Text = "Mirror “Ever” checkbox", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            prerequisiteEditor.Controls.Add(historicalMirror, 1, 2);
            fieldTips.SetToolTip(historicalMirror, "Both Ever checkboxes record the same outcome. You can change either one.");
            const string campaignHelp = "Enable Ever alone on a manual objective to use it for the campaign total.";
            fieldTips.SetToolTip(campaignEffect, campaignHelp);
            campaignEffect.AccessibleDescription = campaignHelp;
            fields.Controls.Add(prerequisiteEditor, 0, 10);
            milestoneThreshold.Controls.AddRange(new Control[] { thresholdLabel, threshold });
            objectiveActions.Controls.AddRange(new Control[] { objectiveProgress, rewards, milestoneThreshold, acquisitionSources, counterLinks,
                setupChoices, setupBlockers, historicalSummary, checkboxGroup, numberSettings });
            var fieldsViewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 0, 4, 0),
                AccessibleName = "Objective fields" };
            fieldsViewport.Controls.Add(fields);
            var objectiveEditor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            objectiveEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            objectiveEditor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            objectiveEditor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            objectiveEditor.Controls.Add(objectiveActions, 0, 0);
            objectiveEditor.Controls.Add(fieldsViewport, 0, 1);
            layout.Controls.Add(objectiveEditor, 1, 2);
            layout.Controls.Add(status, 0, 3);
            layout.SetColumnSpan(status, 2);
            Controls.Add(layout);

            var addMenu = add.ContextMenuStrip;
            addMenu.Items.Add("Checkbox", null, (sender, args) => AddObjective());
            addMenu.Items.Add("Counter", null, (sender, args) => AddObjective(isNumber: true));
            addMenu.Items.Add("Setup menu", null, (sender, args) => AddObjective(isSetupChoice: true));
            addMenu.Items.Add("Info entry", null, (sender, args) => AddObjective(isInformation: true));
            moveUp.Click += (sender, args) => MoveObjective(-1);
            moveDown.Click += (sender, args) => MoveObjective(1);
            remove.Click += (sender, args) => RemoveObjective();
            rewards.Click += (sender, args) => this.editRewards(this, Selected);
            acquisitionSources.Click += (sender, args) => EditAcquisitionSources();
            counterLinks.Click += (sender, args) => EditCounterLinks();
            checkboxGroup.Click += (sender, args) => EditCheckboxGroup();
            list.Format += (sender, args) =>
            {
                var row = (SimpleProgressObjective)args.ListItem;
                string type;
                if (row.IsSetupChoice) type = "Setup choice";
                else if (row.IsInformation) type = "Info";
                else if (row.IsNumber) type = "Counter";
                else if (GameProgressLayout.HasCheckboxGroup(row)) type = "Checkbox group";
                else type = "Checkbox";
                args.Value = $"{ObjectiveCaption(section, row)}  [{type}]";
            };
            list.FormattingEnabled = true;
            list.SelectedIndexChanged += (sender, args) => ShowSelection();
            MainForm.SetSearchHint(objectiveSearch, "Search this section…");
            fieldTips.SetToolTip(objectiveSearch, "Filter the current section by objective name or badge.");
            objectiveSearch.TextChanged += (sender, args) =>
            {
                if (!loading) RefreshList(Selected);
            };
            title.TextChanged += (sender, args) => StoreSelection();
            compactTitle.TextChanged += (sender, args) => StoreSelection();
            source.TextChanged += (sender, args) => StoreSelection();
            acquisition.TextChanged += (sender, args) => StoreSelection();
            description.TextChanged += (sender, args) => StoreSelection();
            badges.TextChanged += (sender, args) => StoreSelection();
            warning.TextChanged += (sender, args) => StoreSelection();
            ever.CheckedChanged += (sender, args) => StoreSelection();
            current.CheckedChanged += (sender, args) => StoreSelection();
            inlineEver.CheckedChanged += (sender, args) => { if (inlineEver.Checked) StoreSelection(); };
            inlineCurrent.CheckedChanged += (sender, args) => { if (inlineCurrent.Checked) StoreSelection(); };
            indent.CheckedChanged += (sender, args) => StoreSelection();
            excludeFromHeaderCounts.CheckedChanged += (sender, args) => StoreSelection();
            checkboxBesideTitle.CheckedChanged += (sender, args) =>
            {
                if (loading || Selected == null) return;
                loading = true;
                ShowTrackingScopes(Selected);
                loading = false;
                StoreSelection();
            };
            prerequisite.SelectedIndexChanged += (sender, args) => StoreSelection();
            historicalMirror.SelectedIndexChanged += (sender, args) => StoreSelection();
            campaignEffect.SelectedIndexChanged += (sender, args) => StoreSelection();
            threshold.ValueChanged += (sender, args) => StoreSelection();
            sectionCounter.Click += (sender, args) => ToggleCounter();
            campaignCounter.Click += (sender, args) =>
            {
                if (section == null) return;
                section.ShowCampaignClears = !section.ShowCampaignClears;
                UpdateCampaignCounterButton();
                DraftChanged?.Invoke();
            };
            listSettings.Click += (sender, args) => EditListSettings();
            columnHeading.Click += (sender, args) => EditColumnHeading();
            objectiveProgress.Click += (sender, args) => EditObjectiveProgress();
            counterLabel.TextChanged += (sender, args) => StoreCounter();
            counterUnit.TextChanged += (sender, args) => StoreCounter();
            counterTarget.ValueChanged += (sender, args) => StoreCounter();
            ticks.Click += (sender, args) => EditTicks();
            UpdateListSettings();
            UpdateCampaignCounterButton();
            ShowCounter();
            ShowSelection();
        }

        public void FollowSelection(GameProgressTab tab, GameProgressSection selected)
        {
            sectionHeading.Text = selected == null ? "Contents" : $"Contents — {tab?.Title} / {selected.Title}";
            add.Enabled = selected != null;
            objectiveSearch.Enabled = selected != null;
            if (section == selected) return;
            section = selected;
            ClearObjectiveSearch();
            UpdateListSettings();
            UpdateCampaignCounterButton();
            ShowCounter();
            RefreshList(Objectives?.FirstOrDefault());
        }

        public void SelectObjective(SimpleProgressObjective row)
        {
            if (row == null) return;
            if (!list.Items.Contains(row))
            {
                ClearObjectiveSearch();
                RefreshList(row);
            }
            else list.SelectedItem = row;
            list.Focus();
        }

        private void ShowCounter()
        {
            loading = true;
            var counter = section?.Counter;
            sectionCounter.Enabled = section != null && !section.Objectives.Any(row => hasLinkedReward(row.Id));
            sectionCounter.Text = counter == null ? "Add shared counter" : "Remove shared counter";
            counterSettings.Visible = counter != null;
            counterLabel.Text = counter?.Label ?? "";
            counterUnit.Text = counter?.Unit ?? "";
            counterTarget.Value = counter?.Target ?? 0;
            headerCounts.Enabled = section != null;
            headerCounts.SelectedIndex = section?.ShowEverAndRunCounts == true ? (section.IncludeHeaderTotal ? 3 : 2) :
                section?.ShowRunCountOnly == true ? 5 : section?.ShowEverCountAsTotal == true ? 4 :
                section?.ShowEverCount == true ? 1 : 0;
            showFloorCaption.Enabled = section != null;
            showFloorCaption.Checked = section?.ShowFloorCaption == true;
            loading = false;
        }

        private void UpdateCampaignCounterButton()
        {
            bool shown = section?.ShowCampaignClears == true;
            campaignCounter.Text = shown ? "Remove Campaign clears" : "Add Campaign clears";
            campaignCounter.Enabled = section != null && (shown ||
                !tabs.SelectMany(tab => tab.Sections).Any(item => item.ShowCampaignClears));
        }

        private void UpdateListSettings()
        {
            listSettings.Enabled = section != null;
            columnHeading.Enabled = section != null;
            UpdateRosterLabel();
            bool usesBadges = section?.ListOptions?.UseBadgesForCategories == true;
            sourceLabel.Text = usesBadges ? "Category / source (additional)" : "Category / source";
            string sourceHelp = usesBadges
                ? "Separate additional filter categories with commas. Visible badges come from the Badges field."
                : "Separate categories with commas, for example Dungeon, Shop.";
            fieldTips.SetToolTip(sourceLabel, sourceHelp);
            fieldTips.SetToolTip(source, sourceHelp);
            source.AccessibleDescription = sourceHelp;
        }

        private void EditColumnHeading()
        {
            if (section == null) return;
            string previousListHeading = section.ListOptions?.ColumnTitle;
            using (var dialog = new Form
            {
                Text = "First column heading", ClientSize = new Size(420, 115), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var heading = new TextBox
                {
                    Text = section.ColumnHeading ?? (previousListHeading == "Item" ? null : previousListHeading),
                    AccessibleName = "First column heading", Dock = DockStyle.Fill
                };
                var apply = new Button { Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.Controls.Add(new Label
                {
                    Text = "Leave empty to use the default heading for this section.", AutoSize = true
                }, 0, 0);
                layout.Controls.Add(heading, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                dialog.ActiveControl = heading;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                section.ColumnHeading = string.IsNullOrWhiteSpace(heading.Text) ? null : heading.Text.Trim();
                if (section.ListOptions != null) section.ListOptions.ColumnTitle = "Item";
                UpdateListSettings();
                DraftChanged?.Invoke();
            }
        }

        private void EditListSettings()
        {
            if (section == null) return;
            var settings = section.ListOptions ?? new GameProgressListOptions();
            using (var dialog = new Form
            {
                Text = "List and filters", ClientSize = new Size(420, 312), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var enable = new CheckBox { Text = "Use configurable list", AutoSize = true, Checked = section.ListOptions != null };
                var category = new CheckBox { Text = "Category / source dropdown", AutoSize = true, Checked = settings.FilterByCategory };
                var categoryValues = new ComboBox
                {
                    AccessibleName = "Categories from", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill
                };
                categoryValues.Items.AddRange(new[] { "Category / source", "Badges" });
                categoryValues.SelectedIndex = settings.UseBadgesForCategories ? 1 : 0;
                var statusFilter = new CheckBox { Text = "Status dropdown", AutoSize = true, Checked = settings.FilterByStatus };
                var searchBox = new CheckBox { Text = "Search box", AutoSize = true, Checked = settings.Search };
                var allText = new TextBox { Text = settings.AllCategoriesText, AccessibleName = "All categories label", Dock = DockStyle.Fill };
                var searchText = new TextBox { Text = settings.SearchPlaceholder, AccessibleName = "Search placeholder", Dock = DockStyle.Fill };
                var save = new Button { Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var config = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true };
                config.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                config.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                void AddOption(string label, Control control, int row)
                {
                    if (label == null)
                    {
                        config.Controls.Add(control, 0, row);
                        config.SetColumnSpan(control, 2);
                    }
                    else
                    {
                        config.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
                        config.Controls.Add(control, 1, row);
                    }
                }
                AddOption(null, category, 0);
                AddOption("Categories from", categoryValues, 1);
                AddOption("All categories label", allText, 2);
                AddOption(null, statusFilter, 3);
                AddOption(null, searchBox, 4);
                AddOption("Search placeholder", searchText, 5);
                var actions = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft
                };
                actions.Controls.AddRange(new Control[] { cancel, save });
                layout.Controls.Add(enable, 0, 0);
                layout.Controls.Add(config, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                void RefreshOptions()
                {
                    config.Enabled = enable.Checked;
                    categoryValues.Enabled = category.Checked;
                    allText.Enabled = category.Checked;
                    searchText.Enabled = searchBox.Checked;
                }
                enable.CheckedChanged += (sender, args) => RefreshOptions();
                category.CheckedChanged += (sender, args) => RefreshOptions();
                searchBox.CheckedChanged += (sender, args) => RefreshOptions();
                RefreshOptions();
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (section.ColumnHeading == null && settings.ColumnTitle != "Item")
                    section.ColumnHeading = settings.ColumnTitle;
                section.ListOptions = enable.Checked ? new GameProgressListOptions
                {
                    FilterByCategory = category.Checked,
                    UseBadgesForCategories = categoryValues.SelectedIndex == 1,
                    FilterByStatus = statusFilter.Checked,
                    Search = searchBox.Checked,
                    AllCategoriesText = string.IsNullOrWhiteSpace(allText.Text) ? null : allText.Text.Trim(),
                    SearchPlaceholder = string.IsNullOrWhiteSpace(searchText.Text) ? null : searchText.Text.Trim()
                } : null;
                UpdateListSettings();
                DraftChanged?.Invoke();
            }
        }

        private void ToggleCounter()
        {
            if (loading || section == null) return;
            if (section.Counter == null)
                section.Counter = new GameProgressCounter { Id = "section-counter:" + section.Id, Label = "Count this run" };
            else
            {
                section.Counter = null;
                foreach (var objective in section.Objectives) objective.Threshold = 0;
            }
            ShowCounter();
            ShowSelection();
            DraftChanged?.Invoke();
        }

        private void EditSetupChoices()
        {
            var objective = Selected;
            if (objective?.IsSetupChoice != true) return;
            var requirements = (from tab in tabs
                                from item in tab.Sections
                                from row in item.Objectives
                                where ValidObjective(row) && GameProgressLayout.CanUnlockSetup(row)
                                select (row.Id, Label: tab.Title + " / " + item.Title + " — " + row.Title)).ToList();
            var counters = (from tab in tabs
                            from item in tab.Sections
                            from row in item.Objectives
                            where row.IsNumber && ValidObjective(row) && item.ValidNumber(row)
                            select (row.Id, Label: tab.Title + " / " + item.Title + " — " + row.Title)).ToList();
            var choices = new DataGridViewComboBoxColumn { HeaderText = "Requires Ever", FillWeight = 30 };
            var counterColumn = new DataGridViewComboBoxColumn { HeaderText = "Required counter", FillWeight = 32 };
            const string none = "(None)";
            choices.Items.Add(none);
            counterColumn.Items.Add(none);
            var sources = new List<string> { null };
            var counterIds = new List<string> { null };
            string AddRequirement(DataGridViewComboBoxColumn column, List<string> ids, string id, string label)
            {
                if (!ids.Contains(id))
                {
                    if (column.Items.Contains(label)) label += " [" + id + "]";
                    ids.Add(id);
                    column.Items.Add(label);
                }
                return (string)column.Items[ids.IndexOf(id)];
            }
            foreach (var requirement in requirements) AddRequirement(choices, sources, requirement.Id, requirement.Label);
            foreach (var counter in counters) AddRequirement(counterColumn, counterIds, counter.Id, counter.Label);

            using (var dialog = new Form
            {
                Text = "Setup choices — " + objective.Title, ClientSize = new Size(800, 340),
                MinimumSize = new Size(650, 260), StartPosition = FormStartPosition.CenterParent,
                ShowInTaskbar = false, MinimizeBox = false
            })
            {
                var grid = new EditorDataGridView
                {
                    Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    AccessibleName = "Setup choices", EditMode = DataGridViewEditMode.EditOnEnter
                };
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Option", FillWeight = 25 });
                grid.Columns.Add(choices);
                grid.Columns.Add(counterColumn);
                grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Minimum", FillWeight = 13 });
                foreach (DataGridViewColumn column in grid.Columns) column.SortMode = DataGridViewColumnSortMode.NotSortable;
                foreach (var option in objective.SetupOptions)
                {
                    string label = AddRequirement(choices, sources, option.RequiresEverId, "(Missing historical objective) " + option.RequiresEverId);
                    string counter = AddRequirement(counterColumn, counterIds, option.RequiredCounterId, "(Missing counter) " + option.RequiredCounterId);
                    int index = grid.Rows.Add(option.Title, label, counter, option.CounterMinimum > 0 ? option.CounterMinimum.ToString() : "");
                    grid.Rows[index].Tag = option.Id;
                }

                var selectionText = new TextBox
                {
                    AccessibleName = "Selected requirement", Dock = DockStyle.Fill, Multiline = true,
                    ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical
                };
                ComboBox activeCombo = null;
                bool IsRequirementCell() => grid.CurrentCell is DataGridViewComboBoxCell;
                void ShowSelectionText()
                {
                    selectionText.Text = IsRequirementCell()
                        ? Convert.ToString(activeCombo?.SelectedItem ?? grid.CurrentCell.Value)
                        : "";
                }
                int DropdownWidth(IEnumerable<object> items, Font font, Control control)
                {
                    int textWidth = items.Select(item =>
                        TextRenderer.MeasureText(Convert.ToString(item), font).Width).DefaultIfEmpty().Max();
                    int padding = SystemInformation.VerticalScrollBarWidth + 2 * SystemInformation.Border3DSize.Width + 8;
                    return Math.Min(Screen.FromControl(control).WorkingArea.Width, textWidth + padding);
                }
                dialog.Shown += (sender, args) =>
                {
                    choices.DropDownWidth = DropdownWidth(choices.Items.Cast<object>(), grid.Font, grid);
                    counterColumn.DropDownWidth = DropdownWidth(counterColumn.Items.Cast<object>(), grid.Font, grid);
                };
                void RequirementChanged(object sender, EventArgs args) => ShowSelectionText();
                void DetachCombo()
                {
                    if (activeCombo == null) return;
                    activeCombo.SelectedIndexChanged -= RequirementChanged;
                    activeCombo = null;
                }
                grid.EditingControlShowing += (sender, args) =>
                {
                    DetachCombo();
                    if (args.Control is ComboBox combo)
                    {
                        activeCombo = combo;
                        combo.DropDownWidth = Math.Max(combo.Width, ((DataGridViewComboBoxCell)grid.CurrentCell).DropDownWidth);
                        combo.SelectedIndexChanged += RequirementChanged;
                    }
                    ShowSelectionText();
                };
                grid.CellEndEdit += (sender, args) => { DetachCombo(); ShowSelectionText(); };
                grid.CurrentCellChanged += (sender, args) => ShowSelectionText();

                var apply = new Button { Text = "Apply", AutoSize = true };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, selectionText.Font.Height * 2 + 12));
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.Controls.Add(new Label
                {
                    AutoSize = true, Text = "Enter one option per row. A historical checkbox and a counter minimum are optional."
                }, 0, 0);
                panel.Controls.Add(grid, 0, 1);
                panel.Controls.Add(selectionText, 0, 2);
                panel.Controls.Add(actions, 0, 3);
                dialog.Controls.Add(panel);
                dialog.CancelButton = cancel;
                dialog.AcceptButton = apply;

                apply.Click += (sender, args) =>
                {
                    if (!grid.EndEdit()) return;
                    var rows = grid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow).Select(row =>
                    {
                        int sourceIndex = choices.Items.IndexOf(row.Cells[1].Value ?? none);
                        int counterIndex = counterColumn.Items.IndexOf(row.Cells[2].Value ?? none);
                        string minimumText = Convert.ToString(row.Cells[3].Value)?.Trim();
                        int minimum = string.IsNullOrEmpty(minimumText) ? 0 : int.TryParse(minimumText, out int value) ? value : -1;
                        return (Option: (row.Cells[0].Value as string)?.Trim(),
                            Requires: sourceIndex < 0 ? null : sources[sourceIndex],
                            Counter: counterIndex < 0 ? null : counterIds[counterIndex], Minimum: minimum, Id: row.Tag as string);
                    }).Where(row => !string.IsNullOrEmpty(row.Option) || row.Requires != null || row.Counter != null || row.Minimum != 0).ToList();
                    if (rows.Any(row => string.IsNullOrEmpty(row.Option) ||
                            row.Requires != null && !requirements.Any(item => item.Id == row.Requires)) ||
                        rows.Select(row => row.Option).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rows.Count)
                    {
                        EditorDialogs.Notice(dialog, "Enter a unique label for each choice. Select a valid historical requirement if needed.", "Setup choices");
                        return;
                    }
                    if (rows.Any(row => row.Counter == null ? row.Minimum != 0 :
                        row.Minimum <= 0 || !counters.Any(counter => counter.Id == row.Counter)))
                    {
                        EditorDialogs.Notice(dialog, "Select a valid counter and enter a positive whole number. Leave Minimum empty when there is no counter.", "Setup choices");
                        return;
                    }
                    objective.SetupOptions = rows.Select(row => new AuthoredSetupChoice
                    {
                        Id = row.Id ?? Guid.NewGuid().ToString("N"), Title = row.Option, RequiresEverId = row.Requires,
                        RequiredCounterId = row.Counter, CounterMinimum = row.Minimum
                    }).ToArray();
                    RemoveObsoleteSetupBlockers(objective.Id, objective.SetupOptions.Select(option => option.Id));
                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                RefreshValidation();
                DraftChanged?.Invoke();
            }
        }

        private void EditNumberSettings()
        {
            var row = Selected;
            if (row?.IsNumber != true) return;
            var sections = tabs.SelectMany(tab => tab.Sections.Select(section => (Tab: tab, Section: section))).ToList();
            var categories = sections.Where(item => item.Section.Objectives.Any(GameProgressLayout.IsNumberRecordCategory))
                .Select(item => (Id: item.Section.Id, Text: item.Tab.Title + " / " + item.Section.Title));
            var menus = sections.SelectMany(item => item.Section.Objectives.Where(candidate => candidate.SetupOptions?.Length > 0)
                .Select(candidate => (Id: candidate.Id, Text: item.Tab.Title + " / " + item.Section.Title + " / " + candidate.Title)));
            using (var dialog = new Form
            {
                Text = "Number settings", StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                ClientSize = new Size(495, 208)
            })
            {
                var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12) };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                dialog.Controls.Add(grid);

                var optional = new CheckBox { Text = "Leave blank until a value is entered", AutoSize = true, Checked = row.OptionalNumber };
                grid.Controls.Add(optional);
                grid.SetColumnSpan(optional, 2);
                var existingCategories = row.NumberRecord?.CustomCategories;
                var existingSetup = row.NumberRecord?.CustomSetupValues;
                var category = Pick(categories, existingCategories == null ? row.NumberRecord?.CategorySectionId ?? "" : null);
                var setup = Pick(menus, existingSetup == null ? row.NumberRecord?.SetupObjectiveId ?? "" : null);
                var customCategories = ValuesGrid(existingCategories);
                var customSetup = ValuesGrid(existingSetup);
                var categoryLabel = new TextBox { Text = row.NumberRecord?.CategoryLabel ?? "", Dock = DockStyle.Fill };
                var setupLabel = new TextBox { Text = row.NumberRecord?.SetupLabel ?? "", Dock = DockStyle.Fill };
                AddField("Category source", category);
                var customCategoryLabel = AddField("Custom category values", customCategories);
                AddField("Setup menu", setup);
                var customSetupLabel = AddField("Custom setup values", customSetup);
                AddField("Category caption", categoryLabel);
                AddField("Setup caption", setupLabel);
                string SourceId(ComboBox selector) => ((KeyValuePair<string, string>)selector.SelectedItem).Key;
                void UpdateFields()
                {
                    bool usesCustomCategory = SourceId(category) == null;
                    bool usesCustomSetup = SourceId(setup) == null;
                    customCategoryLabel.Visible = customCategories.Visible = usesCustomCategory;
                    customSetupLabel.Visible = customSetup.Visible = usesCustomSetup;
                    dialog.ClientSize = new Size(495, 208 + (usesCustomCategory ? 128 : 0) + (usesCustomSetup ? 128 : 0));
                }
                category.SelectedIndexChanged += (sender, args) => UpdateFields();
                setup.SelectedIndexChanged += (sender, args) => UpdateFields();
                UpdateFields();

                var apply = new Button { Text = "Apply", AutoSize = true };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                grid.Controls.Add(actions);
                grid.SetColumnSpan(actions, 2);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                apply.Click += (sender, args) =>
                {
                    string categoryId = SourceId(category);
                    string setupId = SourceId(setup);
                    if (categoryId == "" && setupId != "")
                    {
                        EditorDialogs.Notice(dialog, "Choose a category source before selecting a setup menu.", dialog.Text);
                        return;
                    }
                    if (!ReadValues(customCategories, categoryId, out var categoryValues) ||
                        !ReadValues(customSetup, setupId, out var setupValues)) return;
                    var grouping = categoryId == "" ? null : new NumberRecordGrouping
                    {
                        CategorySectionId = categoryId, CustomCategories = categoryValues,
                        SetupObjectiveId = setupId == "" ? null : setupId,
                        CustomSetupValues = setupValues,
                        CategoryLabel = string.IsNullOrWhiteSpace(categoryLabel.Text) ? null : categoryLabel.Text.Trim(),
                        SetupLabel = string.IsNullOrWhiteSpace(setupLabel.Text) ? null : setupLabel.Text.Trim()
                    };
                    row.OptionalNumber = optional.Checked;
                    row.NumberRecord = grouping;
                    if (grouping != null)
                    {
                        row.TrackEver = true;
                        row.TrackCurrentPlaythrough = false;
                    }
                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                ShowSelection();
                DraftChanged?.Invoke();

                Label AddField(string text, Control field)
                {
                    var label = new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
                    grid.Controls.Add(label);
                    field.AccessibleName = text;
                    grid.Controls.Add(field);
                    return label;
                }

                ComboBox Pick(IEnumerable<(string Id, string Text)> values, string selectedId)
                {
                    var items = new List<KeyValuePair<string, string>>
                    {
                        new KeyValuePair<string, string>("", "None"),
                        new KeyValuePair<string, string>(null, "Custom values")
                    };
                    items.AddRange(values.Select(value => new KeyValuePair<string, string>(value.Id, value.Text)));
                    var combo = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
                        DisplayMember = "Value" };
                    combo.Items.AddRange(items.Cast<object>().ToArray());
                    combo.SelectedIndex = Math.Max(0, items.FindIndex(item => item.Key == selectedId));
                    return combo;
                }

                DataGridView ValuesGrid(NumberRecordCategory[] values)
                {
                    var input = new EditorDataGridView
                    {
                        Dock = DockStyle.Fill, Height = 122, AllowUserToAddRows = true, AllowUserToDeleteRows = true,
                        AllowUserToResizeRows = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.RowHeaderSelect,
                        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
                    };
                    input.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Value (one per row)", SortMode = DataGridViewColumnSortMode.NotSortable });
                    foreach (var value in values ?? Array.Empty<NumberRecordCategory>())
                        input.Rows[input.Rows.Add(value.Title)].Tag = value.Id;
                    return input;
                }

                bool ReadValues(DataGridView input, string sourceId, out NumberRecordCategory[] values)
                {
                    values = null;
                    if (sourceId != null) return true;
                    if (!input.EndEdit()) return false;
                    values = input.Rows.Cast<DataGridViewRow>().Where(item => !item.IsNewRow)
                        .Select(item => new NumberRecordCategory
                        {
                            Id = item.Tag as string ?? Guid.NewGuid().ToString("N"),
                            Title = Convert.ToString(item.Cells[0].Value).Trim()
                        }).ToArray();
                    if (GameProgressLayout.ValidCustomRecordValues(values)) return true;
                    EditorDialogs.Notice(dialog, input.AccessibleName + " must contain at least one value, with a unique label on each row.", dialog.Text);
                    return false;
                }
            }
        }

        private void RemoveObsoleteSetupBlockers(string sourceId, IEnumerable<string> retainedOptions)
        {
            var retained = new HashSet<string>(retainedOptions, StringComparer.Ordinal);
            foreach (var row in tabs.SelectMany(tab => tab.Sections).SelectMany(item => item.Objectives))
            {
                if (row.SetupBlockedBy == null || !row.SetupBlockedBy.TryGetValue(sourceId, out var ids)) continue;
                string[] remaining = ids.Where(retained.Contains).ToArray();
                if (remaining.Length > 0) row.SetupBlockedBy[sourceId] = remaining;
                else row.SetupBlockedBy.Remove(sourceId);
                if (row.SetupBlockedBy.Count == 0) row.SetupBlockedBy = null;
            }
        }

        private void EditSetupBlockers()
        {
            var objective = Selected;
            if (objective?.IsSetupChoice != true) return;
            var options = (from tab in tabs
                           from item in tab.Sections
                           from menu in item.Objectives
                           where menu != objective && menu.IsSetupChoice && ValidObjective(menu)
                           from option in menu.SetupOptions
                           select (Menu: menu.Id, Option: option.Id,
                               Label: tab.Title + " / " + item.Title + " — " + menu.Title + " → " + option.Title)).ToList();
            var previous = objective.SetupBlockedBy ?? new Dictionary<string, string[]>();
            foreach (var blocker in previous)
                foreach (string id in blocker.Value)
                    if (!options.Any(option => option.Menu == blocker.Key && option.Option == id))
                        options.Add((blocker.Key, id, "(Missing setup option) " + id));
            using (var dialog = new Form
            {
                Text = "Blocked by — " + objective.Title, ClientSize = new Size(640, 350),
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false
            })
            {
                var list = new CheckedListBox
                {
                    AccessibleName = "Blocking choices", Dock = DockStyle.Fill,
                    CheckOnClick = true, HorizontalScrollbar = true, IntegralHeight = false
                };
                foreach (var option in options)
                    list.Items.Add(option.Label, previous.TryGetValue(option.Menu, out var saved) && saved.Contains(option.Option));
                var apply = new Button { Text = "Apply", AutoSize = true };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.Controls.Add(new Label
                {
                    AutoSize = true, Text = "Any checked choice disables this menu and clears its selection."
                }, 0, 0);
                panel.Controls.Add(list, 0, 1);
                panel.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(panel);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                apply.Click += (sender, args) =>
                {
                    var blockers = list.CheckedIndices.Cast<int>().Select(index => options[index]).GroupBy(option => option.Menu)
                        .ToDictionary(group => group.Key, group => group.Select(option => option.Option).ToArray(), StringComparer.Ordinal);
                    objective.SetupBlockedBy = blockers.Count == 0 ? null : blockers;
                    if (!GameProgressLayout.ValidSetupBlockers(tabs))
                    {
                        objective.SetupBlockedBy = previous.Count == 0 ? null : previous;
                        EditorDialogs.Notice(dialog, "Check that the blocking choices exist and that the menus do not block each other in a cycle.",
                            "Setup blockers");
                        return;
                    }
                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                RefreshValidation();
                DraftChanged?.Invoke();
            }
        }

        private void EditHistoricalSummary()
        {
            var summary = Selected;
            if (summary == null) return;
            var rows = (from tab in tabs
                        from item in tab.Sections
                        from objective in item.Objectives
                        select (Objective: objective, Caption: tab.Title + " / " + item.Title + " — " + objective.Title)).ToList();
            var objectives = rows.Select(row => row.Objective).ToList();
            var candidates = rows.Where(row => row.Objective.UnlocksEverObjectiveId == summary.Id ||
                ValidObjective(row.Objective) && GameProgressLayout.CanLinkHistoricalSummary(row.Objective, summary, objectives)).ToList();
            using (var dialog = new Form
            {
                Text = "Historical summary — " + summary.Title, ClientSize = new Size(640, 350),
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false
            })
            {
                var list = new CheckedListBox
                {
                    AccessibleName = "Contributing checkboxes", Dock = DockStyle.Fill,
                    CheckOnClick = true, HorizontalScrollbar = true, IntegralHeight = false
                };
                foreach (var row in candidates) list.Items.Add(row.Caption, row.Objective.UnlocksEverObjectiveId == summary.Id);
                var apply = new Button { Text = "Apply", AutoSize = true };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.Controls.Add(new Label
                {
                    AutoSize = true, Text = "Any checked source in Game Progress turns on this summary. You can also record it manually."
                }, 0, 0);
                panel.Controls.Add(list, 0, 1);
                panel.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(panel);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                apply.Click += (sender, args) =>
                {
                    var checkedRows = list.CheckedIndices.Cast<int>().Select(index => candidates[index].Objective)
                        .ToHashSet();
                    if (checkedRows.Any(row => !GameProgressLayout.CanLinkHistoricalSummary(row, summary, objectives)))
                    {
                        EditorDialogs.Notice(dialog, "Select standalone Ever-only checkboxes for this summary.", "Historical summary");
                        return;
                    }
                    foreach (var row in candidates)
                        row.Objective.UnlocksEverObjectiveId = checkedRows.Contains(row.Objective) ? summary.Id : null;
                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                RefreshValidation();
                DraftChanged?.Invoke();
            }
        }

        private void EditCheckboxGroup()
        {
            var summary = Selected;
            if (summary == null) return;
            var rows = (from tab in tabs
                        from section in tab.Sections
                        from objective in section.Objectives
                        select (Objective: objective, Caption: tab.Title + " / " + section.Title + " — " + objective.Title)).ToList();
            var memberIds = new HashSet<string>(summary.CheckboxGroupMembers ?? Array.Empty<string>(), StringComparer.Ordinal);
            var allowed = new HashSet<SimpleProgressObjective>(
                GameProgressLayout.CheckboxGroupCandidates(summary, rows.Select(row => row.Objective).ToList()));
            var candidates = rows.Where(row => memberIds.Contains(row.Objective.Id) || allowed.Contains(row.Objective)).ToList();

            using (var dialog = new Form
            {
                Text = "Checkbox group — " + summary.Title, ClientSize = new Size(640, 350),
                StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false
            })
            {
                var list = new CheckedListBox
                {
                    AccessibleName = "Group members", Dock = DockStyle.Fill, CheckOnClick = true,
                    IntegralHeight = false, HorizontalScrollbar = true
                };
                foreach (var row in candidates)
                    list.Items.Add(row.Caption, memberIds.Contains(row.Objective.Id));
                var apply = new Button { Text = "Apply", AutoSize = true };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(new Label
                {
                    AutoSize = true, MaximumSize = new Size(610, 0),
                    Text = "Choose which checkboxes this objective controls. Turning the group off restores its members’ manual marks. Clear the list to remove the group."
                }, 0, 0);
                layout.Controls.Add(list, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                apply.Click += (sender, args) =>
                {
                    var members = list.CheckedIndices.Cast<int>().Select(index => candidates[index].Objective).ToArray();
                    if (members.Any(row => !allowed.Contains(row)))
                    {
                        EditorDialogs.Notice(dialog, GameProgressLayout.CheckboxGroupError, "Checkbox group");
                        return;
                    }
                    summary.CheckboxGroupMembers = members.Length == 0 ? null : members.Select(row => row.Id).ToArray();
                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                RefreshList(summary);
                DraftChanged?.Invoke();
            }
        }

        private void EditCounterLinks()
        {
            var row = Selected;
            if (row == null || row.IsNumber) return;
            var links = row.CounterLinks.ToDictionary(link => link.CounterId, StringComparer.Ordinal);
            var targets = (from tab in tabs
                           from item in tab.Sections
                           from counter in item.Objectives
                           where counter.IsNumber && (GameProgressLayout.CanLinkCounter(row, counter) || links.ContainsKey(counter.Id))
                           select (Counter: counter, Caption: tab.Title + " / " + item.Title + " — " + counter.Title +
                               (counter.TrackEver ? " (Ever)" : " (This run)"))).ToList();
            if (targets.Count == 0)
            {
                EditorDialogs.Notice(FindForm(), "Add a counter with a tracking scope that this objective uses.", "Counter links");
                return;
            }
            using (var dialog = new Form
            {
                Text = "Counter links — " + row.Title, ClientSize = new Size(495, 310), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = "Counter targets" };
                var effect = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Counter link effect" };
                effect.Items.AddRange(new[] { "None", "Raises the minimum by 1", "Adds 1 to the total" });
                bool loadingEffect = false;
                void DisplayTarget()
                {
                    if (list.SelectedIndex < 0) return;
                    var target = targets[list.SelectedIndex].Counter;
                    loadingEffect = true;
                    effect.SelectedIndex = links.TryGetValue(target.Id, out var link) ? (link.RaisesMinimum ? 1 : 2) : 0;
                    loadingEffect = false;
                }
                list.SelectedIndexChanged += (sender, args) => DisplayTarget();
                effect.SelectedIndexChanged += (sender, args) =>
                {
                    if (loadingEffect || list.SelectedIndex < 0 || effect.SelectedIndex < 0) return;
                    var target = targets[list.SelectedIndex].Counter;
                    if (effect.SelectedIndex == 0) links.Remove(target.Id);
                    else if (GameProgressLayout.CanLinkCounter(row, target))
                        links[target.Id] = new ObjectiveCounterLink { CounterId = target.Id, RaisesMinimum = effect.SelectedIndex == 1 };
                    else DisplayTarget();
                };
                var apply = new Button { Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(list, 0, 0);
                layout.Controls.Add(effect, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                list.Items.AddRange(targets.Select(target => (object)target.Caption).ToArray());
                list.SelectedIndex = 0;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                row.CounterLinks = links.Values.ToArray();
                RefreshValidation();
                DraftChanged?.Invoke();
            }
        }

        private void EditAcquisitionSources()
        {
            var row = Selected;
            if (row == null || row.EarnedAtDungeonId == null && row.ManualSources.Length == 0) return;
            using (var dialog = new Form
            {
                Text = "Obtained via — " + row.Title, ClientSize = new Size(420, 230), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var input = new TextBox
                {
                    AccessibleName = "Manual acquisition sources", Lines = row.ManualSources,
                    Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill
                };
                var label = new Label
                {
                    Text = row.EarnedAtDungeonId != null
                        ? "Enter one alternate source per line. The dungeon source follows the linked floor."
                        : "These sources become available in Game Progress when the item is linked to a dungeon floor.",
                    AutoSize = true, MaximumSize = new Size(390, 0)
                };
                var apply = new Button { Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply });
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(label, 0, 0);
                layout.Controls.Add(input, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                row.ManualSources = input.Lines.Select(line => line.Trim()).Where(line => line.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                RefreshValidation();
                DraftChanged?.Invoke();
            }
        }

        private void EditObjectiveProgress()
        {
            var row = Selected;
            if (row == null) return;
            int linkedFloor = lastLinkedFloor(row.Id);
            using (var dialog = new Form
            {
                Text = "Objective progress bar", ClientSize = new Size(380, 150), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var maximum = new NumericUpDown
                {
                    AccessibleName = "Maximum", Minimum = Math.Max(1, linkedFloor), Maximum = int.MaxValue,
                    Value = Math.Max(Math.Max(1, linkedFloor), row.ProgressMaximum),
                    Location = new Point(154, 11), Width = 90
                };
                var ticksInput = new TextBox
                {
                    AccessibleName = "Progress ticks", Text = string.Join(", ", row.ProgressTicks),
                    Bounds = new Rectangle(154, 45, 212, 24)
                };
                var hint = new Label
                {
                    Text = "Separate ticks with commas. Each must be within the maximum.",
                    Bounds = new Rectangle(12, 72, 354, 28)
                };
                var removeBar = new Button
                {
                    Text = "Remove bar", Location = new Point(12, 110), AutoSize = true,
                    Visible = row.ProgressMaximum > 0 && linkedFloor == 0
                };
                var save = new Button { Text = "Apply", Location = new Point(210, 110), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Location = new Point(291, 110), DialogResult = DialogResult.Cancel };
                int[] parsedTicks = Array.Empty<int>();
                void ValidateTicks()
                {
                    var parts = string.IsNullOrWhiteSpace(ticksInput.Text) ? Array.Empty<string>() : ticksInput.Text.Split(',');
                    var values = new List<int>();
                    foreach (string part in parts)
                        if (int.TryParse(part, out int tick) && tick > 0 && tick <= maximum.Value) values.Add(tick);
                    parsedTicks = values.Distinct().OrderBy(tick => tick).ToArray();
                    save.Enabled = parts.Length == values.Count;
                }
                maximum.ValueChanged += (sender, args) => ValidateTicks();
                ticksInput.TextChanged += (sender, args) => ValidateTicks();
                removeBar.Click += (sender, args) => dialog.DialogResult = DialogResult.No;
                dialog.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Maximum", AutoSize = true, Location = new Point(12, 14) }, maximum,
                    new Label { Text = "Ticks (optional)", AutoSize = true, Location = new Point(12, 48) }, ticksInput,
                    hint, removeBar, save, cancel
                });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                ValidateTicks();
                var result = dialog.ShowDialog(FindForm());
                if (result != DialogResult.OK && result != DialogResult.No) return;
                row.ProgressMaximum = result == DialogResult.OK ? (int)maximum.Value : 0;
                row.ProgressTicks = result == DialogResult.OK ? parsedTicks : Array.Empty<int>();
                if (result == DialogResult.OK)
                {
                    row.TrackCurrentPlaythrough = true;
                    if (section.CheckboxBesideTitle(row)) row.TrackEver = false;
                }
                ShowSelection();
                DraftChanged?.Invoke();
            }
        }

        private void StoreCounter()
        {
            if (loading || section?.Counter == null) return;
            section.Counter.Label = counterLabel.Text.Trim();
            section.Counter.Unit = counterUnit.Text.Trim();
            section.Counter.Target = (int)counterTarget.Value;
            RefreshValidation();
            DraftChanged?.Invoke();
        }

        private void EditTicks()
        {
            var counter = section?.Counter;
            if (counter == null) return;
            using (var dialog = new Form
            {
                Text = "Counter ticks", ClientSize = new Size(362, 310), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var automatic = new HashSet<int>(section.Objectives.Where(row => row.Threshold > 0).Select(row => row.Threshold));
                var explicitTicks = new SortedSet<int>(counter.Ticks);
                var list = new ListBox { Bounds = new Rectangle(12, 42, 338, 189), IntegralHeight = false, AccessibleName = "Counter ticks" };
                list.FormattingEnabled = true;
                list.Format += (sender, args) =>
                {
                    if (args.ListItem is int value && automatic.Contains(value)) args.Value = value + " (milestone)";
                };
                var valueInput = new NumericUpDown
                {
                    Minimum = 1, Maximum = int.MaxValue, Bounds = new Rectangle(12, 244, 78, 24), AccessibleName = "New tick value"
                };
                var addTick = new Button { Text = "Add tick", Bounds = new Rectangle(98, 241, 82, 27) };
                var removeTick = new Button { Text = "Remove", Bounds = new Rectangle(187, 241, 82, 27) };
                var done = new Button { Text = "Done", DialogResult = DialogResult.OK, Bounds = new Rectangle(270, 274, 80, 27) };
                void RefreshActions()
                {
                    int value = (int)valueInput.Value;
                    addTick.Enabled = !explicitTicks.Contains(value) && !automatic.Contains(value);
                    removeTick.Enabled = list.SelectedItem is int selected && explicitTicks.Contains(selected);
                }
                void RefreshTicks(int selected)
                {
                    list.Items.Clear();
                    list.Items.AddRange(explicitTicks.Union(automatic).OrderBy(value => value).Cast<object>().ToArray());
                    list.SelectedItem = selected;
                    RefreshActions();
                }
                void Change(int value, bool addValue)
                {
                    if (addValue) explicitTicks.Add(value);
                    else explicitTicks.Remove(value);
                    counter.Ticks = explicitTicks.ToArray();
                    RefreshTicks(value);
                    RefreshValidation();
                    DraftChanged?.Invoke();
                }
                addTick.Click += (sender, args) => Change((int)valueInput.Value, true);
                removeTick.Click += (sender, args) => { if (list.SelectedItem is int value) Change(value, false); };
                valueInput.ValueChanged += (sender, args) => RefreshActions();
                list.SelectedIndexChanged += (sender, args) => RefreshActions();
                dialog.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Milestones add their own ticks.", Bounds = new Rectangle(12, 14, 338, 22) },
                    list, valueInput, addTick, removeTick, done
                });
                dialog.CancelButton = done;
                RefreshTicks(0);
                dialog.ShowDialog(FindForm());
            }
        }

        public void RefreshRewardLinks()
        {
            ShowCounter();
            ShowSelection();
            DraftChanged?.Invoke();
        }

        private void AddObjective(bool isNumber = false, bool isSetupChoice = false, bool isInformation = false)
        {
            if (Objectives == null) return;
            var row = new SimpleProgressObjective
            {
                Id = Guid.NewGuid().ToString("N"), TrackEver = !isSetupChoice && !isInformation,
                TrackCurrentPlaythrough = !isNumber && !isSetupChoice && !isInformation,
                IsNumber = isNumber, IsInformation = isInformation, CheckboxBesideTitle = false,
                SetupOptions = isSetupChoice ? Array.Empty<AuthoredSetupChoice>() : null
            };
            Objectives.Add(row);
            ClearObjectiveSearch();
            RefreshList(row);
            title.Focus();
            DraftChanged?.Invoke();
        }

        private void MoveObjective(int direction)
        {
            var row = Selected;
            int index = list.SelectedIndex + direction;
            if (row == null || index < 0 || index >= list.Items.Count) return;
            int destination = Objectives.IndexOf((SimpleProgressObjective)list.Items[index]);
            Objectives.Remove(row);
            Objectives.Insert(destination, row);
            RefreshList(row);
            DraftChanged?.Invoke();
        }

        private void RemoveObjective()
        {
            var selected = Selected;
            if (selected == null) return;
            if (selected.IsSetupChoice)
            {
                var dependentRecords = (from tab in tabs
                                        from item in tab.Sections
                                        from row in item.Objectives
                                        where row.NumberRecord?.SetupObjectiveId == selected.Id
                                        select $"{tab.Title} / {item.Title} — {row.Title}").ToList();
                if (dependentRecords.Count > 0)
                {
                    EditorDialogs.Notice(FindForm(),
                        "This setup menu is used by these counters:\r\n\r\n" + string.Join("\r\n", dependentRecords) +
                        "\r\n\r\nChange or clear their Setup menu in Number settings before removing this objective.",
                        "Setup menu in use", SystemIcons.Warning);
                    return;
                }
            }
            int index = list.SelectedIndex;
            var next = list.Items.Cast<SimpleProgressObjective>().ElementAtOrDefault(index + 1)
                ?? list.Items.Cast<SimpleProgressObjective>().ElementAtOrDefault(index - 1);
            string id = selected.Id;
            if (selected.IsSetupChoice) RemoveObsoleteSetupBlockers(id, Enumerable.Empty<string>());
            foreach (var objective in tabs.SelectMany(tab => tab.Sections).SelectMany(item => item.Objectives)
                .Where(row => row.UnlocksEverObjectiveId == id))
                objective.UnlocksEverObjectiveId = null;
            foreach (var objective in Objectives.Where(row => row.PrerequisiteObjectiveId == id))
                objective.PrerequisiteObjectiveId = null;
            foreach (var objective in tabs.SelectMany(tab => tab.Sections).SelectMany(item => item.Objectives))
            {
                if (selected.IsNumber)
                    objective.CounterLinks = objective.CounterLinks.Where(link => link.CounterId != id).ToArray();
                if (GameProgressLayout.HasCheckboxGroup(objective) && objective.CheckboxGroupMembers.Contains(id))
                    objective.CheckboxGroupMembers = objective.CheckboxGroupMembers.Where(member => member != id).ToArray();
            }
            Objectives.Remove(selected);
            RefreshList(next);
            DraftChanged?.Invoke();
        }

        private void RefreshList(SimpleProgressObjective selection)
        {
            string query = objectiveSearch.Text.Trim();
            loading = true;
            list.BeginUpdate();
            list.Items.Clear();
            if (Objectives != null)
                list.Items.AddRange(Objectives.Where(row => query.Length == 0 ||
                    MatchesObjectiveSearch(row.Title, query) || row.Badges.Any(badge => MatchesObjectiveSearch(badge, query)))
                    .Cast<object>().ToArray());
            if (selection != null && list.Items.Contains(selection)) list.SelectedItem = selection;
            else if (list.Items.Count > 0) list.SelectedIndex = 0;
            list.EndUpdate();
            loading = false;
            UpdateRosterLabel();
            ShowSelection();
        }

        private static bool MatchesObjectiveSearch(string value, string query) =>
            value != null && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        private void ClearObjectiveSearch()
        {
            loading = true;
            objectiveSearch.Clear();
            loading = false;
        }

        private void UpdateRosterLabel()
        {
            bool items = section?.ListOptions != null && section.HeadingOr(section.ListOptions.ColumnTitle) == "Item";
            string caption = items ? "Items" : "Objectives";
            rosterLabel.Text = string.IsNullOrWhiteSpace(objectiveSearch.Text) ? caption :
                $"{caption} ({list.Items.Count}/{Objectives?.Count ?? 0})";
        }

        private void ShowSelection()
        {
            if (loading) return;
            var row = Selected;
            loading = true;
            fields.Enabled = row != null;
            moveUp.Enabled = row != null && list.SelectedIndex > 0;
            moveDown.Enabled = row != null && list.SelectedIndex < list.Items.Count - 1;
            bool isSetup = row?.IsSetupChoice == true;
            bool isInfo = row?.IsInformation == true;
            foreach (Control control in fields.Controls)
            {
                int fieldRow = fields.GetRow(control);
                if (fieldRow == 2 || fieldRow >= 5 && fieldRow <= 10) control.Visible = !isSetup;
                if (fieldRow == 9 || fieldRow == 10) control.Visible = !isSetup && !isInfo;
            }
            bool linked = row != null && hasLinkedReward(row.Id);
            remove.Enabled = row != null && !linked && !isChoiceReward(row.Id) && lastLinkedFloor(row.Id) == 0;
            title.Text = row?.Title ?? "";
            compactTitle.Text = row?.CompactTitle ?? "";
            source.Text = row?.Source ?? "";
            acquisition.Text = row?.Acquisition ?? "";
            description.Text = row?.Description ?? "";
            badges.Text = string.Join(Environment.NewLine, row?.Badges ?? Array.Empty<string>());
            warning.Text = row?.Warning ?? "";
            indent.Checked = row?.Indented == true;
            excludeFromHeaderCounts.Checked = row?.ExcludeFromHeaderCounts == true;
            checkboxBesideTitle.Enabled = row?.IsNumber != true;
            checkboxBesideTitle.Checked = row != null && section.CheckboxBesideTitle(row);
            ShowTrackingScopes(row);
            campaignEffect.SelectedIndex = row?.CountsTowardCampaignMinimum == true ? 1 :
                row?.CampaignClearContribution > 0 ? 2 : 0;
            objectiveProgress.Text = row?.ProgressMaximum > 0 ? $"Edit progress bar ({row.ProgressMaximum})…" : "Add progress bar…";
            thresholdLabel.Text = linked ? "Threshold" : "Threshold (0 = manual)";
            threshold.Minimum = linked ? 1 : 0;
            threshold.Value = Math.Max((int)threshold.Minimum, row?.Threshold ?? 0);
            PopulatePrerequisites(row);
            PopulateHistoricalMirrors(row);
            loading = false;
            RefreshValidation();
        }

        private void ShowTrackingScopes(SimpleProgressObjective row)
        {
            bool singleScope = checkboxBesideTitle.Checked || row?.IsNumber == true;
            bool countsClears = row?.AffectsCampaignClears == true;
            bool requiresRun = row != null && (row.EarnedAtMilestoneId != null ||
                row.ProgressMaximum > 0 || isChoiceReward(row.Id) ||
                row.PrerequisiteObjectiveId != null && isChoiceReward(row.PrerequisiteObjectiveId));
            ever.Visible = current.Visible = !singleScope;
            inlineEver.Visible = inlineCurrent.Visible = singleScope;
            ever.Checked = row?.TrackEver == true;
            current.Checked = row?.TrackCurrentPlaythrough == true;
            ever.Enabled = !countsClears;
            current.Enabled = row != null && !requiresRun && !countsClears;
            inlineEver.Enabled = !requiresRun;
            inlineCurrent.Enabled = !countsClears && row?.NumberRecord == null;
            inlineCurrent.Checked = requiresRun || row?.TrackCurrentPlaythrough == true || row?.TrackEver != true;
            inlineEver.Checked = !inlineCurrent.Checked;
        }

        private void StoreSelection()
        {
            if (loading || Selected == null) return;
            var row = Selected;
            string newTitle = title.Text.Trim();
            if (row.Title != newTitle)
            {
                bool renumber = string.IsNullOrWhiteSpace(row.Title) != string.IsNullOrWhiteSpace(newTitle);
                row.Title = newTitle;
                loading = true;
                list.BeginUpdate();
                try
                {
                    int selectedIndex = list.SelectedIndex;
                    list.Items[selectedIndex] = row;
                    if (renumber)
                        for (int i = selectedIndex + 1; i < list.Items.Count; i++)
                        {
                            var draft = (SimpleProgressObjective)list.Items[i];
                            if (string.IsNullOrWhiteSpace(draft.Title)) list.Items[i] = draft;
                        }
                }
                finally
                {
                    list.EndUpdate();
                    loading = false;
                }
            }
            row.Description = description.Text.Trim();
            if (row.IsSetupChoice)
            {
                RefreshValidation();
                DraftChanged?.Invoke();
                return;
            }
            row.CompactTitle = string.IsNullOrWhiteSpace(compactTitle.Text) ? null : compactTitle.Text.Trim();
            row.Source = string.IsNullOrWhiteSpace(source.Text) ? null : source.Text.Trim();
            row.Acquisition = string.IsNullOrWhiteSpace(acquisition.Text) ? null : acquisition.Text.Trim();
            row.Badges = badges.Lines.Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
            row.Warning = warning.Text.Trim();
            if (row.IsInformation)
            {
                DraftChanged?.Invoke();
                return;
            }
            bool singleScope = row.IsNumber || checkboxBesideTitle.Checked;
            row.TrackEver = singleScope ? inlineEver.Checked : ever.Checked;
            row.TrackCurrentPlaythrough = singleScope ? inlineCurrent.Checked : current.Checked;
            row.Indented = indent.Checked;
            row.ExcludeFromHeaderCounts = excludeFromHeaderCounts.Checked;
            row.CheckboxBesideTitle = checkboxBesideTitle.Checked;
            bool countedClears = row.AffectsCampaignClears;
            row.CountsTowardCampaignMinimum = campaignEffect.SelectedIndex == 1;
            row.CampaignClearContribution = campaignEffect.SelectedIndex == 2 ? Math.Max(1, row.CampaignClearContribution) : 0;
            string previousPrerequisite = row.PrerequisiteObjectiveId;
            row.PrerequisiteObjectiveId = (prerequisite.SelectedItem as SimpleProgressObjective)?.Id;
            row.MirrorsObjectiveId = (historicalMirror.SelectedItem as KeyValuePair<string, string>?)?.Key;
            row.Threshold = section.Counter == null ? 0 : (int)threshold.Value;
            loading = true;
            if (previousPrerequisite != row.PrerequisiteObjectiveId || countedClears != row.AffectsCampaignClears) ShowTrackingScopes(row);
            PopulatePrerequisites(row);
            PopulateHistoricalMirrors(row);
            loading = false;
            RefreshValidation();
            DraftChanged?.Invoke();
        }

        private void PopulatePrerequisites(SimpleProgressObjective row)
        {
            prerequisite.BeginUpdate();
            prerequisite.Items.Clear();
            prerequisite.Items.Add("None");
            bool choiceReward = row != null && isChoiceReward(row.Id);
            var summaryTargets = tabs.SelectMany(tab => tab.Sections).SelectMany(item => item.Objectives)
                .Where(objective => objective.UnlocksEverObjectiveId != null)
                .Select(objective => objective.UnlocksEverObjectiveId).ToHashSet(StringComparer.Ordinal);
            if (row != null && !choiceReward && row.MirrorsObjectiveId == null)
                foreach (var option in Objectives.Where(candidate =>
                    candidate.Id == row.PrerequisiteObjectiveId ||
                    !string.IsNullOrWhiteSpace(candidate.Title) &&
                    row.UnlocksEverObjectiveId == null && !summaryTargets.Contains(row.Id) &&
                    candidate.UnlocksEverObjectiveId == null && !summaryTargets.Contains(candidate.Id) &&
                    section.CanRequire(row, candidate) &&
                    (isChoiceReward(candidate.Id) ? GameProgressLayout.CanFollowChoice(section, row) :
                        candidate.PrerequisiteObjectiveId == null || !isChoiceReward(candidate.PrerequisiteObjectiveId))))
                    prerequisite.Items.Add(option);
            var selected = Objectives?.FirstOrDefault(candidate => candidate.Id == row?.PrerequisiteObjectiveId);
            prerequisite.SelectedItem = (object)selected ?? "None";
            prerequisite.Enabled = prerequisite.Items.Count > 1;
            prerequisite.EndUpdate();
            objectiveProgress.Enabled = row != null && !choiceReward && (row.ProgressMaximum > 0 || section.CanUseObjectiveProgress(row));
            campaignEffect.Enabled = row != null && row.MirrorsObjectiveId == null &&
                (row.AffectsCampaignClears || section.CanAffectCampaignClears(row));
            threshold.Enabled = row != null && !row.IsNumber && row.ProgressMaximum == 0 && row.EarnedAtMilestoneId == null &&
                row.EarnedAtDungeonId == null && row.PrerequisiteObjectiveId == null && row.MirrorsObjectiveId == null &&
                !choiceReward && !row.AffectsCampaignClears &&
                !Objectives.Any(candidate => candidate.PrerequisiteObjectiveId == row.Id);
        }

        private void PopulateHistoricalMirrors(SimpleProgressObjective row)
        {
            historicalMirror.BeginUpdate();
            historicalMirror.Items.Clear();
            historicalMirror.Items.Add(new KeyValuePair<string, string>(null, "None"));
            if (row != null)
            {
                var sections = tabs.SelectMany(tab => tab.Sections.Select(item => (Tab: tab, Section: item))).ToList();
                var objectives = sections.SelectMany(item => item.Section.Objectives).ToList();
                foreach (var item in sections)
                    foreach (var source in item.Section.Objectives.Where(source => source.Id == row.MirrorsObjectiveId ||
                        ValidObjective(source) && GameProgressLayout.CanLinkHistoricalMirror(row, source, objectives)))
                        historicalMirror.Items.Add(new KeyValuePair<string, string>(source.Id,
                            item.Tab.Title + " / " + item.Section.Title + " — " + source.Title));
                if (row.MirrorsObjectiveId != null && !objectives.Any(source => source.Id == row.MirrorsObjectiveId))
                    historicalMirror.Items.Add(new KeyValuePair<string, string>(row.MirrorsObjectiveId, "(Missing historical checkbox)"));
            }
            historicalMirror.SelectedIndex = historicalMirror.Items.Cast<KeyValuePair<string, string>>().ToList()
                .FindIndex(item => item.Key == row?.MirrorsObjectiveId);
            historicalMirror.Enabled = historicalMirror.Items.Count > 1;
            historicalMirror.EndUpdate();
        }

        private void RefreshValidation()
        {
            var selected = Selected;
            bool isSetup = selected?.IsSetupChoice == true;
            bool isInfo = selected?.IsInformation == true;
            excludeFromHeaderCounts.Visible = selected != null && !selected.IsNumber && !isSetup && !isInfo &&
                section.HasCustomHeaderCounts;
            bool isCheckbox = selected != null && !selected.IsNumber && !isSetup && !isInfo;
            bool showProgress = isCheckbox && objectiveProgress.Enabled;
            bool showRewards = isCheckbox && (selected.Threshold > 0 || selected.ProgressMaximum > 0);
            bool showThreshold = isCheckbox && section.Counter != null && (threshold.Enabled || selected.Threshold > 0);
            bool showSources = isCheckbox && selected.TrackCurrentPlaythrough &&
                (selected.EarnedAtDungeonId != null || selected.ManualSources.Length > 0);
            var objectives = tabs.SelectMany(tab => tab.Sections).SelectMany(item => item.Objectives).ToList();
            bool showCheckboxGroup = selected != null && (GameProgressLayout.HasCheckboxGroup(selected) ||
                isCheckbox && GameProgressLayout.CheckboxGroupCandidates(selected, objectives).Any());
            bool showThisRunLink = selected?.ThisRunProfileLink != null ||
                isCheckbox && GameProgressLayout.CanLinkThisRunProfile(selected, objectives);
            bool showCounterLinks = isCheckbox && (selected.CounterLinks.Length > 0 ||
                objectives.Any(counter => GameProgressLayout.CanLinkCounter(selected, counter)));
            bool showSummary = isCheckbox && (GameProgressLayout.CanMirrorHistory(selected, objectives) ||
                objectives.Any(row => row.UnlocksEverObjectiveId == selected.Id));
            bool isNumber = selected?.IsNumber == true;
            objectiveActions.Visible = showProgress || showRewards || showThisRunLink || showThreshold || showSources || showCounterLinks || showSummary || showCheckboxGroup || isSetup || isNumber;
            numberSettings.Visible = isNumber;
            objectiveProgress.Visible = showProgress;
            rewards.Text = showThisRunLink ? (selected.ThisRunProfileLink == null ? "Link This run..." : "Edit This run link...") : "Reward links…";
            rewards.Visible = rewards.Enabled = showRewards || showThisRunLink;
            milestoneThreshold.Visible = showThreshold;
            acquisitionSources.Visible = showSources;
            counterLinks.Visible = showCounterLinks;
            historicalSummary.Visible = showSummary;
            checkboxGroup.Visible = showCheckboxGroup;
            setupChoices.Visible = isSetup;
            setupBlockers.Visible = isSetup;
            bool missingTitle = Objectives?.Any(row => string.IsNullOrWhiteSpace(row.Title)) == true;
            bool missingScope = Objectives?.Any(row => !row.IsSetupChoice && !row.IsInformation && !row.TrackEver && !row.TrackCurrentPlaythrough) == true;
            status.Text = missingTitle ? "Enter an objective title." :
                missingScope ? "Choose at least one tracking checkbox." :
                section != null && section.Objectives.Any(row => !section.ValidCheckboxPlacement(row)) ?
                    "Choose one tracking scope for a checkbox beside the title." :
                section != null && section.Objectives.Any(row => !section.ValidPrerequisite(row)) ? "Check the prerequisite's tracking options." :
                section != null && !ValidCounter(section) ? "Set a bar target, tick or milestone." :
                !GameProgressLayout.ValidCounterLinks(tabs) ? "Check that linked counters and objectives track the same scope." :
                !GameProgressLayout.ValidSetupChoices(tabs) ? "Check the requirements in Setup choices." :
                !GameProgressLayout.ValidSetupBlockers(tabs) ? "Check the blocking choices in setup menus." :
                !GameProgressLayout.ValidHistoricalMirrors(tabs) ? "Check the linked historical checkboxes." :
                !GameProgressLayout.ValidHistoricalSummaries(tabs) ? "Check the historical summary and its contributing checkboxes." : "";
        }
    }
}
