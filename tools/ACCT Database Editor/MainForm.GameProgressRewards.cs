using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm
    {
        private sealed class AllRecruitmentStepsOption
        {
            public override string ToString() => "All recruitment steps";
        }

        private static readonly AllRecruitmentStepsOption allRecruitmentSteps = new AllRecruitmentStepsOption();

        private string ProfileLinkStep(ProfileRecruitmentLink link)
        {
            if (!link.HasSpecificStep) return allRecruitmentSteps.ToString();
            var step = ResolveEditorProfileSteps(FindLinkCharacter(link.Character), link).FirstOrDefault();
            return step == null ? link.StepId ?? link.StepText : GetString(step, "Description");
        }

        private sealed class ProfileStepChoice
        {
            internal string Text { get; set; }
            internal string Id { get; set; }
            internal bool AmbiguousText { get; set; }
            public override string ToString() => AmbiguousText ? Text + " [" + Id + "]" : Text;
        }

        private sealed class RewardOptionsList : CheckedListBox
        {
            private bool selectingByText;

            protected override void WndProc(ref Message message)
            {
                const int mouseDown = 0x0201, mouseUp = 0x0202, doubleClick = 0x0203;
                bool previous = selectingByText;
                if (message.Msg == mouseDown || message.Msg == mouseUp || message.Msg == doubleClick)
                {
                    int x = unchecked((short)(message.LParam.ToInt64() & 0xFFFF));
                    using (var graphics = CreateGraphics())
                        selectingByText = x >= CheckBoxRenderer.GetGlyphSize(
                            graphics, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal).Width + 3;
                }
                try { base.WndProc(ref message); }
                finally { selectingByText = previous; }
            }

            protected override void OnItemCheck(ItemCheckEventArgs e)
            {
                if (selectingByText) e.NewValue = e.CurrentValue;
                base.OnItemCheck(e);
            }
        }

        private sealed class ProgressRewardLink
        {
            public string Caption { get; set; }
            public bool Linked { get; set; }
            public Action<bool> SetLinked { get; set; }
            public override string ToString() => Caption;
        }

        private void EditProgressRewards(GameProgressContents owner, SimpleProgressObjective source,
            List<GameProgressTab> tabs, int lastLinkedFloor)
        {
            if (source == null || (source.Threshold <= 0 && source.ProgressMaximum <= 0)) return;
            bool chooseFloor = source.ProgressMaximum > 0;

            using (var dialog = new Form
            {
                Text = "Reward links — " + source.Title, ClientSize = new Size(480, 340),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var header = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
                header.Controls.Add(new Label { Text = chooseFloor ? "Floor" : "Rewards at " + source.Threshold, Anchor = AnchorStyles.Left, AutoSize = true });
                var floor = new NumericUpDown
                {
                    AccessibleName = "Reward floor", Minimum = 1, Maximum = Math.Max(1, source.ProgressMaximum),
                    Value = lastLinkedFloor > 0 ? lastLinkedFloor : Math.Max(1, source.ProgressMaximum), Width = 70
                };
                if (chooseFloor) header.Controls.Add(floor);
                else floor.Dispose();
                layout.Controls.Add(header, 0, 0);
                var help = new Label { AutoSize = true, Dock = DockStyle.Fill };
                layout.Controls.Add(help, 0, 1);
                var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, HorizontalScrollbar = true };
                List<ProgressRewardLink> choices = null;
                bool refreshing = false;
                void RefreshChoices()
                {
                    choices = RewardChoices(source.Id, chooseFloor ? (int)floor.Value : 0, tabs)
                        .OrderBy(item => item.Caption, StringComparer.CurrentCultureIgnoreCase).ToList();
                    list.BeginUpdate();
                    refreshing = true;
                    try
                    {
                        list.Items.Clear();
                        foreach (var choice in choices) list.Items.Add(choice, choice.Linked);
                    }
                    finally
                    {
                        refreshing = false;
                        list.EndUpdate();
                    }
                    help.Text = choices.Count == 0
                        ? (chooseFloor ? "Add an objective with Ever or This run enabled, or remove its existing reward link first."
                            : "Add an objective with This run enabled, or remove its existing reward link first.")
                        : "Choose the objectives or items earned here.";
                }
                if (chooseFloor) floor.ValueChanged += (sender, args) => RefreshChoices();
                RefreshChoices();
                if (chooseFloor)
                {
                    var exclusive = new Button { Text = "Exclusive choice…", AutoSize = true };
                    exclusive.Click += (sender, args) =>
                    {
                        EditExclusiveFloorReward(dialog, source, (int)floor.Value, tabs);
                        owner.RefreshRewardLinks();
                        RefreshChoices();
                    };
                    header.Controls.Add(exclusive);
                    var recruitment = new Button { Text = "Automatic recruitment…", AutoSize = true };
                    recruitment.Click += (sender, args) =>
                    {
                        EditFloorRecruitments(dialog, source, (int)floor.Value, tabs);
                        owner.RefreshRewardLinks();
                    };
                    header.Controls.Add(recruitment);
                    var profileSteps = new Button { Text = "Automatic CG / Clear…", AutoSize = true };
                    profileSteps.Click += (sender, args) =>
                    {
                        EditFloorRecruitments(dialog, source, (int)floor.Value, tabs, automaticProgress: true);
                        owner.RefreshRewardLinks();
                        RefreshChoices();
                    };
                    header.Controls.Add(profileSteps);
                }
                list.ItemCheck += (sender, args) =>
                {
                    if (refreshing) return;
                    choices[args.Index].SetLinked(args.NewValue == CheckState.Checked);
                    owner.RefreshRewardLinks();
                };
                layout.Controls.Add(list, 0, 2);
                var done = new Button { Text = "Done", DialogResult = DialogResult.OK, Anchor = AnchorStyles.Right, AutoSize = true };
                layout.Controls.Add(done, 0, 3);
                dialog.Controls.Add(layout);
                dialog.CancelButton = done;
                dialog.ShowDialog(owner.FindForm());
            }
        }

        private void EditExclusiveFloorReward(Form owner, SimpleProgressObjective source, int suggestedFloor,
            List<GameProgressTab> tabs)
        {
            var otherGroups = new HashSet<string>(tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives)
                .Where(row => row != source && row.ExclusiveReward != null).SelectMany(row => row.ExclusiveReward.RewardIds),
                StringComparer.Ordinal);
            var rewards = (from tab in tabs
                           from section in tab.Sections
                           from row in section.Objectives
                           where GameProgressContents.ValidObjective(row) && GameProgressLayout.CanBeExclusiveReward(section, row) &&
                               !otherGroups.Contains(row.Id)
                           select (Id: row.Id, Caption: tab.Title + " / " + section.Title + " — " + row.Title))
                .OrderBy(row => row.Caption, StringComparer.CurrentCultureIgnoreCase).ToList();
            var existing = source.ExclusiveReward;
            var menuOnly = (existing?.MenuOnlyOptions ?? new Dictionary<string, MenuOnlyReward>())
                .ToDictionary(pair => pair.Key, pair => new MenuOnlyReward
                {
                    Title = pair.Value.Title, HideEverSuffix = pair.Value.HideEverSuffix
                }, StringComparer.Ordinal);
            rewards.AddRange(menuOnly.Select(pair => (Id: pair.Key, Caption: pair.Value.Title + "  [Menu only]")));
            var links = rewards.ToDictionary(reward => reward.Id,
                reward => existing?.LinksFor(reward.Id).ToList() ?? new List<ProfileRecruitmentLink>(), StringComparer.Ordinal);
            var labels = new Dictionary<string, string>(existing?.OptionLabels ??
                new Dictionary<string, string>(), StringComparer.Ordinal);
            var reserved = new List<ProfileRecruitmentLink>();
            var rows = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            reserved.AddRange(rows
                .Where(row => row != source && row.ExclusiveReward != null)
                .SelectMany(row => row.ExclusiveReward.RewardIds.SelectMany(row.ExclusiveReward.LinksFor)));
            reserved.AddRange(rows.SelectMany(row => row.FloorRecruitments));
            reserved.AddRange(rows.Select(row => row.ThisRunProfileLink).Where(link => link != null));
            using (var dialog = new Form
            {
                Text = "Exclusive choice — " + source.Title, ClientSize = new Size(550, 440),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var header = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
                var floor = new NumericUpDown
                {
                    AccessibleName = "Exclusive reward floor", Minimum = 1, Maximum = source.ProgressMaximum,
                    Value = existing?.Floor ?? suggestedFloor, Width = 70
                };
                header.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Floor", AutoSize = true, Anchor = AnchorStyles.Left }, floor,
                    new Label { Text = "Select at least two options.", AutoSize = true, Anchor = AnchorStyles.Left }
                });
                var addMenuOption = new Button { Text = "Add menu-only option…", AutoSize = true };
                header.Controls.Add(addMenuOption);
                var list = new RewardOptionsList { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, HorizontalScrollbar = true };
                foreach (var reward in rewards)
                    list.Items.Add(reward.Caption, existing?.RewardIds.Contains(reward.Id) == true);
                var apply = new Button
                {
                    Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK,
                    Enabled = list.CheckedItems.Count >= 2
                };
                var addLink = new Button { Text = "Add profile link…", AutoSize = true, Enabled = false };
                var editLink = new Button { Text = "Edit link…", AutoSize = true, Enabled = false };
                var removeLink = new Button { Text = "Remove link", AutoSize = true, Enabled = false };
                var linkList = new ListBox
                {
                    AccessibleName = "Reward profile links", Dock = DockStyle.Fill, Height = 88,
                    IntegralHeight = false, HorizontalScrollbar = true
                };
                var menuLabel = new TextBox { Dock = DockStyle.Fill, Enabled = false, AccessibleName = "Reward menu label" };
                var hideEver = new CheckBox { Text = "Hide Ever suffix", AutoSize = true, Visible = false };
                bool updatingLabel = false;
                List<ProfileRecruitmentLink> SelectedLinks() => list.SelectedIndex < 0 ? null : links[rewards[list.SelectedIndex].Id];
                void UpdateLinks(int selected = 0)
                {
                    var current = SelectedLinks();
                    addLink.Enabled = current != null;
                    linkList.Items.Clear();
                    if (current != null)
                        foreach (var link in current)
                        {
                            string type = link.Scope == ProfileLinkScope.Cg ? "CG" : link.Scope == ProfileLinkScope.CharacterClear ? "Character clear" : "Recruitment";
                            linkList.Items.Add(type + " — " + link.Character + " — " + ProfileLinkStep(link));
                        }
                    linkList.SelectedIndex = Math.Min(linkList.Items.Count - 1, selected);
                    editLink.Enabled = removeLink.Enabled = linkList.SelectedIndex >= 0;
                }
                list.SelectedIndexChanged += (sender, args) =>
                {
                    UpdateLinks();
                    int index = list.SelectedIndex;
                    updatingLabel = true;
                    menuLabel.Enabled = index >= 0;
                    MenuOnlyReward option = null;
                    if (index >= 0) menuOnly.TryGetValue(rewards[index].Id, out option);
                    menuLabel.Text = option?.Title ??
                        (index >= 0 && labels.TryGetValue(rewards[index].Id, out string text) ? text : "");
                    hideEver.Visible = option != null;
                    hideEver.Checked = option?.HideEverSuffix == true;
                    updatingLabel = false;
                };
                menuLabel.TextChanged += (sender, args) =>
                {
                    if (updatingLabel || list.SelectedIndex < 0) return;
                    string id = rewards[list.SelectedIndex].Id;
                    string title = menuLabel.Text.Trim();
                    if (menuOnly.TryGetValue(id, out var option))
                    {
                        if (title.Length > 0) option.Title = title;
                    }
                    else if (title.Length == 0) labels.Remove(id);
                    else labels[id] = title;
                };
                hideEver.CheckedChanged += (sender, args) =>
                {
                    if (!updatingLabel && list.SelectedIndex >= 0 && menuOnly.TryGetValue(rewards[list.SelectedIndex].Id, out var option))
                        option.HideEverSuffix = hideEver.Checked;
                };
                addMenuOption.Click += (sender, args) =>
                {
                    string title = GameProgressLayoutDialog.AskTitle(dialog, "Add menu-only option");
                    if (title == null) return;
                    string id = Guid.NewGuid().ToString("N");
                    menuOnly.Add(id, new MenuOnlyReward { Title = title });
                    rewards.Add((id, title + "  [Menu only]"));
                    links.Add(id, new List<ProfileRecruitmentLink>());
                    int index = list.Items.Add(rewards[rewards.Count - 1].Caption, true);
                    list.SelectedIndex = index;
                    apply.Enabled = list.CheckedItems.Count >= 2;
                };
                void EditLink(int index)
                {
                    var current = SelectedLinks();
                    if (current == null) return;
                    var link = index >= 0 ? current[index] : null;
                    var unavailable = reserved.Concat(links.Values.SelectMany(items => items).Where(item => item != link)).ToList();
                    var updated = EditRecruitmentLink(dialog, link, unavailable, allowProfileSteps: true);
                    if (updated == null || ReferenceEquals(updated, link)) return;
                    if (index < 0)
                    {
                        index = current.Count;
                        current.Add(updated);
                    }
                    else current[index] = updated;
                    if (!list.GetItemChecked(list.SelectedIndex)) list.SetItemChecked(list.SelectedIndex, true);
                    UpdateLinks(index);
                }
                linkList.SelectedIndexChanged += (sender, args) => editLink.Enabled = removeLink.Enabled = linkList.SelectedIndex >= 0;
                addLink.Click += (sender, args) => EditLink(-1);
                editLink.Click += (sender, args) => EditLink(linkList.SelectedIndex);
                removeLink.Click += (sender, args) =>
                {
                    int index = linkList.SelectedIndex;
                    if (index < 0) return;
                    SelectedLinks()?.RemoveAt(index);
                    UpdateLinks(index);
                };
                list.ItemCheck += (sender, args) =>
                {
                    int count = list.CheckedItems.Count - (args.CurrentValue == CheckState.Checked ? 1 : 0) +
                        (args.NewValue == CheckState.Checked ? 1 : 0);
                    apply.Enabled = count >= 2;
                };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var remove = new Button { Text = "Remove choice", AutoSize = true, DialogResult = DialogResult.No, Visible = existing != null };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply, remove });
                var recruitmentActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
                recruitmentActions.Controls.AddRange(new Control[] { addLink, editLink, removeLink });
                var labelEditor = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2 };
                labelEditor.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                labelEditor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                labelEditor.Controls.Add(new Label { Text = "Menu label (optional)", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
                labelEditor.Controls.Add(menuLabel, 1, 0);
                labelEditor.Controls.Add(hideEver, 1, 1);
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(header, 0, 0);
                layout.Controls.Add(list, 0, 1);
                layout.Controls.Add(labelEditor, 0, 2);
                layout.Controls.Add(linkList, 0, 3);
                layout.Controls.Add(recruitmentActions, 0, 4);
                layout.Controls.Add(actions, 0, 5);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                var result = dialog.ShowDialog(owner);
                if (result == DialogResult.OK)
                {
                    var ids = list.CheckedIndices.Cast<int>().Select(index => rewards[index].Id).ToArray();
                    source.ExclusiveReward = new ExclusiveFloorReward
                    {
                        Floor = (int)floor.Value,
                        RewardIds = ids,
                        MenuOnlyOptions = menuOnly.Where(pair => ids.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value),
                        OptionLabels = labels.Where(pair => ids.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value),
                        ProfileLinks = links.Where(pair => ids.Contains(pair.Key) && pair.Value.Count > 0)
                            .ToDictionary(pair => pair.Key, pair => pair.Value.ToArray())
                    };
                }
                else if (result == DialogResult.No)
                    source.ExclusiveReward = null;
            }
        }

        private void EditFloorRecruitments(Form owner, SimpleProgressObjective source, int floor,
            List<GameProgressTab> tabs, bool automaticProgress = false)
        {
            bool IsEditedLink(FloorRecruitment link) => link.Floor == floor &&
                ((link.Scope != ProfileLinkScope.Recruitment) == automaticProgress);
            var reserved = new List<ProfileRecruitmentLink>();
            var rows = tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives).ToList();
            reserved.AddRange(rows.Where(row => row.ExclusiveReward != null)
                .SelectMany(row => row.ExclusiveReward.RewardIds.SelectMany(row.ExclusiveReward.LinksFor)));
            reserved.AddRange(rows.SelectMany(row => row.FloorRecruitments.Where(link => row != source || !IsEditedLink(link))));
            reserved.AddRange(rows.Select(row => row.ThisRunProfileLink).Where(link => link != null));
            var links = source.FloorRecruitments.Where(IsEditedLink).Cast<ProfileRecruitmentLink>().ToList();
            string caption = automaticProgress ? "Automatic CG / Clear" : "Automatic recruitment";
            using (var dialog = new Form
            {
                Text = caption + " — " + source.Title, ClientSize = new Size(495, 300),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var heading = new Label { Text = caption + " at floor " + floor, AutoSize = true };
                var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true,
                    AccessibleName = automaticProgress ? "Floor CG and clear links" : "Floor recruitment links" };
                var add = new Button { Text = automaticProgress ? "Add profile link…" : "Add character…", AutoSize = true };
                var edit = new Button { Text = "Edit link…", AutoSize = true };
                var remove = new Button { Text = "Remove link", AutoSize = true };
                var save = new Button { Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
                actions.Controls.AddRange(new Control[] { add, edit, remove, save, cancel });
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(heading, 0, 0);
                layout.Controls.Add(list, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                void RefreshActions() => edit.Enabled = remove.Enabled = list.SelectedIndex >= 0;
                void RefreshLinks(int index)
                {
                    list.Items.Clear();
                    foreach (var link in links)
                        list.Items.Add((automaticProgress ? (link.Scope == ProfileLinkScope.Cg ? "CG" : "Character clear") + " — " : "") +
                            link.Character + " — " + ProfileLinkStep(link));
                    list.SelectedIndex = Math.Min(links.Count - 1, index);
                    RefreshActions();
                }
                void EditLink(int index)
                {
                    var unavailable = reserved.Concat(links.Where((link, position) => position != index)).ToList();
                    var linkBefore = index >= 0 ? links[index] : null;
                    var updated = EditRecruitmentLink(dialog, linkBefore, unavailable, automaticProgress: automaticProgress);
                    if (index >= 0)
                    {
                        if (updated == null) links.RemoveAt(index);
                        else links[index] = updated;
                    }
                    else if (updated != null)
                    {
                        links.Add(updated);
                        index = links.Count - 1;
                    }
                    RefreshLinks(index);
                }
                list.SelectedIndexChanged += (sender, args) => RefreshActions();
                add.Click += (sender, args) => EditLink(-1);
                edit.Click += (sender, args) => EditLink(list.SelectedIndex);
                remove.Click += (sender, args) =>
                {
                    int index = list.SelectedIndex;
                    if (index < 0) return;
                    links.RemoveAt(index);
                    RefreshLinks(index);
                };
                RefreshLinks(0);
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                source.FloorRecruitments = source.FloorRecruitments.Where(link => !IsEditedLink(link))
                    .Concat(links.Select(link => new FloorRecruitment
                    {
                        Floor = floor, Character = link.Character, CaptureStep = link.CaptureStep, CaptureStepId = link.CaptureStepId,
                        ProfileCg = link.ProfileCg, ProfileCgId = link.ProfileCgId,
                        ProfileClear = link.ProfileClear, ProfileClearId = link.ProfileClearId,
                        ConfirmRecruitmentLoss = link.ConfirmRecruitmentLoss
                    }))
                    .OrderBy(link => link.Floor).ToArray();
            }
        }

        private static IEnumerable<Dictionary<string, object>> RecruitmentEntries(Dictionary<string, object> character)
        {
            if (GetBoolean(character, "StartsRecruited") || !character.TryGetValue("CaptureRequirements", out object requirements))
                return Enumerable.Empty<Dictionary<string, object>>();
            return AsObjectList(requirements)?.OfType<Dictionary<string, object>>() ?? Enumerable.Empty<Dictionary<string, object>>();
        }

        private static IEnumerable<IGrouping<string, Dictionary<string, object>>> CheckableStepGroups(
            IEnumerable<Dictionary<string, object>> steps) =>
            steps.Where(step => RequirementDialog.IsCheckable(step) && !string.IsNullOrWhiteSpace(GetString(step, "Description")))
                .GroupBy(step => GetString(step, "Description"), StringComparer.Ordinal);

        private IEnumerable<Dictionary<string, object>> ProfileLinkEntries(Dictionary<string, object> profile, ProfileLinkScope type)
        {
            if (profile == null) return Enumerable.Empty<Dictionary<string, object>>();
            switch (type)
            {
                case ProfileLinkScope.Cg: return GetCgEntries(profile);
                case ProfileLinkScope.CharacterClear:
                    return GetObjectList(profile, "Requirements").Where(step =>
                        !string.Equals(GetString(step, "Description").Trim(), "none", StringComparison.OrdinalIgnoreCase));
                default: return RecruitmentEntries(profile);
            }
        }

        private Dictionary<string, object> FindLinkCharacter(string name) =>
            characters.FirstOrDefault(record => string.Equals(GetString(record, "Name"), name, StringComparison.OrdinalIgnoreCase));

        private IEnumerable<Dictionary<string, object>> ResolveEditorProfileSteps(Dictionary<string, object> profile, ProfileRecruitmentLink link) =>
            ProfileLinkEntries(profile, link.Scope).Where(step => RequirementDialog.IsCheckable(step) &&
                link.MatchesStep(GetString(step, "Id"), GetString(step, "Description")));

        private static IEnumerable<string> SharedStepIds(IEnumerable<Dictionary<string, object>> steps) =>
            steps.Select(step => GetString(step, "SharedStepId")).Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal);

        private ProfileRecruitmentLink EditRecruitmentLink(Form owner, ProfileRecruitmentLink existing, List<ProfileRecruitmentLink> unavailable,
            bool allowProfileSteps = false, bool automaticProgress = false, bool thisRun = false)
        {
            var profiles = characters.Where(record => GetString(record, "Name").Length > 0)
                .OrderBy(record => GetString(record, "Name"), StringComparer.CurrentCultureIgnoreCase).ToList();
            var reservedSharedSteps = new HashSet<string>(StringComparer.Ordinal);
            foreach (var link in unavailable)
                reservedSharedSteps.UnionWith(SharedStepIds(ResolveEditorProfileSteps(FindLinkCharacter(link.Character), link)));

            using (var dialog = new Form
            {
                Text = thisRun ? "Link This run to profile step" : allowProfileSteps || automaticProgress ? "Link profile step" : "Link recruitment", ClientSize = new Size(520, 220),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, ShowInTaskbar = false
            })
            {
                var target = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Profile step type" };
                target.Items.AddRange(new[] { "Recruitment", "CG", "Character clear" });
                if (automaticProgress) target.Items.RemoveAt((int)ProfileLinkScope.Recruitment);
                target.SelectedIndex = (int)(existing != null ? existing.Scope :
                    automaticProgress ? ProfileLinkScope.Cg : ProfileLinkScope.Recruitment) - (automaticProgress ? 1 : 0);
                ProfileLinkScope TargetType() => (ProfileLinkScope)(target.SelectedIndex + (automaticProgress ? 1 : 0));
                var profile = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Profile character" };
                var step = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
                var stepLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left };
                var help = new Label { AutoSize = true };
                var confirm = new CheckBox { Text = "Confirm before undoing recruitment", AutoSize = true, Checked = existing?.ConfirmRecruitmentLoss == true };
                var apply = new Button { Text = "Apply", AutoSize = true, DialogResult = DialogResult.OK, Enabled = false };
                var remove = new Button
                {
                    Text = "Remove link", AutoSize = true, DialogResult = DialogResult.No,
                    Visible = existing != null && (thisRun || !allowProfileSteps && !automaticProgress)
                };
                var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
                var candidates = new List<(string Name, object[] Steps)>();
                IEnumerable<object> TargetSteps(Dictionary<string, object> record)
                {
                    var type = TargetType();
                    bool recruitment = type == ProfileLinkScope.Recruitment;
                    var entries = ProfileLinkEntries(record, type).ToList();
                    var reserved = unavailable.Where(link => link.Scope == type &&
                        string.Equals(link.Character, GetString(record, "Name"), StringComparison.OrdinalIgnoreCase)).ToList();
                    var individualSteps = CheckableStepGroups(entries).SelectMany(group =>
                    {
                        bool ambiguous = group.Count() > 1;
                        return group.Where(entry => !reservedSharedSteps.Contains(GetString(entry, "SharedStepId")))
                            .Select(entry => new ProfileStepChoice { Text = group.Key, Id = GetString(entry, "Id"), AmbiguousText = ambiguous })
                            .Where(choice => (!ambiguous || choice.Id.Length > 0) &&
                                !reserved.Any(link => link.MatchesStep(choice.Id, choice.Text))).Cast<object>();
                    });
                    if (!recruitment || thisRun || reserved.Count > 0) return individualSteps;
                    var checkable = entries.Where(RequirementDialog.IsCheckable).ToList();
                    return checkable.Count > 0 && !reservedSharedSteps.Overlaps(SharedStepIds(checkable))
                        ? individualSteps.Concat(new object[] { allRecruitmentSteps }) : individualSteps;
                }
                ProfileRecruitmentLink CreateLink(string character, ProfileStepChoice choice)
                {
                    var link = new ProfileRecruitmentLink
                    {
                        Character = character,
                        CaptureStep = TargetType() == ProfileLinkScope.Recruitment ? choice?.Text : null,
                        ProfileCg = TargetType() == ProfileLinkScope.Cg ? choice?.Text : null,
                        ProfileClear = TargetType() == ProfileLinkScope.CharacterClear ? choice?.Text : null,
                        ConfirmRecruitmentLoss = !thisRun && TargetType() == ProfileLinkScope.Recruitment && confirm.Checked
                    };
                    if (!string.IsNullOrEmpty(choice?.Id)) link.UseStepId(choice.Id);
                    return link;
                }
                void RefreshProfiles(string preferredName, ProfileRecruitmentLink preferredStep)
                {
                    candidates = profiles.Select(record => (Name: GetString(record, "Name"), Steps: TargetSteps(record).ToArray()))
                        .Where(record => record.Steps.Length > 0).ToList();
                    profile.Items.Clear();
                    profile.Items.AddRange(candidates.Select(candidate => (object)candidate.Name).ToArray());
                    int index = candidates.FindIndex(candidate => string.Equals(candidate.Name, preferredName, StringComparison.OrdinalIgnoreCase));
                    profile.SelectedIndex = index < 0 && candidates.Count == 1 ? 0 : index;
                    if (preferredStep != null)
                        step.SelectedItem = preferredStep.HasSpecificStep
                            ? (object)step.Items.OfType<ProfileStepChoice>().FirstOrDefault(choice => preferredStep.MatchesStep(choice.Id, choice.Text))
                            : allRecruitmentSteps;
                    confirm.Visible = !thisRun && TargetType() == ProfileLinkScope.Recruitment;
                    stepLabel.Text = step.AccessibleName = TargetType() == ProfileLinkScope.Cg ? "CG entry" :
                        TargetType() == ProfileLinkScope.CharacterClear ? "Character clear step" : "Recruitment step";
                    help.Text = "Add a checkable entry of this type or free an existing linked entry.";
                    help.Visible = candidates.Count == 0;
                }
                profile.SelectedIndexChanged += (sender, args) =>
                {
                    step.Items.Clear();
                    if (profile.SelectedIndex >= 0) step.Items.AddRange(candidates[profile.SelectedIndex].Steps);
                    step.Enabled = step.Items.Count > 0;
                    if (step.Items.Count == 1 || (step.Items.Count == 2 && ReferenceEquals(step.Items[1], allRecruitmentSteps)))
                        step.SelectedIndex = 0;
                    apply.Enabled = step.SelectedIndex >= 0;
                };
                step.SelectedIndexChanged += (sender, args) => apply.Enabled = step.SelectedIndex >= 0;
                target.SelectedIndexChanged += (sender, args) => RefreshProfiles(profile.SelectedItem as string, null);
                RefreshProfiles(existing?.Character, existing);
                step.Enabled = step.Items.Count > 0;
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2, RowCount = 6 };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                if (allowProfileSteps || automaticProgress)
                {
                    layout.Controls.Add(new Label { Text = "Link to", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
                    layout.Controls.Add(target, 1, 0);
                }
                layout.Controls.Add(new Label { Text = "Character", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
                layout.Controls.Add(profile, 1, 1);
                layout.Controls.Add(stepLabel, 0, 2);
                layout.Controls.Add(step, 1, 2);
                layout.Controls.Add(confirm, 1, 3);
                layout.Controls.Add(help, 0, 4);
                layout.SetColumnSpan(help, 2);
                var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                actions.Controls.AddRange(new Control[] { cancel, apply, remove });
                layout.Controls.Add(actions, 0, 5);
                layout.SetColumnSpan(actions, 2);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                var result = dialog.ShowDialog(owner);
                if (result == DialogResult.No) return null;
                if (result != DialogResult.OK) return existing;
                return CreateLink((string)profile.SelectedItem, step.SelectedItem as ProfileStepChoice);
            }
        }

        private static IEnumerable<ProgressRewardLink> RewardChoices(string sourceId, int floor, IEnumerable<GameProgressTab> tabs)
        {
            bool isFloor = floor > 0;
            bool IsLinked(string milestoneId, string dungeonId, int linkedFloor) =>
                isFloor ? dungeonId == sourceId && linkedFloor == floor : milestoneId == sourceId;
            bool CanLink(string milestoneId, string dungeonId, int linkedFloor) =>
                (string.IsNullOrEmpty(milestoneId) && string.IsNullOrEmpty(dungeonId)) || IsLinked(milestoneId, dungeonId, linkedFloor);
            var exclusiveRewards = new HashSet<string>(tabs.SelectMany(tab => tab.Sections).SelectMany(section => section.Objectives)
                .Where(row => row.ExclusiveReward != null).SelectMany(row => row.ExclusiveReward.RewardIds), StringComparer.Ordinal);
            foreach (var tab in tabs)
                foreach (var section in tab.Sections)
                    foreach (var reward in section.Objectives)
                    {
                        if (!GameProgressContents.ValidObjective(reward) || reward.Id == sourceId ||
                            reward.IsNumber || reward.AffectsCampaignClears ||
                            (!reward.TrackCurrentPlaythrough && (!isFloor || !reward.TrackEver)) ||
                            reward.Threshold != 0 || reward.ProgressMaximum > 0 ||
                            reward.PrerequisiteObjectiveId != null || section.Objectives.Any(row => row.PrerequisiteObjectiveId == reward.Id) ||
                            exclusiveRewards.Contains(reward.Id) ||
                            !CanLink(reward.EarnedAtMilestoneId, reward.EarnedAtDungeonId, reward.EarnedAtFloor))
                            continue;
                        yield return new ProgressRewardLink
                        {
                            Caption = tab.Title + " / " + section.Title + " — " + reward.Title,
                            Linked = IsLinked(reward.EarnedAtMilestoneId, reward.EarnedAtDungeonId, reward.EarnedAtFloor),
                            SetLinked = linked =>
                            {
                                if (isFloor)
                                {
                                    reward.EarnedAtDungeonId = linked ? sourceId : null;
                                    reward.EarnedAtFloor = linked ? floor : 0;
                                }
                                else reward.EarnedAtMilestoneId = linked ? sourceId : null;
                            }
                        };
                    }
        }
    }
}
