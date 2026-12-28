using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class PrototypeFont
    {
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceEx(string path, uint flags, IntPtr reserved);

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr data, uint size, IntPtr reserved, out uint count);

        [DllImport("gdi32.dll")]
        private static extern bool RemoveFontMemResourceEx(IntPtr resource);

        internal sealed class ProfileFont : IDisposable
        {
            private readonly IntPtr data;
            private readonly IntPtr resource;
            private readonly PrivateFontCollection fonts;
            private readonly FontFamily family;

            private ProfileFont(IntPtr data, IntPtr resource, PrivateFontCollection fonts, FontFamily family)
            {
                this.data = data;
                this.resource = resource;
                this.fonts = fonts;
                this.family = family;
            }

            internal static ProfileFont TryOpen(string file)
            {
                if (string.IsNullOrEmpty(file)) return null;
                byte[] bytes;
                try { bytes = File.ReadAllBytes(file); }
                catch (IOException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
                if (bytes.Length == 0) return null;

                IntPtr data = Marshal.AllocCoTaskMem(bytes.Length);
                IntPtr resource = IntPtr.Zero;
                PrivateFontCollection fonts = null;
                ProfileFont opened = null;
                try
                {
                    Marshal.Copy(bytes, 0, data, bytes.Length);
                    resource = AddFontMemResourceEx(data, (uint)bytes.Length, IntPtr.Zero, out _);
                    if (resource == IntPtr.Zero) return null;

                    fonts = new PrivateFontCollection();
                    fonts.AddMemoryFont(data, bytes.Length);
                    var families = fonts.Families;
                    if (families.Length == 0) return null;
                    for (int i = 1; i < families.Length; i++) families[i].Dispose();

                    opened = new ProfileFont(data, resource, fonts, families[0]);
                    return opened;
                }
                catch (ArgumentException) { return null; }
                catch (ExternalException) { return null; }
                finally
                {
                    if (opened == null)
                    {
                        fonts?.Dispose();
                        if (resource != IntPtr.Zero) RemoveFontMemResourceEx(resource);
                        Marshal.FreeCoTaskMem(data);
                    }
                }
            }

            internal Font Create(float size, FontStyle style, GraphicsUnit unit = GraphicsUnit.Point)
            {
                if (family.IsStyleAvailable(style)) return new Font(family, size, style, unit);
                if (family.IsStyleAvailable(FontStyle.Regular)) return new Font(family, size, FontStyle.Regular, unit);
                if (family.IsStyleAvailable(FontStyle.Bold)) return new Font(family, size, FontStyle.Bold, unit);
                if (family.IsStyleAvailable(FontStyle.Italic)) return new Font(family, size, FontStyle.Italic, unit);
                return PrototypeFont.Create(size, style, "system", unit);
            }

            public void Dispose()
            {
                family.Dispose();
                fonts.Dispose();
                RemoveFontMemResourceEx(resource);
                Marshal.FreeCoTaskMem(data);
            }
        }

        internal static string ResolveProfileFontPath(string profileFile, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(profileFile) || string.IsNullOrWhiteSpace(relativePath)) return null;
            try
            {
                if (Path.IsPathRooted(relativePath)) return null;
                string root = Path.GetDirectoryName(Path.GetFullPath(profileFile)) + Path.DirectorySeparatorChar;
                string full = Path.GetFullPath(Path.Combine(root, relativePath));
                string extension = Path.GetExtension(full);
                return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) &&
                    (extension.Equals(".ttf", StringComparison.OrdinalIgnoreCase) || extension.Equals(".otf", StringComparison.OrdinalIgnoreCase))
                    ? full : null;
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }

        private static readonly PrivateFontCollection Fonts = new PrivateFontCollection();
        private static readonly FontFamily Regular = Register("Regular");
        private static readonly FontFamily Bold = Register("Bold");

        private static FontFamily Register(string weight)
        {
            string path = Path.Combine(Path.GetDirectoryName(typeof(PrototypeFont).Assembly.Location),
                "Fonts", "GoNotoKurrent-" + weight + ".ttf");
            if (!File.Exists(path) || AddFontResourceEx(path, 0x10, IntPtr.Zero) <= 0) return null;
            Fonts.AddFontFile(path);
            return Array.Find(Fonts.Families, family => family.Name == "Go Noto Kurrent-" + weight);
        }

        internal static Font Create(float size, FontStyle style = FontStyle.Regular, string preferredFamily = null,
            GraphicsUnit unit = GraphicsUnit.Point)
        {
            if (!string.IsNullOrWhiteSpace(preferredFamily))
            {
                if (!string.Equals(preferredFamily, "system", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (var installedFamily = new FontFamily(preferredFamily))
                        {
                            if (installedFamily.IsStyleAvailable(style))
                                return new Font(installedFamily.Name, size, style, unit);
                            if (installedFamily.IsStyleAvailable(FontStyle.Regular))
                                return new Font(installedFamily.Name, size, FontStyle.Regular, unit);
                        }
                    }
                    catch (ArgumentException)
                    {
                        // The profile can be opened on a machine without its chosen font.
                    }
                }

                return new Font(SystemFonts.MessageBoxFont.FontFamily.Name, size, style, unit);
            }

            bool bold = (style & FontStyle.Bold) != 0;
            var family = bold ? Bold : Regular;
            if (family != null)
                return new Font(family, size, style & ~FontStyle.Bold, unit);
            return new Font("Segoe UI", size, style, unit);
        }
    }
}
