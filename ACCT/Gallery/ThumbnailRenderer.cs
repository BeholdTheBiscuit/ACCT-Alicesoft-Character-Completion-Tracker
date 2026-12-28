using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AliceSoftCharacterCompletionTracker.Gallery
{
    internal enum ThumbnailOverlay
    {
        None,
        InProgress,
        Completed
    }

    internal sealed class ThumbnailRenderer
    {
        internal const int ThumbnailSize = 100;
        private const int CacheNameStemLimit = 40;
        private const int CacheHashLength = 16;
        private static readonly object CompletedPortraitTag = new object();
        private readonly string diskCacheFolder;

        internal ThumbnailRenderer(string diskCacheFolder)
        {
            this.diskCacheFolder = diskCacheFolder;
        }

        internal Bitmap Create(string imagePath, bool fitInsideSquare, int cropOffsetX, int cropOffsetY,
            int preferredCropSize, string imageBackground, ThumbnailOverlay overlay)
        {
            Bitmap thumbnail = LoadOrCreateBaseThumbnail(imagePath, fitInsideSquare, cropOffsetX, cropOffsetY, preferredCropSize, imageBackground);
            if (overlay == ThumbnailOverlay.InProgress)
                using (Graphics graphics = Graphics.FromImage(thumbnail))
                    DrawOverlay(graphics, new Rectangle(0, 0, ThumbnailSize, ThumbnailSize), overlay);
            if (PortraitPlaceholder.IsFallbackFile(imagePath)) thumbnail.Tag = overlay;
            else if (overlay == ThumbnailOverlay.Completed) thumbnail.Tag = CompletedPortraitTag;
            return thumbnail;
        }

        // Paint completion using the current theme without rebuilding cached thumbnails.
        internal static bool HasCompletionOverlay(Image image) =>
            ReferenceEquals(image.Tag, CompletedPortraitTag) ||
            (image.Tag is ThumbnailOverlay overlay && overlay == ThumbnailOverlay.Completed);

        internal static void DrawOverlay(Graphics graphics, RectangleF bounds, ThumbnailOverlay overlay, bool dark = false)
        {
            if (overlay != ThumbnailOverlay.None)
            {
                Color overlayColor = overlay == ThumbnailOverlay.Completed
                    ? Color.FromArgb(130, dark ? Color.FromArgb(83, 83, 83) : Color.Gray)
                    : Color.FromArgb(60, Color.LightGreen);
                using (var overlayBrush = new SolidBrush(overlayColor))
                    graphics.FillRectangle(overlayBrush, bounds);
            }
        }

        private Bitmap LoadOrCreateBaseThumbnail(string imagePath, bool fitInsideSquare, int cropOffsetX, int cropOffsetY, int preferredCropSize, string imageBackground)
        {
            string hash = GetDiskThumbnailCacheHash(imagePath, fitInsideSquare, cropOffsetX, cropOffsetY, preferredCropSize, imageBackground);
            string imageName = Path.GetFileNameWithoutExtension(imagePath);
            if (imageName.Length > CacheNameStemLimit)
            {
                int length = char.IsHighSurrogate(imageName[CacheNameStemLimit - 1]) ? CacheNameStemLimit - 1 : CacheNameStemLimit;
                imageName = imageName.Substring(0, length).TrimEnd(' ', '.');
            }
            if (string.IsNullOrWhiteSpace(imageName)) imageName = "thumbnail";
            string diskCachePath = Path.Combine(diskCacheFolder, imageName + "-" + hash.Substring(0, CacheHashLength) + ".png");
            Bitmap cached = TryLoadDiskThumbnailCache(diskCachePath);
            if (cached != null) return cached;

            string legacyCachePath = Path.Combine(diskCacheFolder, hash + ".png");
            cached = TryLoadDiskThumbnailCache(legacyCachePath);
            if (cached != null)
            {
                // Migrate usable entries as they are requested. Read-only caches still work.
                try { File.Move(legacyCachePath, diskCachePath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return cached;
            }

            using (var stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var source = Image.FromStream(stream))
            {
                var area = new Rectangle(0, 0, ThumbnailSize, ThumbnailSize);
                var thumbnail = new Bitmap(area.Width, area.Height);
                using (Graphics graphics = Graphics.FromImage(thumbnail))
                {
                    PortraitBackground.Draw(graphics, area, imageBackground);
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

                    if (fitInsideSquare)
                    {
                        float scale = Math.Min((float)ThumbnailSize / source.Width, (float)ThumbnailSize / source.Height);
                        int width = Math.Max(1, (int)Math.Round(source.Width * scale));
                        int height = Math.Max(1, (int)Math.Round(source.Height * scale));
                        var destination = new Rectangle((ThumbnailSize - width) / 2, (ThumbnailSize - height) / 2, width, height);
                        graphics.DrawImage(source, destination);
                    }
                    else
                    {
                        int cropSize = Math.Min(preferredCropSize > 0 ? preferredCropSize : 120, Math.Min(source.Width, source.Height));
                        int sourceX = Math.Max(0, Math.Min(source.Width - cropSize, (source.Width - cropSize) / 2 + cropOffsetX));
                        int sourceY = Math.Max(0, Math.Min(source.Height - cropSize, Math.Min(20, source.Height - cropSize) + cropOffsetY));
                        var sourceRectangle = new Rectangle(sourceX, sourceY, cropSize, cropSize);
                        graphics.DrawImage(source, area, sourceRectangle, GraphicsUnit.Pixel);
                    }
                }

                TrySaveDiskThumbnailCache(thumbnail, diskCachePath);
                return thumbnail;
            }
        }

        private static string GetDiskThumbnailCacheHash(string imagePath, bool fitInsideSquare, int cropOffsetX, int cropOffsetY, int preferredCropSize, string imageBackground)
        {
            var sourceInfo = new FileInfo(imagePath);
            string cacheVersion = string.Equals(imageBackground, "blueGrid", StringComparison.OrdinalIgnoreCase)
                ? "thumbnail-blue-grid-v3" : "thumbnail-v2";
            string fingerprint = cacheVersion + "|" + Path.GetFullPath(imagePath).ToLowerInvariant()
                + "|" + sourceInfo.Length + "|" + sourceInfo.LastWriteTimeUtc.Ticks
                + "|" + fitInsideSquare + "|" + cropOffsetX + "|" + cropOffsetY + "|" + preferredCropSize + "|" + imageBackground;
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
                hash = sha.ComputeHash(Encoding.UTF8.GetBytes(fingerprint));
            return BitConverter.ToString(hash).Replace("-", string.Empty);
        }

        private static Bitmap TryLoadDiskThumbnailCache(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using (Image cached = Image.FromFile(path))
                    return cached.Width == ThumbnailSize && cached.Height == ThumbnailSize ? new Bitmap(cached) : null;
            }
            catch (Exception)
            {
                // A missing or damaged cache entry is disposable; recreate it from the source image.
                return null;
            }
        }

        private static void TrySaveDiskThumbnailCache(Bitmap thumbnail, string cachePath)
        {
            string temporaryPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cachePath));
                thumbnail.Save(temporaryPath, System.Drawing.Imaging.ImageFormat.Png);
                if (File.Exists(cachePath)) File.Delete(cachePath);
                File.Move(temporaryPath, cachePath);
            }
            catch (Exception)
            {
                // Disk caching is an optimization; the app must still work if the folder is read-only.
                try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch (Exception) { }
            }
        }
    }
}
