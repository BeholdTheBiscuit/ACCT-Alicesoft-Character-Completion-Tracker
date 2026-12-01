using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed class SkillMetadataSettingsDialog : Form
    {
        private readonly List<Dictionary<string, object>> fields;
        private readonly ListBox list = new ListBox();
        private readonly TextBox key = new TextBox();
        private readonly TextBox label = new TextBox();
        private readonly TextBox trueText = new TextBox();
        private readonly TextBox falseText = new TextBox();
        private readonly ComboBox type = new ComboBox();
        private readonly ComboBox icon = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private int selectedField = -1;
        private readonly CheckBox showInTooltip = new CheckBox { Text = "Show in tooltip", AutoSize = true, Checked = true };
        private readonly CheckBox showTrueValue = new CheckBox { Text = "Show true values", AutoSize = true, Checked = true };
        private bool loading;

        public SkillMetadataSettingsDialog(List<Dictionary<string, object>> fields)
        {
            this.fields = fields ?? new List<Dictionary<string, object>>();
            Text = "Skill metadata for this game";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            MinimumSize = new Size(660, 430);
            ClientSize = new Size(760, 500);

            var split = new SplitContainer { Dock = DockStyle.Fill, Padding = new Padding(8) };
            Shown += (s, e) => BeginInvoke((Action)(() =>
            {
                if (!split.IsDisposed && split.ClientSize.Width > 420)
                    split.SplitterDistance = Math.Min(260, split.ClientSize.Width - 320);
            }));
            list.Dock = DockStyle.Fill;
            list.SelectedIndexChanged += (s, e) => LoadSelected();
            foreach (var field in this.fields) list.Items.Add(Display(field));
            split.Panel1.Controls.Add(list);

            var listButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 42,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(4)
            };
            var add = new Button { Text = "Add field", Width = 96, Height = 28 };
            var remove = new Button { Text = "Remove field", Width = 96, Height = 28 };
            add.Click += (s, e) => AddField();
            remove.Click += (s, e) => RemoveField();
            listButtons.Controls.Add(add);
            listButtons.Controls.Add(remove);
            split.Panel1.Controls.Add(listButtons);

            var editor = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(12),
                ColumnCount = 1,
                RowCount = 14
            };
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            editor.Controls.Add(new Label { Text = "JSON key (stable identifier)", AutoSize = true }, 0, 0);
            key.Dock = DockStyle.Fill;
            editor.Controls.Add(key, 0, 1);
            editor.Controls.Add(new Label { Text = "Label shown in the tooltip", AutoSize = true }, 0, 2);
            label.Dock = DockStyle.Fill;
            editor.Controls.Add(label, 0, 3);
            editor.Controls.Add(new Label { Text = "Value type", AutoSize = true }, 0, 4);
            type.Dock = DockStyle.Fill;
            type.DropDownStyle = ComboBoxStyle.DropDownList;
            type.Items.Add("Text");
            type.Items.Add("Yes / no");
            type.SelectedIndexChanged += (s, e) => showTrueValue.Enabled = type.SelectedIndex == 1;
            editor.Controls.Add(type, 0, 5);
            editor.Controls.Add(new Label { Text = "Tooltip text when yes (optional)", AutoSize = true }, 0, 6);
            trueText.Dock = DockStyle.Fill;
            editor.Controls.Add(trueText, 0, 7);
            editor.Controls.Add(new Label { Text = "Tooltip text when no (optional)", AutoSize = true }, 0, 8);
            falseText.Dock = DockStyle.Fill;
            editor.Controls.Add(falseText, 0, 9);
            editor.Controls.Add(showInTooltip, 0, 10);
            editor.Controls.Add(showTrueValue, 0, 11);
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            editor.Controls.Add(new Label { Text = "Tooltip icon", AutoSize = true }, 0, 12);
            icon.DisplayMember = "Value";
            icon.ValueMember = "Key";
            icon.Items.AddRange(new Dictionary<string, string> {
                ["info"] = "Information (default)", ["none"] = "No icon", ["lock"] = "Lock",
                ["star"] = "Star", ["warning"] = "Warning", ["dungeon"] = "Dungeon"
            }.Select(pair => (object)pair).ToArray());
            icon.Dock = DockStyle.Fill;
            editor.Controls.Add(icon, 0, 13);
            split.Panel2.AutoScroll = true;
            split.Panel2.Controls.Add(editor);

            var save = new Button { Text = "Save", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            save.Click += (s, e) =>
            {
                StoreSelected();
                int incomplete = this.fields.FindIndex(field =>
                    string.IsNullOrWhiteSpace(Get(field, "Key")) || string.IsNullOrWhiteSpace(Get(field, "Label")));
                if (incomplete >= 0)
                {
                    list.SelectedIndex = incomplete;
                    bool missingKey = string.IsNullOrWhiteSpace(key.Text);
                    bool missingLabel = string.IsNullOrWhiteSpace(label.Text);
                    string identifier = missingKey ? label.Text.Trim() : key.Text.Trim();
                    string location = $"Field {incomplete + 1}";
                    if (identifier.Length > 0) location += $" ('{identifier}')";
                    string missing = missingKey && missingLabel ? "a JSON key and a tooltip label"
                        : missingKey ? "a JSON key" : "a tooltip label";
                    EditorDialogs.Notice(this, $"{location} is missing {missing}.", "Incomplete field", SystemIcons.Warning);
                    (missingKey ? key : label).Focus();
                    return;
                }
                var duplicate = this.fields.GroupBy(x => Get(x, "Key"), StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault(g => g.Count() > 1);
                if (duplicate != null)
                {
                    EditorDialogs.Notice(this, "Each metadata field must have a unique JSON key: " + duplicate.Key, "Duplicate key", SystemIcons.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 48,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(8, 4, 8, 4)
            };
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            var root = new Panel { Dock = DockStyle.Fill };
            root.Controls.Add(split);
            root.Controls.Add(footer);
            Controls.Add(root);
            AcceptButton = save;
            CancelButton = cancel;
            FormClosing += (s, e) => StoreSelected();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
            else type.SelectedIndex = 0;
        }

        private static string Get(Dictionary<string, object> item, string name)
        {
            return item != null && item.TryGetValue(name, out object value) ? Convert.ToString(value) ?? "" : "";
        }

        private static string Display(Dictionary<string, object> item)
        {
            string text = Get(item, "Label");
            string fieldKey = Get(item, "Key");
            if (!string.IsNullOrWhiteSpace(text)) return text + "  (" + fieldKey + ")";
            return string.IsNullOrWhiteSpace(fieldKey) ? "(unnamed field)" : fieldKey;
        }

        private void LoadSelected()
        {
            if (loading) return;
            StoreSelected();
            loading = true;
            selectedField = list.SelectedIndex;
            var item = list.SelectedIndex >= 0 && list.SelectedIndex < fields.Count ? fields[list.SelectedIndex] : null;
            key.Text = Get(item, "Key");
            label.Text = Get(item, "Label");
            string fieldType = Get(item, "Type");
            type.SelectedIndex = string.Equals(fieldType, "Boolean", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            trueText.Text = Get(item, "TrueTooltipText");
            falseText.Text = Get(item, "FalseTooltipText");
            string savedIcon = Get(item, "Icon");
            icon.SelectedIndex = Math.Max(0, icon.Items.Cast<KeyValuePair<string, string>>().ToList().FindIndex(pair => pair.Key == savedIcon));
            bool show = true;
            if (item != null && item.TryGetValue("ShowInTooltip", out object showValue) && showValue is bool configuredShow)
                show = configuredShow;
            showInTooltip.Checked = show;
            bool showTrue = true;
            if (item != null && item.TryGetValue("ShowTrueValue", out object showTrueValueRaw) && showTrueValueRaw is bool configuredShowTrue)
                showTrue = configuredShowTrue;
            showTrueValue.Checked = showTrue;
            showTrueValue.Enabled = type.SelectedIndex == 1;
            loading = false;
        }

        private void StoreSelected()
        {
            if (loading || selectedField < 0 || selectedField >= fields.Count) return;
            var item = fields[selectedField];
            item["Key"] = key.Text.Trim();
            item["Label"] = label.Text.Trim();
            item["Type"] = type.SelectedIndex == 1 ? "Boolean" : "Text";
            SetOptional(item, "TrueTooltipText", trueText.Text);
            SetOptional(item, "FalseTooltipText", falseText.Text);
            item["ShowInTooltip"] = showInTooltip.Checked;
            item["ShowTrueValue"] = showTrueValue.Checked;
            item["Icon"] = icon.SelectedItem is KeyValuePair<string, string> selected ? selected.Key : "info";
            loading = true;
            list.Items[selectedField] = Display(item);
            loading = false;
        }

        private static void SetOptional(Dictionary<string, object> item, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) item.Remove(key);
            else item[key] = value.Trim();
        }

        private void AddField()
        {
            StoreSelected();
            var item = new Dictionary<string, object> { ["Key"] = "", ["Label"] = "", ["Type"] = "Text" };
            fields.Add(item);
            list.Items.Add("(new field)");
            list.SelectedIndex = list.Items.Count - 1;
            key.Focus();
        }

        private void RemoveField()
        {
            StoreSelected();
            int index = list.SelectedIndex;
            if (index < 0) return;
            selectedField = -1;
            fields.RemoveAt(index);
            list.Items.RemoveAt(index);
            if (list.Items.Count > 0) list.SelectedIndex = Math.Min(index, list.Items.Count - 1);
            else { key.Clear(); label.Clear(); trueText.Clear(); falseText.Clear(); type.SelectedIndex = 0; }
        }
    }
}
