using System;
using System.Drawing;
using System.IO;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal static class PortraitPlaceholder
    {
        internal static bool IsFallbackFile(string path) =>
            string.Equals(Path.GetFileName(path), "unknown_character.png", StringComparison.OrdinalIgnoreCase);

        internal static Bitmap CloneBitmap(Bitmap source)
        {
            var copy = (Bitmap)source.Clone();
            copy.Tag = source.Tag;
            return copy;
        }

        // The tag records that the image is a placeholder, together with its gallery overlay.
        // Both themes can then reuse the same decoded images and thumbnail cache.
        internal static bool IsPlaceholder(Image image) => image == null || image.Tag is ThumbnailOverlay;

        internal static void DrawDark(Graphics graphics, Rectangle bounds, Image image)
        {
            using (var background = new SolidBrush(ThemePalette.SectionInset(true)))
                graphics.FillRectangle(background, bounds);
            using (var silhouette = new SolidBrush(ThemePalette.DarkSectionHeader))
            {
                float size = Math.Min(bounds.Width, bounds.Height);
                float left = bounds.X + (bounds.Width - size) / 2;
                float top = bounds.Bottom - size;
                graphics.FillEllipse(silhouette, left + size * .36f, top + size * .18f, size * .28f, size * .28f);
                graphics.FillEllipse(silhouette, left + size * .21f, top + size * .55f, size * .58f, size * .52f);
                graphics.FillRectangle(silhouette, left + size * .21f, top + size * .78f, size * .58f, size * .25f);
            }
            if (image?.Tag is ThumbnailOverlay overlay) ThumbnailRenderer.DrawOverlay(graphics, bounds, overlay, dark: true);
        }
    }
}
