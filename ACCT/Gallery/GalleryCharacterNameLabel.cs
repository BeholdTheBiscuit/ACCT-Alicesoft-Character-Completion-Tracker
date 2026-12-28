using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    // Draw the same monochrome status glyph used by the details badge beside each tile name.
    internal sealed class GalleryCharacterNameLabel : Label
    {
        private string characterName = string.Empty;
        private string firstLine;
        private string secondLine;
        private const TextFormatFlags MeasureFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        private const TextFormatFlags NameFlags = MeasureFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

        public string CharacterName
        {
            get => characterName;
            set
            {
                string caption = value ?? string.Empty;
                if (characterName == caption) return;
                characterName = caption;
                firstLine = null;
                Invalidate();
            }
        }
        public CompletionVisualState VisualState { get; set; }
        public bool Dark { get; set; }
        public bool CenterName { get; set; } = true;

        public GalleryCharacterNameLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnFontChanged(EventArgs e)
        {
            firstLine = null;
            base.OnFontChanged(e);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            firstLine = null;
            base.OnSizeChanged(e);
        }

        private void MeasureLines(Graphics graphics, int width)
        {
            firstLine = CharacterName;
            secondLine = null;
            int Measure(string text) => TextRenderer.MeasureText(graphics, text, Font, Size.Empty, MeasureFlags).Width;
            if (Height < 2 * Font.Height || Measure(firstLine) <= width)
                return;

            int breakAt = 0;
            bool FitsPrefix(int index) => Measure(firstLine.Substring(0, index).TrimEnd()) <= width;
            for (int index = firstLine.Length - 1; index > 0; index--)
            {
                if (!char.IsWhiteSpace(firstLine[index]) || !FitsPrefix(index)) continue;
                breakAt = index;
                break;
            }
            if (breakAt == 0)
            {
                int[] boundaries = StringInfo.ParseCombiningCharacters(firstLine);
                int low = 0, high = boundaries.Length - 1;
                while (low < high)
                {
                    int middle = (low + high + 1) / 2;
                    if (FitsPrefix(boundaries[middle])) low = middle;
                    else high = middle - 1;
                }
                if (low > 0) breakAt = boundaries[low];
            }
            if (breakAt == 0) return;
            secondLine = firstLine.Substring(breakAt).TrimStart();
            firstLine = firstLine.Substring(0, breakAt).TrimEnd();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            const float iconSize = 10f;
            float iconX = 2f;
            float iconY = (Height - iconSize) / 2f;
            Color iconColor = Dark ? ForeColor : Color.FromArgb(55, 65, 75);
            using (var pen = new Pen(iconColor, 1.4f))
            {
                e.Graphics.DrawEllipse(pen, iconX, iconY, iconSize, iconSize);
                if (VisualState == CompletionVisualState.InProgress)
                {
                    using (var dot = new SolidBrush(iconColor))
                        e.Graphics.FillEllipse(dot, iconX + 3.5f, iconY + 3.5f, 3f, 3f);
                }
                else if (VisualState == CompletionVisualState.Completed)
                {
                    e.Graphics.DrawLines(pen, new[]
                    {
                        new PointF(iconX + 2.2f, iconY + 5.2f),
                        new PointF(iconX + 4.2f, iconY + 7.1f),
                        new PointF(iconX + 8.0f, iconY + 3.0f)
                    });
                }
            }

            const int textLeft = 16;
            const int rightInset = 1;
            var textBounds = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft - rightInset), Height);
            if (textBounds.Width == 0) return;
            if (firstLine == null) MeasureLines(e.Graphics, textBounds.Width);
            var flags = NameFlags | (CenterName ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left);
            if (string.IsNullOrEmpty(secondLine))
                TextRenderer.DrawText(e.Graphics, firstLine, Font, textBounds, ForeColor, flags);
            else
            {
                textBounds.Y = (Height - 2 * Font.Height) / 2;
                textBounds.Height = Font.Height;
                TextRenderer.DrawText(e.Graphics, firstLine, Font, textBounds, ForeColor, flags);
                textBounds.Offset(0, Font.Height);
                TextRenderer.DrawText(e.Graphics, secondLine, Font, textBounds, ForeColor, flags);
            }
        }
    }
}
