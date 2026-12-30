using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class InstalledUpdateFiles
    {
        internal const string FileName = ".acct-installed-files.tsv";

        internal static void Hide(string root)
        {
            string path = Path.Combine(root, FileName);
            if (!File.Exists(path)) return;
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & (FileAttributes.Hidden | FileAttributes.ReparsePoint)) == 0)
                    File.SetAttributes(path, attributes | FileAttributes.Hidden);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static Dictionary<string, string> Read(string root, Version version)
        {
            string path = Path.Combine(root, FileName);
            try
            {
                if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
                {
                    using (var stream = File.OpenRead(path))
                    {
                        var recorded = ReadInventory(stream, version);
                        if (recorded != null) return recorded;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            // These releases predate the sidecar used by the updater.
            using (var baseline = typeof(InstalledUpdateFiles).Assembly.GetManifestResourceStream($"ACCT.UpdateData.{version}.tsv"))
                return baseline == null ? null : ReadInventory(baseline, version);
        }

        private static Dictionary<string, string> ReadInventory(Stream stream, Version version)
        {
            if (stream.Length > 4 * 1024 * 1024) return null;
            using (var reader = new StreamReader(stream))
            {
                if (reader.ReadLine() != version.ToString()) return null;
                var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length < 66 || line[64] != '\t' || files.Count >= 10000) return null;
                    for (int i = 0; i < 64; i++)
                        if (!Uri.IsHexDigit(line[i])) return null;
                    string name = line.Substring(65);
                    if (files.ContainsKey(name)) return null;
                    files.Add(name, line.Substring(0, 64));
                }
                return files;
            }
        }

        internal static void Write(string path, Version version, IEnumerable<(string Name, string Source)> files)
        {
            using (var writer = new StreamWriter(path))
            {
                writer.WriteLine(version);
                foreach (var file in files)
                    using (var source = File.OpenRead(file.Source))
                        writer.WriteLine(Digest(source) + "\t" + file.Name);
            }
        }

        internal static string Digest(Stream source)
        {
            using (var sha256 = SHA256.Create())
                return BitConverter.ToString(sha256.ComputeHash(source)).Replace("-", "");
        }
    }
}
