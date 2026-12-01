using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed class SkillMetadataValuesDialog : Form
    {
        private readonly Dictionary<string, object> skill;
        private readonly Dictionary<string, object> values;
        private readonly List<Dictionary<string, object>> definitions;
        private readonly Dictionary<string, Control> editors = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);

        public SkillMetadataValuesDialog(Dictionary<string, object> skill, List<Dictionary<string, object>> definitions)
        {
            this.skill = skill;
            if (skill.TryGetValue("Metadata", out object stored) && stored is Dictionary<string, object> existing)
                values = new Dictionary<string, object>(existing);
            else
                values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            this.definitions = definitions ?? new List<Dictionary<string, object>>();
            Text = "Skill metadata values";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            MinimumSize = new Size(420, 260);
            ClientSize = new Size(520, Math.Min(620, Math.Max(260, 145 + this.definitions.Count * 62)));

            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(14),
                ColumnCount = 2,
                RowCount = 1
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.Controls.Add(new Label
            {
                Text = "Optional values for this game's skill metadata. Leave a field empty when it does not apply.",
                AutoSize = true,
                Dock = DockStyle.Fill
            }, 0, 0);
            content.SetColumnSpan(content.GetControlFromPosition(0, 0), 2);
            content.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            foreach (var definition in this.definitions)
            {
                string key = Get(definition, "Key");
                if (string.IsNullOrWhiteSpace(key)) continue;
                string fieldType = Get(definition, "Type");
                string fieldLabel = Get(definition, "Label");
                int row = content.RowCount++;
                content.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                content.Controls.Add(new Label { Text = fieldLabel, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);

                Control input;
                if (string.Equals(fieldType, "Boolean", StringComparison.OrdinalIgnoreCase))
                {
                    var check = new CheckBox { ThreeState = true, AutoSize = true, Text = "Yes / No / not set", Anchor = AnchorStyles.Left };
                    if (values.TryGetValue(key, out object raw) && raw is bool flag)
                        check.CheckState = flag ? CheckState.Checked : CheckState.Unchecked;
                    else
                        check.CheckState = CheckState.Indeterminate;
                    input = check;
                }
                else
                {
                    var text = new TextBox { Dock = DockStyle.Top };
                    if (values.TryGetValue(key, out object raw)) text.Text = Convert.ToString(raw) ?? "";
                    input = text;
                }
                editors[key] = input;
                content.Controls.Add(input, 1, row);
            }

            var save = new Button { Text = "Save", AutoSize = true };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
            save.Click += (s, e) =>
            {
                foreach (var pair in editors)
                {
                    var check = pair.Value as CheckBox;
                    if (check != null)
                    {
                        if (check.CheckState == CheckState.Indeterminate) values.Remove(pair.Key);
                        else values[pair.Key] = check.CheckState == CheckState.Checked;
                    }
                    else
                    {
                        string value = (pair.Value as TextBox)?.Text ?? "";
                        if (string.IsNullOrWhiteSpace(value)) values.Remove(pair.Key);
                        else values[pair.Key] = value;
                    }
                }
                if (values.Count == 0) skill.Remove("Metadata");
                else skill["Metadata"] = values;
                DialogResult = DialogResult.OK;
                Close();
            };
            var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(8, 4, 8, 4) };
            footer.Controls.Add(save);
            footer.Controls.Add(cancel);
            var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            viewport.Controls.Add(content);
            var root = new Panel { Dock = DockStyle.Fill };
            root.Controls.Add(viewport);
            root.Controls.Add(footer);
            Controls.Add(root);
            AcceptButton = save;
            CancelButton = cancel;
        }

        private static string Get(Dictionary<string, object> item, string key)
        {
            return item != null && item.TryGetValue(key, out object value) ? Convert.ToString(value) ?? "" : "";
        }
    }
}
