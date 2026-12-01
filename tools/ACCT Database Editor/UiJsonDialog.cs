using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AcctDatabaseEditor
{
    internal sealed class UiJsonDialog : Form
    {
        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
        private readonly TextBox editor = new TextBox();

        public string JsonText { get; private set; }

        public UiJsonDialog(string json)
        {
            Text = "Edit ui.json";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(650, 420);
            Size = new Size(900, 650);

            var hint = new Label
            {
                Text = "Advanced editing for settings that do not have dedicated controls. The root must remain a JSON object.",
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };
            editor.Multiline = true;
            editor.AcceptsTab = true;
            editor.WordWrap = false;
            editor.ScrollBars = ScrollBars.Both;
            editor.Font = new Font("Consolas", 10);
            editor.Dock = DockStyle.Fill;
            editor.Text = json ?? "{}";

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 88 };
            var apply = new Button { Text = "Apply", Width = 88 };
            apply.Click += (s, e) => ValidateAndApply();
            var format = new Button { Text = "Format", Width = 88 };
            format.Click += (s, e) => FormatJson();
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(apply);
            buttons.Controls.Add(format);

            Controls.Add(editor);
            Controls.Add(buttons);
            Controls.Add(hint);
            AcceptButton = apply;
            CancelButton = cancel;
        }

        private void ValidateAndApply()
        {
            try
            {
                JsonDuplicateKeyValidation.RejectDuplicateProperties(editor.Text, "ui.json");
                var root = serializer.DeserializeObject(editor.Text) as Dictionary<string, object>;
                if (root == null) throw new InvalidDataException("The ui.json root must be a JSON object.");
                JsonText = Format(serializer.Serialize(root));
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                EditorDialogs.Notice(this, "The JSON could not be applied.\r\n\r\n" + ex.Message,
                    "Invalid ui.json", SystemIcons.Warning);
            }
        }

        private void FormatJson()
        {
            try
            {
                JsonDuplicateKeyValidation.RejectDuplicateProperties(editor.Text, "ui.json");
                object parsed = serializer.DeserializeObject(editor.Text);
                if (!(parsed is Dictionary<string, object>))
                    throw new InvalidDataException("The ui.json root must be a JSON object.");
                editor.Text = Format(serializer.Serialize(parsed));
                editor.SelectionStart = 0;
            }
            catch (Exception ex)
            {
                EditorDialogs.Notice(this, ex.Message, "Invalid ui.json", SystemIcons.Warning);
            }
        }

        private static string Format(string compact)
        {
            var result = new StringBuilder();
            int depth = 0;
            bool quoted = false;
            bool escaped = false;
            foreach (char c in compact)
            {
                if (quoted)
                {
                    result.Append(c);
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') quoted = false;
                    continue;
                }
                if (c == '"') { quoted = true; result.Append(c); }
                else if (c == '{' || c == '[') { result.Append(c); depth++; result.AppendLine(); result.Append(' ', depth * 2); }
                else if (c == '}' || c == ']') { depth--; result.AppendLine(); result.Append(' ', Math.Max(0, depth) * 2); result.Append(c); }
                else if (c == ',') { result.Append(c); result.AppendLine(); result.Append(' ', depth * 2); }
                else if (c == ':') result.Append(": ");
                else if (!char.IsWhiteSpace(c)) result.Append(c);
            }
            return result.ToString();
        }
    }
}
