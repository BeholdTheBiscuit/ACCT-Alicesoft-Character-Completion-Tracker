using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    internal enum ProfileImageStatus { Readable, Missing, Unreadable }

    internal static class ProfileImageFile
    {
        internal static ProfileImageStatus Read(string path, Action<Image> useImage = null)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                using (var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true))
                    useImage?.Invoke(image);
                return ProfileImageStatus.Readable;
            }
            catch (FileNotFoundException) { return ProfileImageStatus.Missing; }
            catch (DirectoryNotFoundException) { return ProfileImageStatus.Missing; }
            // GDI+ can also report invalid image data as OutOfMemoryException.
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is SecurityException || ex is ArgumentException || ex is NotSupportedException ||
                ex is ExternalException || ex is OutOfMemoryException)
            {
                return ProfileImageStatus.Unreadable;
            }
        }
    }
}
