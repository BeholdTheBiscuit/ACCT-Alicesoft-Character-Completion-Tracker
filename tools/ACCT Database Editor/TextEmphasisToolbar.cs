using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    internal static class TextEmphasisToolbar
    {
        internal static void AddButtons(FlowLayoutPanel toolbar, TextBox text)
        {
            text.HideSelection = false;
            AddButton("B", "Bold", FontStyle.Bold);
            AddButton("I", "Italic", FontStyle.Italic);

            void AddButton(string caption, string accessibleName, FontStyle style)
            {
                var font = new Font(text.Font, style);
                var button = new Button { Text = caption, AccessibleName = accessibleName, Size = new Size(32, 26), Font = font };
                button.Disposed += (s, e) => font.Dispose();
                button.Click += (s, e) => Toggle(text, style);
                toolbar.Controls.Add(button);
            }
        }

        internal static ToolStrip CreateCellToolbar(DataGridView grid)
        {
            var toolbar = new ToolStrip
            {
                Dock = DockStyle.None,
                GripStyle = ToolStripGripStyle.Hidden,
                RenderMode = ToolStripRenderMode.System,
                LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
                CanOverflow = false,
                TabStop = false,
                Padding = Padding.Empty,
                Margin = new Padding(3)
            };
            AddItem("B", "Bold", FontStyle.Bold);
            AddItem("I", "Italic", FontStyle.Italic);
            return toolbar;

            void AddItem(string label, string accessibleName, FontStyle style)
            {
                var font = new Font(grid.Font, style);
                var item = new ToolStripButton(label)
                {
                    AccessibleName = accessibleName, ToolTipText = accessibleName, Font = font,
                    AutoSize = false, Size = new Size(32, 26), Margin = Padding.Empty
                };
                item.Disposed += (s, e) => font.Dispose();
                item.Click += (s, e) =>
                {
                    if (grid.EditingControl is TextBox text) Toggle(text, style);
                };
                toolbar.Items.Add(item);
            }
        }

        private static void Toggle(TextBox text, FontStyle style)
        {
            if (!text.Enabled) return;
            if (text.SelectionLength == 0)
            {
                text.Focus();
                return;
            }

            int start = text.SelectionStart;
            string replacement = Regex.Replace(text.SelectedText, @"[^\r\n]+", line =>
            {
                string content = line.Value.TrimStart();
                if (content.StartsWith("• ", StringComparison.Ordinal))
                    content = content.Substring(2).TrimStart();
                if (content.Length == 0) return line.Value;
                int prefixLength = line.Length - content.Length;
                content = content.TrimEnd();
                return line.Value.Substring(0, prefixLength) + InlineEmphasis.Toggle(content, style) +
                    line.Value.Substring(prefixLength + content.Length);
            });
            text.SelectedText = replacement;
            text.Focus();
            text.Select(start, replacement.Length);
        }
    }
}
