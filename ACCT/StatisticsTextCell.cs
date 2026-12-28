using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal sealed class StatisticsCellLabel : Label
    {
        private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;

        internal int MeasureRowHeight(int width) => MeasureTextHeight(width - Padding.Horizontal) + Padding.Vertical + 4;

        internal int MeasureUnwrappedWidth()
        {
            int width = 0;
            foreach (string line in Text.Split('\n'))
                width = Math.Max(width, TextRenderer.MeasureText(line, Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width);
            return width + Padding.Horizontal;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var bounds = new Rectangle(Padding.Left, Padding.Top,
                ClientSize.Width - Padding.Horizontal, ClientSize.Height - Padding.Vertical);
            if (bounds.Width <= 0 || bounds.Height <= 0 || Text.Length == 0) return;

            int height = Math.Min(bounds.Height, MeasureTextHeight(bounds.Width));
            bounds.Y += (bounds.Height - height) / 2;
            bounds.Height = height;
            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ForeColor, Wrap | TextFormatFlags.PreserveGraphicsClipping);
        }

        private int MeasureTextHeight(int width) => TextRenderer.MeasureText(Text, Font,
            new Size(Math.Max(1, width), int.MaxValue), Wrap).Height;
    }

    internal sealed class StatisticsTextCell : Panel
    {
        private readonly EmphasizedText caption;

        internal StatisticsTextCell(string source, MatchCollection matches, ScrollableControl scrollHost, Font font)
        {
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            caption = new EmphasizedText(source, matches, scrollHost, font) { Left = 4 };
            Controls.Add(caption);
        }

        internal int MeasureRowHeight(int width)
        {
            caption.FitWidth(width);
            CenterCaption();
            return caption.Height + 2;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (caption != null) CenterCaption();
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            if (caption != null) caption.BackColor = BackColor;
        }

        protected override void OnForeColorChanged(EventArgs e)
        {
            base.OnForeColorChanged(e);
            if (caption != null) caption.ForeColor = ForeColor;
        }

        private void CenterCaption()
        {
            caption.Top = Math.Max(1, (Height - caption.Height) / 2);
        }
    }
}
