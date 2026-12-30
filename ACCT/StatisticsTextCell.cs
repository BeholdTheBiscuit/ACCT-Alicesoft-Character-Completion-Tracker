using System;
using System.Drawing;
using System.Linq;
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
        private readonly string source;
        private readonly MatchCollection emphasis;

        internal StatisticsTextCell(string source, MatchCollection matches, ScrollableControl scrollHost, Font font)
        {
            this.source = source;
            emphasis = matches;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            caption = new EmphasizedText(source, matches, scrollHost, font) { Left = 4 };
            Controls.Add(caption);
        }

        internal int MeasureUnwrappedWidth()
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                TextFormatFlags.NoPadding;
            int widest = 0, lineWidth = 0, offset = 0;
            void Measure(string text, Font font)
            {
                var lines = text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i != 0)
                    {
                        widest = Math.Max(widest, lineWidth);
                        lineWidth = 0;
                    }
                    if (lines[i].Length != 0)
                        lineWidth += TextRenderer.MeasureText(lines[i], font, Size.Empty, flags).Width;
                }
            }

            foreach (Match match in emphasis)
            {
                Measure(source.Substring(offset, match.Index - offset), caption.Font);
                using (var font = new Font(caption.Font, caption.Font.Style | InlineEmphasis.GetStyle(match)))
                    Measure(InlineEmphasis.GetText(match), font);
                offset = match.Index + match.Length;
            }
            Measure(source.Substring(offset), caption.Font);
            return Math.Max(widest, lineWidth) + 10;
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

    internal sealed class StatisticsTableLayout : TableLayoutPanel
    {
        private int[] preferredWidths;
        private int[] columnWidths;
        private int measuredWidth = -1;

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            e.Control.TextChanged += InvalidateMeasurements;
            e.Control.FontChanged += InvalidateMeasurements;
            InvalidateMeasurements(this, EventArgs.Empty);
        }

        protected override void OnControlRemoved(ControlEventArgs e)
        {
            e.Control.TextChanged -= InvalidateMeasurements;
            e.Control.FontChanged -= InvalidateMeasurements;
            base.OnControlRemoved(e);
            InvalidateMeasurements(this, EventArgs.Empty);
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            InvalidateMeasurements(this, e);
        }

        private void InvalidateMeasurements(object sender, EventArgs e)
        {
            preferredWidths = null;
            measuredWidth = -1;
        }

        internal int[] DistributeColumnWidths(int width)
        {
            if (measuredWidth == width) return columnWidths;
            measuredWidth = width;
            int count = ColumnCount;
            if (preferredWidths == null)
            {
                preferredWidths = new int[count];
                foreach (Control cell in Controls)
                {
                    int column = GetColumn(cell);
                    int preferred = cell is StatisticsCellLabel label ? label.MeasureUnwrappedWidth()
                        : cell is StatisticsTextCell rich ? rich.MeasureUnwrappedWidth() : 0;
                    preferredWidths[column] = Math.Max(preferredWidths[column], preferred);
                }
            }

            int available = Math.Max(count, width - count - 1);
            int equal = available / count;
            if (columnWidths == null) columnWidths = new int[count];
            for (int i = 0; i < count; i++) columnWidths[i] = equal;
            columnWidths[count - 1] += available % count;

            int floor = Math.Min(36, equal);
            int surplus = 0;
            for (int i = 0; i < count; i++)
                surplus += Math.Max(0, columnWidths[i] - Math.Max(floor, preferredWidths[i]));
            if (surplus == 0) return columnWidths;

            // Spend spare pixels on the smallest gaps first. If a column still
            // needs to wrap, keep its original share instead of shrinking peers.
            foreach (int i in Enumerable.Range(0, count)
                .Where(column => preferredWidths[column] > columnWidths[column])
                .OrderBy(column => preferredWidths[column] - columnWidths[column]))
            {
                int gap = preferredWidths[i] - columnWidths[i];
                if (gap > surplus) break;
                surplus -= gap;
                columnWidths[i] += gap;
                for (int donor = 0; donor < count && gap != 0; donor++)
                {
                    int spare = Math.Max(0, columnWidths[donor] - Math.Max(floor, preferredWidths[donor]));
                    int transfer = Math.Min(gap, spare);
                    columnWidths[donor] -= transfer;
                    gap -= transfer;
                }
            }
            return columnWidths;
        }
    }
}
