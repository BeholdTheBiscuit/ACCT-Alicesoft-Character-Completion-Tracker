using System;
using System.Drawing;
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
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                ShowInTaskbar = false,
                MinimumSize = new Size(260, 155),
                BackColor = Color.FromArgb(244, 246, 248)
            })
            {
                Rectangle workArea = Screen.FromControl(owner).WorkingArea;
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
