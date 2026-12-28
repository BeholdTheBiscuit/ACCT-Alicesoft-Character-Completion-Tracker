using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal static class ProfileAssetCopy
{
    private static readonly HashSet<string> ImageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".ico", ".tif", ".tiff" };

    public static Dictionary<string, string> Plan(string sourceProfile, string destinationProfile,
        List<Dictionary<string, object>> characters, Dictionary<string, object> ui, bool usePreparedAssets,
        out List<string> preparedImages, out List<string> preparedUiAssets)
    {
        string sourceFolder = Path.GetDirectoryName(sourceProfile);
        string sourcePrefix = sourceFolder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string destinationFolder = Path.GetDirectoryName(destinationProfile);
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in new[] { destinationProfile, Path.Combine(destinationFolder, "ui.json"), Path.Combine(destinationFolder, "routes.json") })
        {
            reserved.Add(path);
            reserved.Add(path + ".bak");
        }
        reserved.Add(Path.Combine(destinationFolder, ".acct-profile-save.lock"));

        var destinations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var copies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var matches = new List<string>();
        preparedImages = matches;
        var uiMatches = new List<string>();
        preparedUiAssets = uiMatches;
        var portraitsUsingGeneratedThumbnails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var portraits = FindImagesByName(Path.Combine(destinationFolder, "images"));
        var thumbnails = FindImagesByName(Path.Combine(destinationFolder, "thumbnails"));

        string ResolveSource(string reference) => Path.GetFullPath(Path.Combine(sourceFolder, reference));
        string ImplicitThumbnail(string imagePath) => string.IsNullOrWhiteSpace(imagePath)
            ? null : Path.Combine("thumbnails", Path.GetFileName(imagePath));
        string RelativeToDestination(string path) => path.Substring(destinationFolder.TrimEnd(Path.DirectorySeparatorChar).Length + 1).Replace('\\', '/');

        foreach (var character in characters)
        {
            string imagePath = ReadText(character, "ImagePath");
            string thumbnailPath = ReadText(character, "ThumbnailPath");
            if (string.IsNullOrWhiteSpace(thumbnailPath))
            {
                string implicitPath = ImplicitThumbnail(imagePath);
                if (implicitPath != null && File.Exists(ResolveSource(implicitPath)))
                    character[FindKey(character, "ThumbnailPath") ?? "ThumbnailPath"] = implicitPath;
                else if (!usePreparedAssets && !string.IsNullOrWhiteSpace(imagePath))
                    portraitsUsingGeneratedThumbnails.Add(ResolveSource(imagePath));
            }
        }

        string ReservePath(string preferred, string source = null, bool preventImplicitThumbnail = false)
        {
            string relative = preferred;
            string folder = Path.GetDirectoryName(relative);
            string stem = Path.GetFileNameWithoutExtension(relative);
            string extension = Path.GetExtension(relative);
            string target = Path.Combine(destinationFolder, relative);
            preventImplicitThumbnail |= source != null && portraitsUsingGeneratedThumbnails.Contains(source);
            for (int n = 2; reserved.Contains(target) || Directory.Exists(target) ||
                (File.Exists(target) && !string.Equals(target, source, StringComparison.OrdinalIgnoreCase)) ||
                (preventImplicitThumbnail && File.Exists(Path.Combine(destinationFolder, ImplicitThumbnail(relative)))); n++)
            {
                relative = Path.Combine(folder, stem + " (" + n + ")" + extension);
                target = Path.Combine(destinationFolder, relative);
            }
            reserved.Add(target);
            return relative;
        }

        string ExistingDestinationImage(string reference, string folder)
        {
            if (string.IsNullOrWhiteSpace(reference)) return null;
            string target = Path.GetFullPath(Path.Combine(destinationFolder, reference));
            string prefix = Path.Combine(destinationFolder, folder) + Path.DirectorySeparatorChar;
            return target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                ImageExtensions.Contains(Path.GetExtension(target)) && File.Exists(target) ? target : null;
        }

        bool OfferImage(Dictionary<string, object> character, string property, string folder,
            string implicitPath = null, Dictionary<string, string> byName = null)
        {
            string reference = ReadText(character, property);
            if (!string.IsNullOrWhiteSpace(reference) && File.Exists(ResolveSource(reference))) return false;
            string name = ReadText(character, "Name");
            string match = ExistingDestinationImage(reference, folder) ?? ExistingDestinationImage(implicitPath, folder);
            if (match == null && byName != null && name != null)
                byName.TryGetValue(NormalizeName(name), out match);
            if (match == null) return false;

            string relative = RelativeToDestination(match);
            matches.Add(name + " — " + relative);
            if (usePreparedAssets)
                character[FindKey(character, property) ?? property] = relative;
            else if (string.Equals(match, ExistingDestinationImage(reference, folder), StringComparison.OrdinalIgnoreCase))
                character[FindKey(character, property)] = ReservePath(relative, preventImplicitThumbnail:
                    property == "ImagePath" && string.IsNullOrWhiteSpace(ReadText(character, "ThumbnailPath"))).Replace('\\', '/');
            return true;
        }

        void CopyReference(Dictionary<string, object> record, string property, string reference = null)
        {
            string key = FindKey(record, property);
            if (key == null) return;
            reference = reference ?? record[key] as string;
            if (string.IsNullOrWhiteSpace(reference)) return;
            string source = Path.GetFullPath(Path.Combine(sourceFolder, reference));
            if (!File.Exists(source)) return;

            if (!destinations.TryGetValue(source, out string relative))
            {
                string preferred = source.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase)
                    ? source.Substring(sourcePrefix.Length)
                    : Path.Combine("assets", Path.GetFileName(source));
                relative = ReservePath(preferred, source);
                string target = Path.Combine(destinationFolder, relative);
                destinations.Add(source, relative);
                if (!string.Equals(target, source, StringComparison.OrdinalIgnoreCase))
                    copies.Add(target, source);
            }
            record[key] = relative.Replace(Path.DirectorySeparatorChar, '/');
        }

        void CopyOrOfferUiAsset(string property, string label)
        {
            string key = FindKey(ui, property);
            string reference = ReadText(ui, property);
            if (property == "TooltipFontPath" || property == "InterfaceFontPath") reference = reference?.Trim();
            if (string.IsNullOrWhiteSpace(reference)) return;
            if (File.Exists(ResolveSource(reference)))
            {
                CopyReference(ui, property, reference);
                return;
            }

            string target = Path.GetFullPath(Path.Combine(destinationFolder, reference));
            if (!File.Exists(target)) return;
            uiMatches.Add(label + " — " + reference);
            if (!usePreparedAssets) ui.Remove(key);
        }

        foreach (var character in characters)
        {
            string implicitPath = ImplicitThumbnail(ReadText(character, "ImagePath"));
            bool preparedPortrait = OfferImage(character, "ImagePath", "images", byName: portraits);
            if (!preparedPortrait) CopyReference(character, "ImagePath");
            if (!OfferImage(character, "DetailImagePath", "images"))
                CopyReference(character, "DetailImagePath");
            string copiedImplicitPath = ImplicitThumbnail(ReadText(character, "ImagePath"));
            if (usePreparedAssets && (preparedPortrait || ExistingDestinationImage(copiedImplicitPath, "thumbnails") != null))
                implicitPath = copiedImplicitPath;
            if (!string.IsNullOrWhiteSpace(ReadText(character, "ThumbnailPath"))) implicitPath = null;
            if (!OfferImage(character, "ThumbnailPath", "thumbnails", implicitPath, thumbnails))
                CopyReference(character, "ThumbnailPath");
            if (!usePreparedAssets && copiedImplicitPath != null &&
                string.IsNullOrWhiteSpace(ReadText(character, "ThumbnailPath")) &&
                File.Exists(Path.Combine(destinationFolder, copiedImplicitPath)))
            {
                // A missing portrait still supplies the filename for ACCT's automatic thumbnail lookup.
                string imageKey = FindKey(character, "ImagePath");
                string missingPortrait = Path.Combine("images", Path.GetFileName(ReadText(character, "ImagePath")));
                character[imageKey] = ReservePath(missingPortrait, preventImplicitThumbnail: true).Replace('\\', '/');
            }
        }

        CopyOrOfferUiAsset("AlternateNameIconPath", "Alternate-name icon");
        CopyOrOfferUiAsset("TooltipFontPath", "Tooltip font");
        CopyOrOfferUiAsset("InterfaceFontPath", "ACCT interface font");
        foreach (string property in new[] { "GalleryMarkers", "OverlayMarkers" })
        {
            string key = FindKey(ui, property);
            if (key != null && ui[key] is Dictionary<string, object> markers)
                foreach (var marker in markers.Values.OfType<Dictionary<string, object>>())
                {
                    CopyReference(marker, "ImagePath");
                    if (property == "GalleryMarkers")
                        CopyReference(marker, "DarkImagePath");
                }
        }
        return copies;
    }

    private static string ReadText(Dictionary<string, object> record, string property)
    {
        string key = FindKey(record, property);
        return key == null ? null : record[key] as string;
    }

    private static Dictionary<string, string> FindImagesByName(string folder)
    {
        if (!Directory.Exists(folder)) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        return Directory.EnumerateFiles(folder).Where(path => ImageExtensions.Contains(Path.GetExtension(path)))
            .GroupBy(path => NormalizeName(Path.GetFileNameWithoutExtension(path)), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single(), StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeName(string name) => name.Replace('_', ' ').Trim();

    private static string FindKey(Dictionary<string, object> record, string property)
    {
        return record.Keys.FirstOrDefault(key => string.Equals(key, property, StringComparison.OrdinalIgnoreCase));
    }
}
