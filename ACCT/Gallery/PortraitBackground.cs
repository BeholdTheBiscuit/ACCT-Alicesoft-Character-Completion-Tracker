using System;
using System.Drawing;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal static class PortraitBackground
    {
        // Use the same game-style blue grid behind transparency in thumbnails and full-size portraits.
        internal static void Draw(Graphics graphics, Rectangle bounds, string imageBackground)
        {
            if (string.Equals(imageBackground, "greenGradient", StringComparison.OrdinalIgnoreCase))
            {
                using (var gradient = new System.Drawing.Drawing2D.PathGradientBrush(new[]
                {
                    new Point(bounds.Left, bounds.Top),
                    new Point(bounds.Right, bounds.Top),
                    new Point(bounds.Right, bounds.Bottom),
                    new Point(bounds.Left, bounds.Bottom)
                }))
                {
                    gradient.CenterColor = Color.FromArgb(20, 99, 20);
                    gradient.SurroundColors = new[] { Color.FromArgb(0, 48, 0) };
                    graphics.FillRectangle(gradient, bounds);
                }
                return;
            }

            if (!string.Equals(imageBackground, "blueGrid", StringComparison.OrdinalIgnoreCase))
            {
                graphics.Clear(Color.White);
                return;
            }

            graphics.Clear(Color.FromArgb(0, 88, 153));
            using (var gridPen = new Pen(Color.FromArgb(35, 133, 190), Math.Max(1f, bounds.Width / 520f)))
            using (var borderPen = new Pen(Color.FromArgb(90, 20, 80, 125), Math.Max(1f, bounds.Width / 300f)))
            {
                // The original 227 px portraits have roughly 10 px between grid lines.
                float step = Math.Max(4f, bounds.Width * (10f / 227f));
                for (float x = bounds.Left; x <= bounds.Right; x += step)
                    graphics.DrawLine(gridPen, x, bounds.Top, x, bounds.Bottom);
                for (float y = bounds.Top; y <= bounds.Bottom; y += step)
                    graphics.DrawLine(gridPen, bounds.Left, y, bounds.Right, y);
                graphics.DrawRectangle(borderPen, bounds.Left, bounds.Top, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));
            }
        }

        internal static bool IsGenerated(string imageBackground)
        {
            return string.Equals(imageBackground, "blueGrid", StringComparison.OrdinalIgnoreCase)
                || string.Equals(imageBackground, "greenGradient", StringComparison.OrdinalIgnoreCase);
        }
    }
}
