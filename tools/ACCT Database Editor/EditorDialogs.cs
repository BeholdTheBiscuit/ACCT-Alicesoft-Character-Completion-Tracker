using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal static class EditorDialogs
    {
        internal static void About(Form owner)
        {
            using (var titleFont = new Font(owner.Font, FontStyle.Bold))
            using (var dialog = new Form
            {
                Text = "About ACCT Database Editor",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(400, 142),
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                ShowIcon = false
            })
            {
                var productName = new Label
                {
                    Text = "ACCT Database Editor",
                    Font = titleFont,
                    Bounds = new Rectangle(20, 22, 360, 28),
                    TextAlign = ContentAlignment.MiddleLeft
                };
                var description = new Label
                {
                    Text = "Edit character data, interface settings and routes for an ACCT game profile.",
                    Bounds = new Rectangle(20, 56, 360, 36),
                    TextAlign = ContentAlignment.MiddleLeft
                };
                var closeButton = new Button
                {
                    Text = "OK",
                    DialogResult = DialogResult.OK,
                    Bounds = new Rectangle(294, 101, 86, 28),
                    Anchor = AnchorStyles.Right | AnchorStyles.Bottom
                };
                dialog.Controls.AddRange(new Control[] { productName, description, closeButton });
                dialog.AcceptButton = closeButton;
                dialog.CancelButton = closeButton;
                dialog.ShowDialog(owner);
            }
        }

        internal static void Notice(Form owner, string message, string title = "ACCT Database Editor", Icon icon = null)
        {
            Show(owner, title, message, icon ?? SystemIcons.Information,
                new Button { Text = "OK", DialogResult = DialogResult.OK });
        }

        internal static void CompactNotice(Form owner, string message, string title)
        {
            ShowCompact(owner, message, title, new Button { Text = "OK", DialogResult = DialogResult.OK });
        }

        internal static DialogResult ChooseFile(Form owner, FileDialog picker, bool requireFile,
            Func<string, string> additionalValidation = null)
        {
            picker.CheckFileExists = false;
            picker.CheckPathExists = false;
            picker.ValidateNames = false;
            while (picker.ShowDialog(owner) == DialogResult.OK)
            {
                string problem = FileSelectionError(picker.FileName, requireFile) ?? additionalValidation?.Invoke(picker.FileName);
                if (problem == null) return DialogResult.OK;
                Notice(owner, problem, picker.Title, SystemIcons.Warning);
            }
            return DialogResult.Cancel;
        }

        private static string FileSelectionError(string path, bool requireFile)
        {
            try
            {
                string full = Path.GetFullPath(path);
                string fileName = Path.GetFileName(full);
                if (string.IsNullOrEmpty(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    Directory.Exists(full))
                    return "Choose a valid filename.";
                if (!Directory.Exists(Path.GetDirectoryName(full)))
                    return "The selected folder does not exist. Choose an existing folder.";
                if (requireFile && !File.Exists(full))
                    return "The selected file could not be found. Check the name and try again.";
                return null;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is NotSupportedException)
            {
                return "Choose a valid file path.\r\n\r\n" + ex.Message;
            }
        }

        internal static bool ConfirmRemoval(Form owner, string message, string title, IReadOnlyList<LinkLabel> affected)
        {
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
            var remove = new Button { Text = "Remove", DialogResult = DialogResult.Yes };
            if (affected.Count > 0)
                message += Environment.NewLine + Environment.NewLine +
                    $"Links to review ({affected.Count}). Choose an entry to cancel removal and open it in Contents.";
            return ShowCompact(owner, message, title, cancel, remove, affected) == DialogResult.Yes;
        }

        private static DialogResult ShowCompact(Form owner, string message, string title, Button dismiss, Button action = null,
            IReadOnlyList<LinkLabel> links = null)
        {
            const int padding = 20;
            bool report = links != null && (links.Count > 3 || links.Sum(link => link.Text.Length) > 400);
            int width = report ? 640 : 400;
            int contentWidth = width - 2 * padding;
            using (var dialog = new Form
            {
                Text = title,
                FormBorderStyle = report ? FormBorderStyle.Sizable : FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                ShowIcon = false
            })
            {
                int textHeight = TextRenderer.MeasureText(message, dialog.Font, new Size(contentWidth, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 4;
                var description = new Label
                {
                    Text = message, UseMnemonic = false, Bounds = new Rectangle(padding, padding, contentWidth, textHeight),
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                FlowLayoutPanel list = null;
                int contentBottom = description.Bottom;
                if (links != null && links.Count > 0)
                {
                    list = new FlowLayoutPanel
                    {
                        AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                        Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                        AccessibleName = "Affected workspace entries"
                    };
                    int rowWidth = contentWidth - SystemInformation.VerticalScrollBarWidth - 8;
                    int maxHeight = report ? 320 : 190;
                    int totalHeight = 0;
                    foreach (var link in links)
                    {
                        link.Margin = new Padding(0, 0, 0, 8);
                        link.MaximumSize = new Size(rowWidth, 0);
                        totalHeight += link.GetPreferredSize(new Size(rowWidth, 0)).Height + link.Margin.Vertical;
                        link.LinkClicked += (sender, args) => dialog.DialogResult = DialogResult.Cancel;
                    }
                    list.SetBounds(padding, contentBottom + 8, contentWidth, Math.Min(maxHeight, totalHeight));
                    list.ClientSizeChanged += (sender, args) =>
                    {
                        int availableWidth = Math.Max(1, list.Width - SystemInformation.VerticalScrollBarWidth - 8);
                        foreach (var link in links) link.MaximumSize = new Size(availableWidth, 0);
                    };
                    list.Controls.AddRange(links.ToArray());
                    contentBottom = list.Bottom;
                }
                dismiss.Bounds = new Rectangle(width - padding - 86, contentBottom + 12, 86, 28);
                dismiss.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                dialog.ClientSize = new Size(width, dismiss.Bottom + 13);
                if (report) dialog.MinimumSize = new Size(dialog.Width, Math.Min(dialog.Height, 300));
                dialog.Controls.Add(description);
                if (list != null) dialog.Controls.Add(list);
                dialog.Controls.Add(dismiss);
                if (action != null)
                {
                    action.Bounds = new Rectangle(dismiss.Left - dismiss.Width - 8, dismiss.Top, dismiss.Width, dismiss.Height);
                    action.Anchor = dismiss.Anchor;
                    dialog.Controls.Add(action);
                }
                if (report)
                {
                    var copy = new Button
                    {
                        Text = "Copy list", Bounds = new Rectangle(padding, dismiss.Top, 86, dismiss.Height),
                        Anchor = AnchorStyles.Left | AnchorStyles.Bottom
                    };
                    copy.Click += (sender, args) => Clipboard.SetText(
                        string.Join(Environment.NewLine + Environment.NewLine, links.Select(link => link.Text)));
                    dialog.Controls.Add(copy);
                }
                dialog.AcceptButton = dismiss;
                dialog.CancelButton = dismiss;
                dialog.ActiveControl = dismiss;
                return dialog.ShowDialog(owner);
            }
        }

        internal static bool Confirm(Form owner, string message, string title, Icon icon, bool defaultNo)
        {
            var yes = new Button { Text = "Yes", DialogResult = DialogResult.Yes };
            var no = new Button { Text = "No", DialogResult = DialogResult.No };
            return Show(owner, title, message, icon, defaultNo ? no : yes, defaultNo ? yes : no) == DialogResult.Yes;
        }

        internal static DialogResult Show(Form owner, string title, string message, Icon icon, Button defaultButton, params Button[] otherButtons)
        {
            using (var font = new Font("Consolas", 9F))
            using (var dialog = new Form
            {
                Text = title,
                Icon = icon,
                StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent,
                MinimizeBox = false,
                ShowInTaskbar = false,
                MinimumSize = new Size(260, 155),
                BackColor = Color.FromArgb(244, 246, 248)
            })
            {
                Rectangle workArea = (owner == null ? Screen.PrimaryScreen : Screen.FromControl(owner)).WorkingArea;
                int width = Math.Min(message.Length > 220 ? 800 : 510, Math.Max(240, workArea.Width - 36));
                int textHeight = TextRenderer.MeasureText(message, font, new Size(width - 52, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                int buttonRows = otherButtons.Length > 0 && width < 360 ? 2 : 1;
                int height = Math.Min(Math.Max(124, textHeight + 86 + (buttonRows - 1) * 36),
                    Math.Min(520, Math.Max(124, workArea.Height - 70)));
                dialog.ClientSize = new Size(width, height);

                var details = new TextBox
                {
                    Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                    Font = font, Text = message, Dock = DockStyle.Fill
                };
                var actions = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(0, 8, 0, 8),
                    FlowDirection = FlowDirection.RightToLeft
                };
                var buttons = new[] { defaultButton }.Concat(otherButtons).ToArray();
                foreach (var button in buttons)
                {
                    button.MinimumSize = new Size(90, 30);
                    button.AutoSize = true;
                    actions.Controls.Add(button);
                }
                dialog.Padding = new Padding(12, 12, 12, 0);
                dialog.Controls.AddRange(new Control[] { details, actions });
                dialog.AcceptButton = defaultButton;
                dialog.CancelButton = buttons.FirstOrDefault(button => button.DialogResult == DialogResult.Cancel)
                    ?? buttons.FirstOrDefault(button => button.DialogResult == DialogResult.No) ?? defaultButton;
                dialog.ActiveControl = defaultButton;
                return dialog.ShowDialog(owner);
            }
        }
    }
}
