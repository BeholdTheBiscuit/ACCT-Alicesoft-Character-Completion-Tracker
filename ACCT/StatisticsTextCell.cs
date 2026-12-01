using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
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
