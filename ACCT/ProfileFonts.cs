using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    // Keep private font collections and their cached variants alive while controls can reference them.
    internal sealed class ProfileFonts
    {
        private readonly string family;
        private readonly PrototypeFont.ProfileFont profileFont;
        private readonly Dictionary<(float Size, FontStyle Style, GraphicsUnit Unit), Font> variants =
            new Dictionary<(float, FontStyle, GraphicsUnit), Font>();
        private static readonly Dictionary<string, ProfileFonts> Sources =
            new Dictionary<string, ProfileFonts>(StringComparer.OrdinalIgnoreCase);

        internal static readonly ProfileFonts Default = new ProfileFonts(Control.DefaultFont.Name, null);
        internal static readonly ProfileFonts GalleryDefault = new ProfileFonts("Segoe UI", null);
        internal static readonly ProfileFonts TooltipDefault = new ProfileFonts(null, null);

        private ProfileFonts(string family, PrototypeFont.ProfileFont profileFont)
        {
            this.family = family;
            this.profileFont = profileFont;
        }

        internal static ProfileFonts ForProfile(string family, string fontPath, ProfileFonts fallback = null)
        {
            fallback = fallback ?? Default;
            string version = null;
            if (!string.IsNullOrEmpty(fontPath))
            {
                var file = new FileInfo(fontPath);
                try
                {
                    if (file.Exists)
                        version = $"{file.LastWriteTimeUtc.Ticks}:{file.CreationTimeUtc.Ticks}:{file.Length}";
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (version == null) fontPath = null;
            }
            bool hasFamily = !string.IsNullOrWhiteSpace(family);
            if (!hasFamily && fontPath == null) return fallback;

            string key = family + "\0" + fontPath + "\0" + version;
            if (Sources.TryGetValue(key, out ProfileFonts fonts)) return fonts;

            var profileFont = PrototypeFont.ProfileFont.TryOpen(fontPath);
            if (profileFont == null && fontPath != null) return ForProfile(family, null, fallback);
            fonts = new ProfileFonts(family, profileFont);
            Sources.Add(key, fonts);
            return fonts;
        }

        internal Font Get(float size, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point)
        {
            var key = (size, style, unit);
            if (!variants.TryGetValue(key, out Font font))
            {
                font = profileFont?.Create(size, style, unit) ?? PrototypeFont.Create(size, style, family, unit);
                variants.Add(key, font);
            }
            return font;
        }
    }
}
