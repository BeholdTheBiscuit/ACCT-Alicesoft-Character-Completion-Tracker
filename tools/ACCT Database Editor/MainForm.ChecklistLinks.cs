using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm
    {
        private static readonly (string Key, string Label)[] checklistSections =
        {
            ("CaptureRequirements", "Recruitment"),
            ("Requirements", "Character Clear"),
            ("CGList", "CG / Events")
        };

        private static bool CanLinkChecklistEntry(Dictionary<string, object> character, string key, Dictionary<string, object> entry)
        {
            string description = GetString(entry, "Description").Trim();
            return description.Length > 0 && RequirementDialog.IsCheckable(entry) &&
                (key != "CaptureRequirements" || !GetBoolean(character, "StartsRecruited")) &&
                (key != "Requirements" || !description.Equals("none", StringComparison.OrdinalIgnoreCase));
        }

        private void EditRequirements(string key, string title)
        {
            if (currentIndex < 0) return;
            StoreCurrent();
            var source = (Character: characters[currentIndex], Key: key);
            var draft = new Dictionary<(Dictionary<string, object> Character, string Key), List<Dictionary<string, object>>>();
            var changed = new HashSet<(Dictionary<string, object> Character, string Key)> { source };

            List<Dictionary<string, object>> Entries(Dictionary<string, object> character, string section)
            {
                var location = (character, section);
                if (!draft.TryGetValue(location, out var entries))
                {
                    entries = CopyRecords(section == "CGList" ? GetCgEntries(character) : GetObjectList(character, section));
                    draft.Add(location, entries);
                }
                return entries;
            }

            RequirementDialog editor = null;
            void EditLink(Dictionary<string, object> entry)
            {
                var choices = (from character in characters
                               from section in checklistSections
                               from step in Entries(character, section.Key)
                               where step != entry && CanLinkChecklistEntry(character, section.Key, step)
                               select new ChecklistLinkChoice
                               {
                                   Character = character, Key = section.Key, Section = section.Label, Step = step
                               }).ToList();
                string group = GetString(entry, "SharedStepId");
                var target = ChooseChecklistLink(editor, choices, group, out bool unlink);
                if (unlink) entry.Remove("SharedStepId");
                if (target == null) return;
                string targetGroup = GetString(target.Step, "SharedStepId");
                if (targetGroup.Length == 0)
                {
                    targetGroup = group.Length > 0 ? group : Guid.NewGuid().ToString("N");
                    target.Step["SharedStepId"] = targetGroup;
                    changed.Add((target.Character, target.Key));
                }
                entry["SharedStepId"] = targetGroup;
            }

            using (editor = new RequirementDialog(title, Entries(source.Character, key), EditLink,
                entry => CanLinkChecklistEntry(source.Character, key, entry)))
                if (editor.ShowDialog(this) != DialogResult.OK) return;

            foreach (var location in changed)
                location.Character[location.Key] = draft[location].Cast<object>().ToList();
            MarkDirty();
            RenderCurrent();
        }

        private sealed class ChecklistLinkChoice
        {
            internal Dictionary<string, object> Character { get; set; }
            internal string Key { get; set; }
            internal string Section { get; set; }
            internal Dictionary<string, object> Step { get; set; }
            internal string Name => GetString(Character, "Name");
            public override string ToString() => GetString(Step, "Description");
        }

        private static ChecklistLinkChoice ChooseChecklistLink(Form owner, List<ChecklistLinkChoice> choices,
            string currentGroup, out bool unlink)
        {
            using (var dialog = new Form
            {
                Text = "Link checklist step", ClientSize = new Size(640, 310), MinimumSize = new Size(560, 335),
                StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2 };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var linked = choices.Where(choice => currentGroup.Length > 0 && GetString(choice.Step, "SharedStepId") == currentGroup).ToList();
                var summary = new TextBox
                {
                    Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
                    Text = linked.Count == 0 ? "No linked checkmarks." : string.Join(Environment.NewLine,
                        linked.Select(choice => $"{choice.Name} · {choice.Section} · {choice}"))
                };
                layout.Controls.Add(new Label { Text = "Current links", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
                layout.Controls.Add(summary, 1, 0);
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
                var character = AddSelector("Character", 1);
                var section = AddSelector("Checklist", 2);
                var step = AddSelector("Passage", 3);
                var description = new TextBox { Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };
                layout.Controls.Add(description, 1, 4);
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

                var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
                var apply = new Button { Text = "Link", DialogResult = DialogResult.OK, Enabled = false, AutoSize = true };
                var remove = new Button { Text = "Unlink this entry", DialogResult = DialogResult.No, Enabled = currentGroup.Length > 0, AutoSize = true };
                actions.Controls.AddRange(new Control[] { cancel, apply, remove });
                layout.Controls.Add(actions, 0, 5);
                layout.SetColumnSpan(actions, 2);
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                dialog.Controls.Add(layout);
                dialog.CancelButton = cancel;
                dialog.AcceptButton = apply;

                character.SelectedIndexChanged += (sender, args) =>
                {
                    section.Items.Clear();
                    section.Items.AddRange(choices.Where(choice => choice.Name == character.SelectedItem as string)
                        .Select(choice => choice.Section).Distinct().Cast<object>().ToArray());
                    section.SelectedIndex = section.Items.Count > 0 ? 0 : -1;
                };
                section.SelectedIndexChanged += (sender, args) =>
                {
                    step.Items.Clear();
                    step.Items.AddRange(choices.Where(choice => choice.Name == character.SelectedItem as string &&
                        choice.Section == section.SelectedItem as string).Cast<object>().ToArray());
                    step.SelectedIndex = step.Items.Count > 0 ? 0 : -1;
                };
                step.SelectedIndexChanged += (sender, args) =>
                {
                    apply.Enabled = step.SelectedItem is ChecklistLinkChoice;
                    description.Text = step.SelectedItem?.ToString() ?? "";
                };
                character.Items.AddRange(choices.Select(choice => choice.Name).Distinct()
                    .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray());
                if (linked.Count > 0)
                {
                    character.SelectedItem = linked[0].Name;
                    section.SelectedItem = linked[0].Section;
                    step.SelectedItem = linked[0];
                }
                var result = dialog.ShowDialog(owner);
                unlink = result == DialogResult.No;
                return result == DialogResult.OK ? step.SelectedItem as ChecklistLinkChoice : null;

                ComboBox AddSelector(string caption, int row)
                {
                    var box = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = caption };
                    layout.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
                    layout.Controls.Add(box, 1, row);
                    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    return box;
                }
            }
        }
    }
}
