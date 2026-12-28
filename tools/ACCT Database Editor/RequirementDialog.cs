using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed class RequirementDialog : Form
    {
        private readonly List<Dictionary<string, object>> items;
        private readonly ListBox list = new ListBox();
        private readonly TextBox description = new TextBox();
        private readonly TextBox subNotes = new TextBox();
        private const string StepAlternative = "Alternative to the preceding step: ";
        private const string SectionAlternative = "Alternative to the entire checklist: ";
        private enum EntryKind { Step, Note, Alternative, PreviousStep, WholeSection }
        private readonly ComboBox entryType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button linkStep = new Button { Text = "Link step…", Location = new Point(557, 172), Size = new Size(181, 27) };
        private readonly Action<Dictionary<string, object>> editLink;
        private readonly Func<Dictionary<string, object>, bool> canLink;
        private bool loading;

        public RequirementDialog(string title, List<Dictionary<string, object>> source,
            Action<Dictionary<string, object>> editLink, Func<Dictionary<string, object>, bool> canLink)
        {
            Text = title;
            items = source;
            this.editLink = editLink;
            this.canLink = canLink;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 470);
            MinimumSize = new Size(760, 400);
            FormBorderStyle = FormBorderStyle.Sizable;

            list.Location = new Point(12, 12); list.Size = new Size(230, 380); list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            list.SelectedIndexChanged += (s, e) => { if (!loading) LoadSelected(); };
            var add = ButtonAt("Add", 12, 402); add.Click += (s, e) => AddItem();
            var remove = ButtonAt("Remove", 94, 402); remove.Click += (s, e) => RemoveItem();
            var up = ButtonAt("Up", 176, 402); up.Click += (s, e) => MoveItem(-1);
            var down = ButtonAt("Down", 12, 436); down.Click += (s, e) => MoveItem(1);

            AddTextHeader("Step / note · Select text before using B or I.", description, 1);
            description.Location = new Point(258, 34); description.Size = new Size(485, 110); description.Multiline = true;
            description.ScrollBars = ScrollBars.Vertical; description.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            description.TextChanged += (s, e) => SaveSelected();
            LabelAt("Entry type", 258, 153);
            entryType.Location = new Point(258, 174);
            entryType.Width = 292;
            entryType.Items.AddRange(new object[] { "Checklist step", "Informational note", "Alternative (scope unspecified)",
                "Alternative to the preceding step", "Alternative to the entire checklist" });
            entryType.SelectedIndexChanged += (s, e) =>
            {
                if (loading || list.SelectedIndex < 0 || entryType.SelectedIndex < 0) return;
                var item = items[list.SelectedIndex];
                var kind = (EntryKind)entryType.SelectedIndex;
                item["IsNote"] = kind == EntryKind.Note || kind == EntryKind.PreviousStep || kind == EntryKind.WholeSection;
                item["IsAlternative"] = kind == EntryKind.Alternative;
                if (kind == EntryKind.PreviousStep || kind == EntryKind.WholeSection)
                    item["AlternativeScope"] = kind == EntryKind.PreviousStep ? "previousStep" : "wholeSection";
                else
                    item.Remove("AlternativeScope");
                SaveSelected();
                if (!IsCheckable(item)) item.Remove("SharedStepId");
                UpdateLinkButton();
            };
            linkStep.Click += (sender, args) =>
            {
                editLink(items[list.SelectedIndex]);
                UpdateLinkButton();
            };
            LabelAt("Check either method to satisfy the step or the whole checklist.", 258, 199);
            AddTextHeader("Additional bullets for this step (one per line)", subNotes, 215);
            subNotes.Location = new Point(258, 248); subNotes.Size = new Size(485, 144); subNotes.Multiline = true;
            subNotes.ScrollBars = ScrollBars.Vertical; subNotes.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            subNotes.TextChanged += (s, e) => SaveSelected();
            var done = ButtonAt("Done", 653, 418); done.Anchor = AnchorStyles.Bottom | AnchorStyles.Right; done.DialogResult = DialogResult.OK;
            Controls.AddRange(new Control[] { list, add, remove, up, down, description, entryType, linkStep, subNotes, done });
            AcceptButton = done;
            ReloadList();
        }

        private Button ButtonAt(string text, int x, int y)
        {
            var button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(76, 28),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            Controls.Add(button);
            return button;
        }
        private void LabelAt(string text, int x, int y) { Controls.Add(new Label { Text = text, Location = new Point(x, y), AutoSize = true }); }

        private void AddTextHeader(string caption, TextBox text, int top)
        {
            var header = new FlowLayoutPanel
            {
                Location = new Point(258, top), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false
            };
            header.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
            TextEmphasisToolbar.AddButtons(header, text);
            text.EnabledChanged += (sender, args) => header.Enabled = text.Enabled;
            Controls.Add(header);
        }

        private void ReloadList(int selected = 0)
        {
            loading = true; list.Items.Clear();
            foreach (var item in items) list.Items.Add(Preview(item));
            if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(selected, list.Items.Count - 1));
            loading = false; LoadSelected();
        }
        private void AddItem()
        {
            items.Add(new Dictionary<string, object> { ["Description"] = "", ["IsDone"] = false, ["IsNote"] = false, ["IsAlternative"] = false, ["SubNotes"] = new List<object>() });
            ReloadList(items.Count - 1); description.Focus();
        }
        private void RemoveItem() { if (list.SelectedIndex < 0) return; int i = list.SelectedIndex; items.RemoveAt(i); ReloadList(Math.Max(0, i - 1)); }
        private void MoveItem(int delta)
        {
            int i = list.SelectedIndex, j = i + delta; if (i < 0 || j < 0 || j >= items.Count) return;
            var item = items[i]; items.RemoveAt(i); items.Insert(j, item); ReloadList(j);
        }
        private void LoadSelected()
        {
            loading = true; int i = list.SelectedIndex; bool enabled = i >= 0;
            description.Enabled = subNotes.Enabled = entryType.Enabled = enabled;
            if (enabled)
            {
                var item = items[i];
                var kind = GetKind(item);
                string text = item.TryGetValue("Description", out object d) ? Convert.ToString(d) : "";
                string prefix = ScopePrefix(kind);
                description.Text = text.StartsWith(prefix, StringComparison.Ordinal) ? text.Substring(prefix.Length) : text;
                entryType.SelectedIndex = (int)kind;
                subNotes.Text = item.TryGetValue("SubNotes", out object s) ? string.Join(Environment.NewLine, AsStringList(s)) : "";
            }
            else { description.Clear(); subNotes.Clear(); entryType.SelectedIndex = -1; }
            loading = false;
            UpdateLinkButton();
        }
        private void SaveSelected()
        {
            if (loading || list.SelectedIndex < 0) return;
            var item = items[list.SelectedIndex];
            item["Description"] = ScopePrefix((EntryKind)entryType.SelectedIndex) + description.Text;
            item["SubNotes"] = subNotes.Lines.Where(line => line.Length > 0).Cast<object>().ToList();
            UpdateLinkButton();
            int selected = list.SelectedIndex;
            string caption = Preview(item);
            if (Equals(list.Items[selected], caption)) return;
            loading = true;
            try { list.Items[selected] = caption; }
            finally { loading = false; }
        }

        private void UpdateLinkButton()
        {
            var item = list.SelectedIndex < 0 ? null : items[list.SelectedIndex];
            linkStep.Enabled = item != null && canLink(item);
            linkStep.Text = item != null && item.ContainsKey("SharedStepId") ? "Linked step…" : "Link step…";
        }
        internal static bool IsCheckable(Dictionary<string, object> item)
        {
            var kind = GetKind(item);
            return kind == EntryKind.Step || kind == EntryKind.PreviousStep || kind == EntryKind.WholeSection;
        }

        private static EntryKind GetKind(Dictionary<string, object> item)
        {
            if (item.TryGetValue("AlternativeScope", out object scope))
            {
                if (Equals(scope, "previousStep")) return EntryKind.PreviousStep;
                if (Equals(scope, "wholeSection")) return EntryKind.WholeSection;
            }
            if (item.TryGetValue("IsAlternative", out object alternative) && Equals(alternative, true)) return EntryKind.Alternative;
            if (item.TryGetValue("IsNote", out object note) && Equals(note, true))
            {
                string text = item.TryGetValue("Description", out object d) ? Convert.ToString(d) : "";
                if (text.StartsWith(StepAlternative, StringComparison.Ordinal)) return EntryKind.PreviousStep;
                if (text.StartsWith(SectionAlternative, StringComparison.Ordinal)) return EntryKind.WholeSection;
                return EntryKind.Note;
            }
            return EntryKind.Step;
        }

        private static string ScopePrefix(EntryKind kind)
        {
            if (kind == EntryKind.PreviousStep) return StepAlternative;
            if (kind == EntryKind.WholeSection) return SectionAlternative;
            return "";
        }

        private static string Preview(Dictionary<string, object> item)
        {
            var kind = GetKind(item);
            string prefix = kind == EntryKind.Step || kind == EntryKind.PreviousStep || kind == EntryKind.WholeSection ? "☐ " : kind == EntryKind.Note ? "• " : "↳ ";
            string value = item.TryGetValue("Description", out object d) ? Convert.ToString(d) : "";
            return prefix + (string.IsNullOrEmpty(value) ? "(empty entry)" : value);
        }
        private static IEnumerable<string> AsStringList(object value)
        {
            return value is IList list ? list.Cast<object>().Select(Convert.ToString) : Enumerable.Empty<string>();
        }
    }
}
