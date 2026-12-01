using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    internal sealed class SkillsDialog : Form
    {
        private readonly List<Dictionary<string, object>> skills;
        private readonly List<Dictionary<string, object>> metadataDefinitions;
        private readonly ListBox list = new ListBox();
        private readonly TextBox name = new TextBox();
        private readonly TextBox description = new TextBox();
        private readonly Button editMetadata = new Button { Text = "Edit metadata values…", AutoSize = true };
        private bool loading;

        public SkillsDialog(List<Dictionary<string, object>> skills, List<Dictionary<string, object>> metadataDefinitions)
        {
            this.skills = skills ?? new List<Dictionary<string, object>>();
            this.metadataDefinitions = metadataDefinitions ?? new List<Dictionary<string, object>>();
            Text = "Skill names and tooltips";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = new Size(500, 320);
            ClientSize = new Size(740, 460);
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            Shown += (s, e) =>
            {
                FitToWorkingArea();
                // WinForms may rescale SplitterDistance with the form's font/DPI.
                // Set the divider after the dialog has completed its initial layout.
                BeginInvoke((Action)(() => SetInitialSplitterPosition(split)));
            };
            list.Dock = DockStyle.Fill;
            list.SelectedIndexChanged += (s, e) => LoadSelection();
            foreach (var skill in this.skills) list.Items.Add(DisplayName(skill));
            split.Panel1.Controls.Add(list);

            var edit = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(10) };
            edit.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            edit.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            edit.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            edit.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            edit.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            edit.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            edit.Controls.Add(new Label { Text = "Skill name", AutoSize = true }, 0, 0);
            name.Dock = DockStyle.Fill;
            edit.Controls.Add(name, 0, 1);
            editMetadata.Text = this.metadataDefinitions.Count == 0 ? "No skill metadata fields configured" : "Edit metadata values…";
            editMetadata.Enabled = this.metadataDefinitions.Count > 0;
            editMetadata.Click += (s, e) => EditMetadataValues();
            edit.Controls.Add(editMetadata, 0, 2);
            var formatting = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false };
            formatting.Controls.Add(new Label { Text = "Description · Select text first.", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
            TextEmphasisToolbar.AddButtons(formatting, description);
            edit.Controls.Add(formatting, 0, 3);
            description.Multiline = true; description.AcceptsReturn = true; description.WordWrap = true;
            description.ScrollBars = ScrollBars.Vertical; description.Dock = DockStyle.Fill;
            description.TextChanged += (s, e) =>
            {
                if (!loading && list.SelectedIndex >= 0 && list.SelectedIndex < skills.Count)
                    skills[list.SelectedIndex]["Description"] = InlineEmphasis.NormalizeLineEndings(description.Text);
            };
            edit.Controls.Add(description, 0, 4);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight };
            var add = new Button { Text = "Add", AutoSize = true };
            var remove = new Button { Text = "Remove", AutoSize = true };
            add.Click += (s, e) => AddSkill();
            remove.Click += (s, e) => RemoveSkill();
            actions.Controls.Add(add); actions.Controls.Add(remove);
            edit.Controls.Add(actions, 0, 5);
            split.Panel2.Controls.Add(edit);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(8, 4, 8, 4)
            };
            var ok = new Button { Text = "Save", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            ok.Click += (s, e) =>
            {
                StoreSelection();
                if (skills.Any(skill => skill == null || string.IsNullOrWhiteSpace(Convert.ToString(skill.TryGetValue("Name", out object n) ? n : null))))
                {
                    EditorDialogs.Notice(this, "Each skill needs a name.", "Missing skill name", SystemIcons.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(split, 0, 0);
            layout.Controls.Add(buttons, 0, 1);
            Controls.Add(layout);
            AcceptButton = ok; CancelButton = cancel;
            FormClosing += (s, e) => StoreSelection();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        private void FitToWorkingArea()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            // Keep this editor dialog compact enough to fit on smaller displays and
            // leave room for the taskbar and window frame. The previous 780x560
            // starting size was troublesome on scaled laptop displays.
            int width = Math.Min(Width, Math.Max(1, area.Width - 48));
            int height = Math.Min(Height, Math.Max(1, area.Height - 72));
            MinimumSize = new Size(Math.Min(500, width), Math.Min(320, height));
            Size = new Size(width, height);
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        }

        private static void SetInitialSplitterPosition(SplitContainer split)
        {
            if (split.IsDisposed || split.ClientSize.Width <= 0) return;
            const int desiredLeftWidth = 250;
            // Both panels and the divider must fit inside the 500-pixel minimum window.
            const int minimumListWidth = 140;
            const int minimumEditorWidth = 280;
            int maxLeftWidth = split.ClientSize.Width - minimumEditorWidth - split.SplitterWidth;
            if (maxLeftWidth < minimumListWidth) return;

            // The SplitContainer is created at a tiny temporary size. Apply its
            // constraints only now, after it has received its real on-screen size.
            int distance = Math.Max(minimumListWidth, Math.Min(desiredLeftWidth, maxLeftWidth));
            split.SplitterDistance = distance;
            split.Panel1MinSize = minimumListWidth;
            split.Panel2MinSize = minimumEditorWidth;
        }

        private static string DisplayName(Dictionary<string, object> skill)
        {
            return skill != null && skill.TryGetValue("Name", out object value) ? Convert.ToString(value) : "(unnamed skill)";
        }

        private void LoadSelection()
        {
            if (loading) return;
            loading = true;
            var item = list.SelectedIndex >= 0 && list.SelectedIndex < skills.Count ? skills[list.SelectedIndex] : null;
            name.Text = item != null && item.TryGetValue("Name", out object n) ? Convert.ToString(n) : "";
            string text = item != null && item.TryGetValue("Description", out object d) ? Convert.ToString(d) : "";
            description.Text = InlineEmphasis.NormalizeLineEndings(text).Replace("\n", Environment.NewLine);
            editMetadata.Enabled = item != null && metadataDefinitions.Count > 0;
            loading = false;
        }

        private void StoreSelection()
        {
            if (loading || list.SelectedIndex < 0 || list.SelectedIndex >= skills.Count) return;
            int index = list.SelectedIndex;
            skills[index]["Name"] = name.Text;
            list.Items[index] = string.IsNullOrWhiteSpace(name.Text) ? "(unnamed skill)" : name.Text;
            list.SelectedIndex = index;
        }

        private void EditMetadataValues()
        {
            StoreSelection();
            int index = list.SelectedIndex;
            if (index < 0 || index >= skills.Count) return;
            using (var dialog = new SkillMetadataValuesDialog(skills[index], metadataDefinitions))
                dialog.ShowDialog(this);
        }

        private void AddSkill()
        {
            StoreSelection();
            var item = new Dictionary<string, object> { ["Name"] = "", ["Description"] = "" };
            skills.Add(item); list.Items.Add("(unnamed skill)"); list.SelectedIndex = list.Items.Count - 1;
            name.Focus();
        }

        private void RemoveSkill()
        {
            StoreSelection();
            int index = list.SelectedIndex;
            if (index < 0) return;
            skills.RemoveAt(index); list.Items.RemoveAt(index);
            if (list.Items.Count > 0) list.SelectedIndex = Math.Min(index, list.Items.Count - 1);
            else { name.Clear(); description.Clear(); editMetadata.Enabled = false; }
        }

    }
}
