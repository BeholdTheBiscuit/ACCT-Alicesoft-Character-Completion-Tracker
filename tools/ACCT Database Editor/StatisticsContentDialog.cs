using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    /// <summary>Edits the ordered text and table blocks shown in a character's Statistics section.</summary>
    internal sealed class StatisticsContentDialog : Form
    {
        private readonly List<Dictionary<string, object>> blocks;
        private readonly ListBox blockList = new ListBox();
        private readonly ComboBox type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox title = new TextBox();
        private readonly TextBox text = new TextBox();
        private readonly CheckBox shadeFirstColumn = new CheckBox { Text = "Shade first column like the header", AutoSize = true };
        private sealed class StatisticsGrid : EditorDataGridView
        {
            protected override void OnMouseDown(MouseEventArgs e)
            {
                var area = HitTest(e.X, e.Y).Type;
                if (area == DataGridViewHitTestType.RowHeader || area == DataGridViewHitTestType.TopLeftHeader)
                    return;
                base.OnMouseDown(e);
            }
        }

        private readonly StatisticsGrid grid = new StatisticsGrid();
        private readonly FlowLayoutPanel tableActions = new FlowLayoutPanel();
        private readonly Label help = new Label();
        private readonly FlowLayoutPanel textActions = new FlowLayoutPanel();
        private bool loading;

        public StatisticsContentDialog(List<Dictionary<string, object>> source)
        {
            blocks = source;
            Text = "Statistics content";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(850, 590);
            MinimumSize = new Size(720, 500);
            FormBorderStyle = FormBorderStyle.Sizable;

            blockList.Location = new Point(12, 12);
            blockList.Size = new Size(210, 500);
            blockList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            blockList.SelectedIndexChanged += (s, e) => { if (!loading) LoadSelected(); };
            Controls.Add(blockList);

            AddButton("Add text", 12, 520, 78, () => AddBlock("text"));
            AddButton("Add table", 96, 520, 78, () => AddBlock("table"));
            AddButton("Remove", 12, 554, 68, RemoveBlock);
            AddButton("Up", 84, 554, 58, () => MoveBlock(-1));
            AddButton("Down", 146, 554, 68, () => MoveBlock(1));

            LabelAt("Block type", 242, 12);
            type.Items.AddRange(new object[] { "text", "table" });
            type.Location = new Point(242, 34); type.Size = new Size(160, 24);
            type.SelectedIndexChanged += (s, e) => { UpdateTypeVisibility(); SaveSelected(); };
            Controls.Add(type);

            LabelAt("Title (optional)", 242, 70);
            title.Location = new Point(242, 92); title.Size = new Size(580, 24);
            title.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            title.TextChanged += (s, e) => SaveTitle(); Controls.Add(title);

            help.Location = new Point(242, 124); help.Size = new Size(580, 36);
            help.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            help.TextAlign = ContentAlignment.MiddleLeft;
            help.Text = "Add a text block or table on the left. The title and content will appear in the character's Statistics section.";
            Controls.Add(help);

            textActions.Location = new Point(242, 162);
            textActions.AutoSize = true;
            textActions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            textActions.WrapContents = false;
            textActions.Controls.Add(new Label { Text = "Text block · Select text first.", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
            TextEmphasisToolbar.AddButtons(textActions, text);
            Controls.Add(textActions);
            text.Location = new Point(242, 194); text.Size = new Size(580, 284);
            text.Multiline = true; text.AcceptsReturn = true; text.ScrollBars = ScrollBars.Vertical;
            text.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            text.TextChanged += (s, e) => SaveSelected(); Controls.Add(text);

            tableActions.Location = new Point(242, 166);
            tableActions.AutoSize = true;
            tableActions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tableActions.WrapContents = false;
            AddTableAction("Add row", AddDataRow);
            AddTableAction("Add column", AddGridColumn);
            AddTableAction("Remove row", () => RemoveSelection(false));
            AddTableAction("Remove column", () => RemoveSelection(true));
            // ToolStrip items keep focus in the cell's text editor when clicked.
            tableActions.Controls.Add(TextEmphasisToolbar.CreateCellToolbar(grid));
            Controls.Add(tableActions);

            shadeFirstColumn.Location = new Point(245, 202);
            shadeFirstColumn.CheckedChanged += (s, e) => { grid.Invalidate(); SaveSelected(); };
            Controls.Add(shadeFirstColumn);

            grid.Location = new Point(242, 230);
            grid.Size = new Size(580, 248);
            grid.CellFormatting += (s, e) =>
            {
                if (e.RowIndex > 0 && e.ColumnIndex == 0 && shadeFirstColumn.Checked)
                    e.CellStyle.BackColor = SystemColors.Control;
            };
            grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grid.ColumnHeadersVisible = false;
            grid.RowHeadersVisible = true;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.AutoSizeToFirstHeader;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.MultiSelect = false;
            grid.AllowUserToResizeRows = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.EditingControlShowing += (s, e) =>
            {
                if (e.Control is TextBox box) box.HideSelection = false;
            };
            grid.CellValueChanged += (s, e) => { if (e.RowIndex >= 0) SaveSelected(); };
            Controls.Add(grid);

            var done = new Button { Text = "Done", Location = new Point(746, 535), Size = new Size(76, 30), Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.OK };
            done.Click += (s, e) => grid.EndEdit();
            Controls.Add(done); AcceptButton = done;
            ReloadList();
        }

        private void AddButton(string label, int x, int y, int width, Action action)
        {
            var button = new Button { Text = label, Location = new Point(x, y), Size = new Size(width, 28), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            button.Click += (s, e) => action(); Controls.Add(button);
        }

        private void LabelAt(string value, int x, int y)
        { Controls.Add(new Label { Text = value, Location = new Point(x, y), AutoSize = true }); }

        private void ReloadList(int selected = 0)
        {
            loading = true; blockList.Items.Clear();
            foreach (var block in blocks)
            {
                string blockType = GetString(block, "Type");
                string blockTitle = GetString(block, "Title");
                blockList.Items.Add((blockType == "table" ? "▦ " : "T ") + (blockTitle.Length > 0 ? blockTitle : "(" + blockType + ")"));
            }
            if (blockList.Items.Count > 0) blockList.SelectedIndex = Math.Max(0, Math.Min(selected, blockList.Items.Count - 1));
            loading = false; LoadSelected();
        }

        private void AddBlock(string blockType)
        {
            var block = new Dictionary<string, object> { ["Type"] = blockType, ["Title"] = "" };
            if (blockType == "text") block["Text"] = "";
            else { block["Columns"] = new[] { "Column 1" }; block["Rows"] = new[] { new[] { "" } }; }
            blocks.Add(block); ReloadList(blocks.Count - 1); title.Focus();
        }

        private void RemoveBlock()
        {
            if (blockList.SelectedIndex < 0) return;
            int index = blockList.SelectedIndex; blocks.RemoveAt(index); ReloadList(Math.Max(0, index - 1));
        }

        private void MoveBlock(int offset)
        {
            int index = blockList.SelectedIndex, target = index + offset;
            if (index < 0 || target < 0 || target >= blocks.Count) return;
            var block = blocks[index]; blocks.RemoveAt(index); blocks.Insert(target, block); ReloadList(target);
        }

        private void LoadSelected()
        {
            loading = true;
            int index = blockList.SelectedIndex; bool enabled = index >= 0;
            type.Enabled = title.Enabled = enabled;
            text.Enabled = enabled;
            if (enabled)
            {
                var block = blocks[index];
                string blockType = GetString(block, "Type").ToLowerInvariant();
                type.SelectedItem = blockType == "table" ? "table" : "text";
                title.Text = GetString(block, "Title");
                text.Text = InlineEmphasis.NormalizeLineEndings(GetString(block, "Text")).Replace("\n", Environment.NewLine);
                shadeFirstColumn.Checked = block.TryGetValue("ShadeFirstColumn", out object shade) && shade is bool enabledShade && enabledShade;
                LoadGrid(block);
            }
            else
            {
                type.SelectedIndex = -1; title.Clear(); text.Clear(); grid.Columns.Clear();
            }
            loading = false; UpdateTypeVisibility();
        }

        private void SaveTitle()
        {
            if (loading || blockList.SelectedIndex < 0 || type.SelectedItem == null) return;
            blocks[blockList.SelectedIndex]["Title"] = title.Text;
            UpdateSelectedCaption();
        }

        private void SaveSelected()
        {
            if (loading || blockList.SelectedIndex < 0 || type.SelectedItem == null) return;
            var block = blocks[blockList.SelectedIndex];
            block["Type"] = Convert.ToString(type.SelectedItem);
            if (Convert.ToString(type.SelectedItem) == "text")
                block["Text"] = InlineEmphasis.NormalizeLineEndings(text.Text);
            else
            {
                if (shadeFirstColumn.Checked) block["ShadeFirstColumn"] = true;
                else block.Remove("ShadeFirstColumn");
                var gridRows = grid.Rows.Cast<DataGridViewRow>().Select(row =>
                    row.Cells.Cast<DataGridViewCell>().Select(cell => Convert.ToString(cell.Value) ?? "").ToArray()).ToArray();
                block["Columns"] = gridRows.FirstOrDefault() ?? new string[0];
                block["Rows"] = gridRows.Skip(1).ToArray();
            }
            UpdateSelectedCaption();
        }

        private void UpdateSelectedCaption()
        {
            int selected = blockList.SelectedIndex;
            string kind = Convert.ToString(type.SelectedItem);
            string blockTitle = title.Text.Trim();
            string caption = (kind == "table" ? "▦ " : "T ") + (blockTitle.Length > 0 ? blockTitle : "(" + kind + ")");
            if (!Equals(blockList.Items[selected], caption))
            {
                // Updating the selected caption can raise SelectedIndexChanged during a text edit.
                loading = true;
                try { blockList.Items[selected] = caption; }
                finally { loading = false; }
            }
        }

        private void UpdateTypeVisibility()
        {
            bool table = type.SelectedItem != null && Convert.ToString(type.SelectedItem) == "table";
            help.Text = type.SelectedItem == null
                ? "Add a text block or table on the left. The title and content will appear in the character's Statistics section."
                : table
                    ? "Edit headings in the first row and values below. Select text inside a cell before using B or I."
                    : "Enter explanatory text here. It will appear below the optional title in the Statistics section.";
            bool showTable = !loading && type.SelectedItem != null && table;
            bool showText = !loading && type.SelectedItem != null && !table;
            shadeFirstColumn.Visible = grid.Visible = tableActions.Visible = showTable;
            text.Visible = textActions.Visible = showText;
        }

        private void AddTableAction(string label, Action action)
        {
            var button = new Button { Text = label, AutoSize = true };
            button.Click += (s, e) => { grid.EndEdit(); action(); };
            tableActions.Controls.Add(button);
        }

        private void AppendColumn()
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { MinimumWidth = 64, SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        private void LoadGrid(Dictionary<string, object> block)
        {
            grid.Columns.Clear();
            var headings = AsStrings(block.TryGetValue("Columns", out object c) ? c : null).ToArray();
            var data = (AsList(block.TryGetValue("Rows", out object r) ? r : null) ?? new object[0])
                .Select(row => AsStrings(row).ToArray()).ToArray();
            int count = Math.Max(1, Math.Max(headings.Length, data.Select(row => row.Length).DefaultIfEmpty().Max()));
            for (int i = 0; i < count; i++) AppendColumn();
            grid.Rows.Add();
            var header = grid.Rows[0];
            header.HeaderCell.Value = "Column headings";
            header.Frozen = true;
            header.DefaultCellStyle.BackColor = SystemColors.Control;
            for (int i = 0; i < headings.Length; i++) header.Cells[i].Value = headings[i];
            foreach (var row in data)
            {
                int index = grid.Rows.Add();
                for (int i = 0; i < row.Length; i++) grid.Rows[index].Cells[i].Value = row[i];
            }
        }

        private void AddDataRow()
        {
            int index = grid.Rows.Add();
            grid.CurrentCell = grid.Rows[index].Cells[0];
            SaveSelected();
            grid.Focus();
        }

        private void AddGridColumn()
        {
            AppendColumn();
            var cell = grid.Rows[0].Cells[grid.ColumnCount - 1];
            cell.Value = "Column " + grid.ColumnCount;
            grid.CurrentCell = cell;
            SaveSelected();
            grid.Focus();
        }

        private void RemoveSelection(bool column)
        {
            var cell = grid.CurrentCell;
            if (cell == null || (column ? grid.ColumnCount <= 1 : cell.RowIndex == 0)) return;
            if (!EditorDialogs.Confirm(this, column ? "Remove the selected column and its values?" : "Remove the selected row?",
                "Remove from table", SystemIcons.Question, defaultNo: true)) return;
            if (column) grid.Columns.RemoveAt(cell.ColumnIndex);
            else grid.Rows.RemoveAt(cell.RowIndex);
            SaveSelected();
        }

        private static IEnumerable<string> AsStrings(object value)
        {
            var array = AsList(value);
            return array == null ? Enumerable.Empty<string>() : array.Select(item => item == null ? "" : Convert.ToString(item));
        }

        private static object[] AsList(object value)
        {
            if (value is IList list)
            {
                var result = new object[list.Count];
                list.CopyTo(result, 0);
                return result;
            }
            return null;
        }

        private static string GetString(Dictionary<string, object> record, string key)
        { return record.TryGetValue(key, out object value) && value != null ? Convert.ToString(value) : ""; }
    }
}
