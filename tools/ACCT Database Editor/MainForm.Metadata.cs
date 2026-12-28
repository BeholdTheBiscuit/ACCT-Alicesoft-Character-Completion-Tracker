
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm
    {
        private readonly ComboBox affiliationFieldCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "Affiliations field",
            DisplayMember = "Value"
        };
        private readonly ListBox metadataFieldsList = new ListBox();
        private readonly DataGridView metadataValues = new EditorDataGridView();
        private readonly List<Dictionary<string, object>> metadataDefinitions = new List<Dictionary<string, object>>();
        private bool loadingMetadata;

        private TabPage BuildMetadataTab()
        {
            var page = new TabPage("Metadata");
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(12) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            var help = new Label { Text = "Select a field. Each row is one value and its optional tooltip. ACCT joins values with commas and shows one shared tooltip per field.", Dock = DockStyle.Fill };
            layout.Controls.Add(help, 0, 0); layout.SetColumnSpan(help, 2);
            metadataFieldsList.Dock = DockStyle.Fill;
            metadataFieldsList.SelectedIndexChanged += (s, e) => ShowMetadataValues();
            layout.Controls.Add(metadataFieldsList, 0, 1);
            metadataValues.Dock = DockStyle.Fill;
            metadataValues.AllowUserToAddRows = false;
            metadataValues.AllowUserToDeleteRows = false;
            metadataValues.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            metadataValues.Columns.Add("Text", "Value");
            metadataValues.Columns.Add("Description", "Tooltip");
            metadataValues.Columns[1].FillWeight = 180;
            metadataValues.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            metadataValues.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            metadataValues.CellEndEdit += (s, e) => StoreMetadataValues();
            layout.Controls.Add(metadataValues, 1, 1);
            var definitions = new Button { Text = "Edit game fields…", Dock = DockStyle.Fill };
            definitions.Click += (s, e) => EditMetadataDefinitions();
            layout.Controls.Add(definitions, 0, 2);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
            foreach (string text in new[] { "Add value", "Remove", "Up", "Down" })
            {
                var button = new Button { Text = text, AutoSize = true };
                button.Click += (s, e) => ChangeMetadataValue(text);
                actions.Controls.Add(button);
            }
            var editTooltip = new Button { Text = "Edit tooltip…", AutoSize = true, Enabled = false };
            metadataValues.CurrentCellChanged += (s, e) => editTooltip.Enabled = metadataValues.CurrentRow != null;
            editTooltip.Click += (s, e) => EditMetadataTooltip();
            actions.Controls.Add(editTooltip);
            layout.Controls.Add(actions, 1, 2);
            page.Controls.Add(layout);
            return page;
        }

        private void LoadMetadataDefinitions()
        {
            metadataDefinitions.Clear();
            if (uiSettings.TryGetValue("MetadataFields", out object raw))
                metadataDefinitions.AddRange((AsObjectList(raw) ?? new List<object>()).OfType<Dictionary<string, object>>());
            metadataFieldsList.Items.Clear();
            foreach (var definition in metadataDefinitions)
                metadataFieldsList.Items.Add(MetadataLabel(definition));
            if (metadataFieldsList.Items.Count > 0) metadataFieldsList.SelectedIndex = 0;
            PopulateAffiliationFieldChoices();
        }

        private void PopulateAffiliationFieldChoices()
        {
            var choices = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("", "Use Area (default)")
            };
            choices.AddRange(metadataDefinitions.Where(field =>
                    !string.IsNullOrWhiteSpace(GetString(field, "Key")) && GetString(field, "Key") != "area")
                .Select(field => new KeyValuePair<string, string>(GetString(field, "Key"), MetadataLabel(field) + " (" + GetString(field, "Key") + ")")));

            string key = TryGetInsensitive(uiSettings, "AffiliationFieldKey", out object value) ? value as string ?? "" : "";
            if (key == "area") key = "";
            int selected = choices.FindIndex(choice => choice.Key == key);
            if (selected < 0)
            {
                selected = choices.Count;
                choices.Add(new KeyValuePair<string, string>(key, key + " (field missing)"));
            }
            affiliationFieldCombo.Items.Clear();
            affiliationFieldCombo.Items.AddRange(choices.Cast<object>().ToArray());
            affiliationFieldCombo.SelectedIndex = selected;
        }

        private string MetadataLabel(Dictionary<string, object> definition)
        {
            if (definition.TryGetValue("Label", out object label) && label is Dictionary<string, object> languages)
            {
                string language = labelLanguage.SelectedItem is KeyValuePair<string, string> selected ? selected.Key : "en";
                foreach (string key in new[] { language, "default", "en" }.Distinct())
                    if (languages.TryGetValue(key, out object text) && text is string value && value.Length > 0) return value;
            }
            return GetString(definition, "Key");
        }

        private Dictionary<string, object> CurrentMetadataEntry(bool create)
        {
            if (currentIndex < 0 || metadataFieldsList.SelectedIndex < 0) return null;
            string key = GetString(metadataDefinitions[metadataFieldsList.SelectedIndex], "Key");
            var record = characters[currentIndex];
            var entries = record.TryGetValue("Metadata", out object raw) ? AsObjectList(raw) : null;
            if (entries == null) entries = new List<object>();
            var entry = entries.OfType<Dictionary<string, object>>().FirstOrDefault(v => GetString(v, "Key") == key);
            if (entry == null && create)
            {
                entry = new Dictionary<string, object> { ["Key"] = key, ["Values"] = new List<object>() };
                entries.Add(entry); record["Metadata"] = entries;
            }
            return entry;
        }

        private void ShowMetadataValues()
        {
            loadingMetadata = true;
            metadataValues.Rows.Clear();
            var entry = CurrentMetadataEntry(false);
            if (entry != null && entry.TryGetValue("Values", out object raw))
                foreach (var value in (AsObjectList(raw) ?? new List<object>()).OfType<Dictionary<string, object>>())
                {
                    int row = metadataValues.Rows.Add(GetString(value, "Text"), GetString(value, "Description"));
                    metadataValues.Rows[row].Tag = value;
                }
            metadataValues.Enabled = currentIndex >= 0 && metadataFieldsList.SelectedIndex >= 0;
            loadingMetadata = false;
        }

        private void StoreMetadataValues()
        {
            if (loadingMetadata) return;
            bool hasValues = metadataValues.Rows.Count > 0;
            var entry = CurrentMetadataEntry(hasValues);
            if (entry == null) return;

            if (!hasValues)
            {
                var record = characters[currentIndex];
                var entries = AsObjectList(record["Metadata"]);
                entries.Remove(entry);
                if (entries.Count == 0) record.Remove("Metadata");
                else record["Metadata"] = entries;
                MarkDirty();
                return;
            }

            var values = new List<object>();
            foreach (DataGridViewRow row in metadataValues.Rows)
            {
                var value = row.Tag as Dictionary<string, object> ?? new Dictionary<string, object>();
                value["Text"] = Convert.ToString(row.Cells[0].Value) ?? "";
                value["Description"] = ToStoredLineEndings(Convert.ToString(row.Cells[1].Value) ?? "");
                values.Add(value);
            }
            entry["Values"] = values;
            MarkDirty();
        }

        private void ChangeMetadataValue(string action)
        {
            if (currentIndex < 0 || metadataFieldsList.SelectedIndex < 0 || !metadataValues.EndEdit()) return;
            int index = metadataValues.CurrentRow?.Index ?? -1;
            if (action == "Add value")
            {
                index = metadataValues.Rows.Add("", "");
                metadataValues.CurrentCell = metadataValues.Rows[index].Cells[0];
                metadataValues.BeginEdit(true);
            }
            else if (action == "Remove")
            {
                if (index >= 0) metadataValues.Rows.RemoveAt(index);
                else
                {
                    var entry = CurrentMetadataEntry(false);
                    if (entry == null || !entry.TryGetValue("Values", out object stored) || AsObjectList(stored)?.Count != 0)
                        return;
                }
            }
            else
            {
                if (index < 0) return;
                int destination = index + (action == "Up" ? -1 : 1);
                if (destination < 0 || destination >= metadataValues.Rows.Count) return;
                var row = metadataValues.Rows[index];
                metadataValues.Rows.RemoveAt(index);
                metadataValues.Rows.Insert(destination, row);
                metadataValues.CurrentCell = row.Cells[0];
            }
            StoreMetadataValues();
        }

        private void EditMetadataTooltip()
        {
            if (!metadataValues.EndEdit() || metadataValues.CurrentRow == null) return;
            var cell = metadataValues.CurrentRow.Cells["Description"];
            using (var dialog = new Form
            {
                Text = "Metadata tooltip", ClientSize = new Size(540, 280), MinimumSize = new Size(400, 220),
                StartPosition = FormStartPosition.CenterParent, Padding = new Padding(10), MinimizeBox = false
            })
            {
                var description = new TextBox
                {
                    Text = ToWindowsLineEndings(Convert.ToString(cell.Value)), Multiline = true,
                    AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill
                };
                var formatting = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
                formatting.Controls.Add(new Label
                {
                    Text = "Select text before using B or I.", AutoSize = true, Margin = new Padding(0, 8, 4, 0)
                });
                TextEmphasisToolbar.AddButtons(formatting, description);
                var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                var apply = new Button { Text = "Apply", DialogResult = DialogResult.OK, AutoSize = true };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
                actions.Controls.AddRange(new Control[] { apply, cancel });
                dialog.Controls.AddRange(new Control[] { description, actions, formatting });
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string updated = ToStoredLineEndings(description.Text);
                if (Equals(cell.Value, updated)) return;
                cell.Value = updated;
                StoreMetadataValues();
            }
        }

        private void EditMetadataDefinitions()
        {
            metadataValues.EndEdit();
            var biographyOrder = uiSettings.TryGetValue("BiographyFieldOrder", out object storedOrder)
                ? (AsObjectList(storedOrder) ?? new List<object>()).OfType<string>().ToList()
                : new List<string>();
            using (var dialog = new Form { Text = "Game metadata fields", ClientSize = new Size(760, 450),
                MinimumSize = new Size(620, 340), StartPosition = FormStartPosition.CenterParent })
            {
                var grid = new EditorDataGridView { Dock = DockStyle.Fill, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    AllowUserToAddRows = false, AllowUserToDeleteRows = true };
                grid.Columns.Add("Key", "Stable key");
                grid.Columns.Add("Label", "Label");
                grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Visible", HeaderText = "Show in profile" });
                grid.Columns.Add(new DataGridViewCheckBoxColumn
                {
                    Name = "BoldProfileLabel", HeaderText = "Bold profile label",
                    ToolTipText = "Bold the field label in the character card."
                });
                grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Biography", HeaderText = "Show in biography" });
                grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Filter", HeaderText = "Include in Tags" });
                grid.Columns.Add("FilterGroup", "Tag group key (optional)");
                foreach (var field in metadataDefinitions)
                {
                    int row = grid.Rows.Add(GetString(field, "Key"), MetadataLabel(field),
                        !field.ContainsKey("VisibleInProfile") || GetBoolean(field, "VisibleInProfile"),
                        GetBoolean(field, "BoldProfileLabel"),
                        GetBoolean(field, "VisibleInBiography"),
                        !field.ContainsKey("IncludeInFilters") || GetBoolean(field, "IncludeInFilters"), GetString(field, "FilterGroup"));
                    grid.Rows[row].Tag = field;
                    grid.Rows[row].Cells[0].ReadOnly = true;
                }

                const string fieldInUse = "A field used by characters cannot be removed. Hide it or exclude it from Tags instead.";
                void ShowFieldInUse(string reason)
                {
                    EditorDialogs.Notice(dialog, reason, "Field in use", SystemIcons.Warning);
                }

                bool CanRemoveField(DataGridViewRow row)
                {
                    string key = Convert.ToString(row.Cells["Key"].Value);
                    if (string.IsNullOrWhiteSpace(key)) return true;

                    string reason;
                    if (row.Tag is Dictionary<string, object> && IsMetadataFieldInUse(key))
                        reason = fieldInUse;
                    else if (TryGetInsensitive(uiSettings, "AffiliationFieldKey", out object affiliation) && Equals(affiliation, key))
                        reason = $"'{key}' is selected for Affiliations. Change Affiliations field in Game settings before removing it.";
                    else
                    {
                        var reference = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(other =>
                            other != row && Equals(other.Cells["FilterGroup"].Value, key));
                        if (reference == null) return true;
                        string dependent = Convert.ToString(reference.Cells["Key"].Value);
                        string field = string.IsNullOrWhiteSpace(dependent) ? $"row {reference.Index + 1}" : $"'{dependent}'";
                        reason = $"'{key}' is the Tags group for {field}. Clear or change its Tag group key before removing it.";
                    }
                    ShowFieldInUse(reason);
                    return false;
                }
                grid.UserDeletingRow += (sender, args) => args.Cancel = !CanRemoveField(args.Row);

                var done = new Button { Text = "Apply", Dock = DockStyle.Bottom, Height = 34 };
                done.Click += (s, e) =>
                {
                    grid.EndEdit();
                    var keys = new HashSet<string>(StringComparer.Ordinal);
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        string key = Convert.ToString(row.Cells[0].Value) ?? "";
                        if (string.IsNullOrWhiteSpace(key) || !keys.Add(key)) { EditorDialogs.Notice(dialog, "Every field needs a unique key."); return; }
                    }
                    var updated = new List<Dictionary<string, object>>();
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        var original = row.Tag as Dictionary<string, object>;
                        var field = original == null ? new Dictionary<string, object>() :
                            serializer.Deserialize<Dictionary<string, object>>(serializer.Serialize(original));
                        field["Key"] = Convert.ToString(row.Cells[0].Value);
                        string oldLabel = MetadataLabel(field);
                        string text = Convert.ToString(row.Cells[1].Value) ?? "";
                        if (text != oldLabel || !field.ContainsKey("Label"))
                        {
                            var labels = field.TryGetValue("Label", out object raw) ? raw as Dictionary<string, object> : null;
                            if (labels == null) labels = new Dictionary<string, object>();
                            string language = labelLanguage.SelectedItem is KeyValuePair<string, string> selected ? selected.Key : "en";
                            labels[language] = text; field["Label"] = labels;
                        }
                        field["VisibleInProfile"] = Equals(row.Cells["Visible"].Value, true);
                        if (Equals(row.Cells["BoldProfileLabel"].Value, true)) field["BoldProfileLabel"] = true;
                        else field.Remove("BoldProfileLabel");
                        if (Equals(row.Cells["Biography"].Value, true)) field["VisibleInBiography"] = true;
                        else field.Remove("VisibleInBiography");
                        field["IncludeInFilters"] = Equals(row.Cells["Filter"].Value, true);
                        string filterGroup = Convert.ToString(row.Cells["FilterGroup"].Value) ?? "";
                        if (!string.IsNullOrEmpty(filterGroup) && !keys.Contains(filterGroup)) { EditorDialogs.Notice(dialog, "Tag group must refer to an existing field key."); return; }
                        field["FilterGroup"] = filterGroup;
                        updated.Add(field);
                    }
                    if (metadataDefinitions.Select(field => GetString(field, "Key"))
                        .Any(key => !keys.Contains(key) && IsMetadataFieldInUse(key)))
                    {
                        ShowFieldInUse(fieldInUse);
                        return;
                    }
                    var candidate = new Dictionary<string, object>(uiSettings) { ["MetadataFields"] = updated };
                    // Remember the position of a newly hidden field even when it used the default order.
                    bool hidBiographyField = grid.Rows.Cast<DataGridViewRow>().Any(row =>
                        WasShownInBiography(row) && !Equals(row.Cells["Biography"].Value, true));
                    var orderToSave = hidBiographyField ? GetBiographyOrderWithSlots(grid, biographyOrder) : biographyOrder;
                    var retainedOrder = orderToSave.Where(keys.Contains).ToList();
                    if (retainedOrder.Count > 0) candidate["BiographyFieldOrder"] = retainedOrder;
                    else candidate.Remove("BiographyFieldOrder");
                    var errors = StructuredMetadataValidation.Check(serializer.Serialize(characters), serializer.Serialize(candidate));
                    if (errors.Count > 0) { EditorDialogs.Notice(dialog, string.Join(Environment.NewLine, errors)); return; }
                    uiSettings["MetadataFields"] = updated.Cast<object>().ToList();
                    if (retainedOrder.Count > 0) uiSettings["BiographyFieldOrder"] = retainedOrder.Cast<object>().ToList();
                    else uiSettings.Remove("BiographyFieldOrder");
                    MarkDirty(); dialog.DialogResult = DialogResult.OK;
                };

                var order = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36 };
                var add = new Button { Text = "Add field", AutoSize = true };
                add.Click += (sender, args) =>
                {
                    if (!grid.EndEdit()) return;
                    int row = grid.Rows.Add();
                    grid.CurrentCell = grid.Rows[row].Cells["Key"];
                    grid.Focus();
                    grid.BeginEdit(true);
                };
                order.Controls.Add(add);
                var remove = new Button { Text = "Remove field", AutoSize = true, Enabled = grid.CurrentRow != null };
                grid.CurrentCellChanged += (sender, args) => remove.Enabled = grid.CurrentRow != null;
                remove.Click += (sender, args) =>
                {
                    if (!grid.EndEdit()) return;
                    var row = grid.CurrentRow;
                    if (row != null && CanRemoveField(row)) grid.Rows.Remove(row);
                };
                order.Controls.Add(remove);
                foreach (string direction in new[] { "Up", "Down" })
                {
                    var move = new Button { Text = direction };
                    move.Click += (sender, args) =>
                    {
                        grid.EndEdit();
                        var row = grid.CurrentRow;
                        if (row == null) return;
                        int target = row.Index + (direction == "Up" ? -1 : 1);
                        if (target < 0 || target >= grid.Rows.Count) return;
                        grid.Rows.Remove(row);
                        grid.Rows.Insert(target, row);
                        grid.CurrentCell = row.Cells[0];
                    };
                    order.Controls.Add(move);
                }
                var biographyOrderButton = new Button { Text = "Biography order…", AutoSize = true };
                biographyOrderButton.Click += (sender, args) => EditBiographyOrder(dialog, grid, biographyOrder);
                order.Controls.Add(biographyOrderButton);
                var boldAll = new Button { Text = "Bold all labels", AutoSize = true };
                boldAll.Click += (sender, args) =>
                {
                    if (!grid.EndEdit()) return;
                    foreach (DataGridViewRow row in grid.Rows)
                        row.Cells["BoldProfileLabel"].Value = true;
                };
                order.Controls.Add(boldAll);
                dialog.Controls.Add(grid); dialog.Controls.Add(order); dialog.Controls.Add(done);
                dialog.ShowDialog(this);
            }
            LoadMetadataDefinitions();
            if (metadataFieldsList.Items.Count > 0) metadataFieldsList.SelectedIndex = 0;
        }

        private bool IsMetadataFieldInUse(string key)
        {
            return characters.Any(character => character.TryGetValue("Metadata", out object values) &&
                AsObjectList(values)?.OfType<Dictionary<string, object>>().Any(entry => GetString(entry, "Key") == key) == true);
        }

        private static bool WasShownInBiography(DataGridViewRow row)
        {
            return row.Tag is Dictionary<string, object> field && GetBoolean(field, "VisibleInBiography");
        }

        private static List<string> GetBiographyOrderWithSlots(DataGridView grid, IEnumerable<string> biographyOrder)
        {
            return biographyOrder.Concat(grid.Rows.Cast<DataGridViewRow>()
                .Where(row => Equals(row.Cells["Biography"].Value, true) || WasShownInBiography(row))
                .Select(row => Convert.ToString(row.Cells["Key"].Value))
                .Where(key => !string.IsNullOrWhiteSpace(key)))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private void EditBiographyOrder(Form owner, DataGridView grid, List<string> biographyOrder)
        {
            grid.EndEdit();
            var choices = grid.Rows.Cast<DataGridViewRow>()
                .Where(row => Equals(row.Cells["Biography"].Value, true))
                .Select(row => new KeyValuePair<string, string>(Convert.ToString(row.Cells["Key"].Value),
                    Convert.ToString(row.Cells["Label"].Value)))
                .Where(field => !string.IsNullOrWhiteSpace(field.Key))
                .ToList();
            if (choices.Count == 0)
            {
                EditorDialogs.Notice(owner, "Select Show in biography for the fields you want to order.", "Biography order");
                return;
            }

            using (var dialog = new Form { Text = "Biography order", ClientSize = new Size(420, 280),
                MinimumSize = new Size(360, 210), StartPosition = FormStartPosition.CenterParent })
            {
                var fields = new ListBox { Dock = DockStyle.Fill, DisplayMember = "Value", IntegralHeight = false };
                fields.Items.AddRange(choices.OrderBy(field =>
                {
                    int index = biographyOrder.IndexOf(field.Key);
                    return index < 0 ? int.MaxValue : index;
                }).Cast<object>().ToArray());
                fields.SelectedIndex = 0;

                var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36, WrapContents = false };
                var up = new Button { Text = "Up" };
                var down = new Button { Text = "Down" };
                var apply = new Button { Text = "Apply", DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
                void Move(int offset)
                {
                    int current = fields.SelectedIndex;
                    int destination = current + offset;
                    if (current < 0 || destination < 0 || destination >= fields.Items.Count) return;
                    object item = fields.Items[current];
                    fields.Items.RemoveAt(current);
                    fields.Items.Insert(destination, item);
                    fields.SelectedIndex = destination;
                }
                up.Click += (sender, args) => Move(-1);
                down.Click += (sender, args) => Move(1);
                actions.Controls.AddRange(new Control[] { up, down, apply, cancel });
                dialog.AcceptButton = apply;
                dialog.CancelButton = cancel;
                dialog.Controls.Add(fields);
                dialog.Controls.Add(actions);

                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                var ordered = fields.Items.Cast<KeyValuePair<string, string>>().Select(field => field.Key)
                    .Distinct(StringComparer.Ordinal).ToList();
                var visibleKeys = new HashSet<string>(ordered, StringComparer.Ordinal);
                var saved = GetBiographyOrderWithSlots(grid, biographyOrder);
                // Reorder the visible fields in their existing slots so hidden fields keep
                // their positions when they are shown again.
                int nextVisible = 0;
                for (int i = 0; i < saved.Count; i++)
                    if (visibleKeys.Contains(saved[i])) saved[i] = ordered[nextVisible++];
                biographyOrder.Clear();
                biographyOrder.AddRange(saved);
            }
        }
    }
}
