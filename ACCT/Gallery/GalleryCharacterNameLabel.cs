using System;
using System.Drawing;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    // Draw the same monochrome status glyph used by the details badge beside each tile name.
    internal sealed class GalleryCharacterNameLabel : Label
    {
        public string CharacterName { get; set; } = string.Empty;
        public CompletionVisualState VisualState { get; set; }
        public bool Dark { get; set; }

        public GalleryCharacterNameLabel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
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

            var textBounds = new Rectangle(15, 0, Math.Max(0, Width - 15), Height);
            TextRenderer.DrawText(e.Graphics, CharacterName ?? string.Empty, Font, textBounds, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
        }
    }
}
