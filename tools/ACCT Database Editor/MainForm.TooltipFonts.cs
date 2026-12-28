using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AliceSoftCharacterCompletionTracker;

namespace AcctDatabaseEditor
{
    internal sealed partial class MainForm
    {
        private const string TooltipFontFileChoice = "\u0001";
        private string tooltipSample = "";

        private Control BuildTooltipFontControls()
        {
            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var preview = new Button { Text = "Preview…", AutoSize = true };
            var import = new Button { Text = "Import font…", AutoSize = true };
            preview.Click += (sender, args) => PreviewTooltipFont();
            import.Click += (sender, args) => ImportProfileFont(forInterface: false);
            row.Controls.Add(tooltipFontCombo, 0, 0);
            row.Controls.Add(preview, 1, 0);
            row.Controls.Add(import, 2, 0);
            return row;
        }

        private void ImportProfileFont(bool forInterface)
        {
            string title = forInterface ? "Import an ACCT interface font" : "Import a tooltip font";
            if (string.IsNullOrEmpty(filePath))
            {
                EditorDialogs.Notice(this, "Open or save a game profile first.", title);
                return;
            }

            using (var picker = new OpenFileDialog
            {
                Title = title,
                Filter = "Font files|*.ttf;*.otf"
            })
            {
                if (EditorDialogs.ChooseFile(this, picker, requireFile: true) != DialogResult.OK) return;
                try
                {
                    SaveImportedFont(picker.FileName, forInterface);
                }
                catch (Exception ex)
                {
                    EditorDialogs.Notice(this, ex.Message, "Could not import font", SystemIcons.Warning);
                }
            }
        }

        private void SaveImportedFont(string source, bool forInterface)
        {
            if (PrototypeFont.ResolveProfileFontPath(source, Path.GetFileName(source)) == null)
                throw new InvalidDataException("Choose a .ttf or .otf font file.");

            using (var font = PrototypeFont.ProfileFont.TryOpen(source))
                if (font == null) throw new InvalidDataException("ACCT could not load this font file.");

            string relativePath = CopyProfileAsset(source, "fonts").Replace(Path.DirectorySeparatorChar, '/');
            string setting = forInterface ? "InterfaceFont" : "TooltipFont";
            RemoveInsensitive(uiSettings, setting + "Family");
            SetInsensitive(uiSettings, setting + "Path", relativePath);
            if (forInterface) PopulateInterfaceFonts();
            else PopulateTooltipFonts();
            MarkDirty();
            uiStatus.Text = "Unsaved ui.json edits";
        }

        private void ApplyTooltipFontChoice(string key)
        {
            if (key == TooltipFontFileChoice) return;
            RemoveInsensitive(uiSettings, "TooltipFontPath");
            if (key.Length == 0) RemoveInsensitive(uiSettings, "TooltipFontFamily");
            else SetInsensitive(uiSettings, "TooltipFontFamily", key);
            PopulateTooltipFonts();
            MarkDirty();
            uiStatus.Text = "Unsaved ui.json edits";
        }

        private void PreviewTooltipFont()
        {
            string family = TryGetInsensitive(uiSettings, "TooltipFontFamily", out object selected) ? (selected as string)?.Trim() : null;
            string relative = TryGetInsensitive(uiSettings, "TooltipFontPath", out object imported) ? (imported as string)?.Trim() : null;
            string fontFile = PrototypeFont.ResolveProfileFontPath(filePath, relative);
            using (var profileFont = PrototypeFont.ProfileFont.TryOpen(fontFile))
            using (var dialog = new Form
            {
                Text = "Tooltip preview", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(400, 338), MinimumSize = new Size(385, 345),
                ShowInTaskbar = false, MinimizeBox = false
            })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, Padding = new Padding(12) };
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                dialog.Controls.Add(layout);

                var picker = new ComboBox
                {
                    Name = "TooltipPreviewFont", AccessibleName = "Preview font", DropDownStyle = ComboBoxStyle.DropDownList,
                    Dock = DockStyle.Fill, DisplayMember = "Value"
                };
                var choices = new object[tooltipFontCombo.Items.Count];
                tooltipFontCombo.Items.CopyTo(choices, 0);
                picker.Items.AddRange(choices);
                picker.SelectedIndex = tooltipFontCombo.SelectedIndex;
                layout.Controls.Add(picker, 0, 0);

                var label = new Label { AutoSize = true, UseMnemonic = false };
                layout.Controls.Add(label, 0, 1);
                var input = new TextBox
                {
                    Name = "TooltipPreviewText", AccessibleName = "Preview text", Dock = DockStyle.Fill,
                    Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Text = tooltipSample
                };
                layout.Controls.Add(input, 0, 2);

                var preview = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.FromArgb(247, 250, 253) };
                var blocks = new FlowLayoutPanel
                {
                    Location = new Point(8, 7), Width = 284, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    WrapContents = false, FlowDirection = FlowDirection.TopDown
                };
                var title = new Label { AutoSize = true, MaximumSize = new Size(256, 0), UseMnemonic = false };
                var body = new Label { AutoSize = true, MaximumSize = new Size(256, 0), UseMnemonic = false };
                title.ForeColor = body.ForeColor = Color.FromArgb(42, 53, 63);
                blocks.Controls.Add(title);
                blocks.Controls.Add(body);
                preview.Controls.Add(blocks);
                layout.Controls.Add(preview, 0, 3);

                var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
                var close = new Button { Text = "Close", DialogResult = DialogResult.Cancel, AutoSize = true };
                var use = new Button { Text = "Use this font", DialogResult = DialogResult.OK, AutoSize = true };
                buttons.Controls.Add(close);
                buttons.Controls.Add(use);
                layout.Controls.Add(buttons, 0, 4);
                dialog.CancelButton = close;

                void UpdatePreviewText()
                {
                    tooltipSample = input.Text;
                    title.Text = body.Text = string.IsNullOrWhiteSpace(tooltipSample) ? "Paste text to preview this font." : tooltipSample;
                }

                Font bodyFont = null;
                Font titleFont = null;
                void UpdatePreviewFont()
                {
                    if (!(picker.SelectedItem is KeyValuePair<string, string> choice)) return;
                    bool importedChoice = choice.Key == TooltipFontFileChoice;
                    string chosenFamily = importedChoice ? family : choice.Key;
                    var previousBody = bodyFont;
                    var previousTitle = titleFont;
                    bodyFont = (importedChoice ? profileFont?.Create(9f, FontStyle.Regular) : null)
                        ?? PrototypeFont.Create(9f, FontStyle.Regular, chosenFamily);
                    titleFont = (importedChoice ? profileFont?.Create(10.5f, FontStyle.Bold) : null)
                        ?? PrototypeFont.Create(10.5f, FontStyle.Bold, chosenFamily);
                    body.Font = bodyFont;
                    title.Font = titleFont;
                    previousBody?.Dispose();
                    previousTitle?.Dispose();

                    label.Text = "Preview text — " + bodyFont.FontFamily.Name;
                    if (importedChoice && profileFont == null)
                        label.Text += " (imported file unavailable)";
                    use.Enabled = picker.SelectedIndex != tooltipFontCombo.SelectedIndex;
                }

                dialog.Disposed += (sender, args) =>
                {
                    titleFont?.Dispose();
                    bodyFont?.Dispose();
                };
                picker.SelectedIndexChanged += (sender, args) => UpdatePreviewFont();
                input.TextChanged += (sender, args) => UpdatePreviewText();
                UpdatePreviewFont();
                UpdatePreviewText();
                dialog.Shown += (sender, args) => input.Focus();
                if (dialog.ShowDialog(this) == DialogResult.OK && picker.SelectedItem is KeyValuePair<string, string> chosen)
                    ApplyTooltipFontChoice(chosen.Key);
            }
        }
    }
}
