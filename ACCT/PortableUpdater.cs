using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AliceSoftCharacterCompletionTracker
{
    internal static class PortableUpdater
    {
        private const string StagePrefix = ".acct-update-";
        private const string PackageFile = "update.zip";
        private const string FailureNotice = "ACCT-Update-Result.txt";
        private const string HelperCommand = "--install-acct-update";
        private const string ProgramName = "ACCT.exe";

        private static readonly HashSet<string> ProgramFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ProgramName, "ACCT.exe.config", "README.md", "CHANGELOG.md", "CUSTOM_GAMES.md", "THUMBNAILS.md",
            "ThumbnailCropTool.html", "GameData/README.md",
            "Fonts/GoNotoKurrent-Regular.ttf", "Fonts/GoNotoKurrent-Bold.ttf", "Fonts/UNLICENSE.txt"
        };
        private static readonly HashSet<string> BundledGames = new HashSet<string>(StringComparer.Ordinal)
        {
            "DaiAkuji", "DaiBanchou", "DaiTeikoku", "Sengoku Rance"
        };
        private static readonly HashSet<string> BundledDataFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "characters.json", "ui.json", "routes.json", "game_progress.json", "SOURCE.md"
        };
        private static readonly HashSet<string> ImageTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".ico"
        };

        internal static async Task<string> StageAsync(GitHubRelease release, CancellationToken cancellation)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            CheckForReparsePoint(root);
            string stage = Path.Combine(root, StagePrefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                string path = Path.Combine(stage, PackageFile);
                using (var client = new HttpClient())
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                {
                    timeout.CancelAfter(TimeSpan.FromMinutes(3));
                    using (var response = await client.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();
                        using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                        {
                            var buffer = new byte[81920];
                            int count;
                            while ((count = await source.ReadAsync(buffer, 0, buffer.Length, timeout.Token).ConfigureAwait(false)) != 0)
                            {
                                if (output.Length + count > release.PackageSize) throw new InvalidDataException("The update is larger than expected.");
                                await output.WriteAsync(buffer, 0, count, timeout.Token).ConfigureAwait(false);
                            }
                        }
                    }
                }
                using (var archive = OpenVerifiedPackage(path, release))
                {
                    var entries = FindProgramFiles(archive, release, root);
                    var executable = entries.Single(file => file.Destination.EndsWith(Path.DirectorySeparatorChar + ProgramName, StringComparison.OrdinalIgnoreCase));
                    VerifyVersion(executable.Entry, Path.Combine(stage, "version-check.exe"), release.Version);
                }
                cancellation.ThrowIfCancellationRequested();
                return stage;
            }
            catch
            {
                CleanStage(stage);
                throw;
            }
        }

        internal static string TakeInstallFailure()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FailureNotice);
            try
            {
                if (!File.Exists(path)) return null;
                string notice = File.ReadAllText(path);
                File.Delete(path);
                return notice;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal static void StartInstaller(string stage, GitHubRelease release)
        {
            string helper = Path.Combine(Path.GetTempPath(), "ACCT-Update-" + Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                File.Copy(Application.ExecutablePath, helper);
                string config = Application.ExecutablePath + ".config";
                if (File.Exists(config)) File.Copy(config, helper + ".config");
                using (var current = Process.GetCurrentProcess())
                {
                    string arguments = FormattableString.Invariant(
                        $"{HelperCommand} {current.Id} {current.StartTime.ToUniversalTime().Ticks} \"{stage}\" {release.Version} {release.PackageName} {release.PackageSize} {release.Digest}");
                    using (var worker = Process.Start(new ProcessStartInfo(helper, arguments)
                    {
                        UseShellExecute = false, CreateNoWindow = true
                    }))
                        if (worker == null) throw new IOException("Could not start the update installer.");
                }
            }
            catch
            {
                TryDeleteFile(helper);
                TryDeleteFile(helper + ".config");
                throw;
            }
        }

        internal static bool TryRunHelper(string[] args)
        {
            if (args.Length == 0 || args[0] != HelperCommand) return false;
            if (args.Length != 8 || !int.TryParse(args[1], out int parentId) || parentId <= 0 ||
                !long.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out long parentStart) ||
                !Version.TryParse(args[4], out var version) || version.Build < 0 || version.Revision >= 0 ||
                version <= GitHubRelease.InstalledVersion ||
                !long.TryParse(args[6], NumberStyles.None, CultureInfo.InvariantCulture, out long size)) return true;

            var release = GitHubRelease.WithPackage(version, args[5], args[7], size);
            string stage = Path.GetFullPath(args[3]);
            var root = Directory.GetParent(stage);
            if (release == null || !IsStage(stage, root)) return true;

            string exe = Path.Combine(root.FullName, ProgramName);
            string log = Path.Combine(stage, "result.txt");
            try
            {
                WaitForProgram(parentId, parentStart, exe);
                string lockPath = Path.Combine(root.FullName, ".acct-update.lock");
                CheckForReparsePoint(lockPath);
                using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose))
                {
                    if (FileVersionInfo.GetVersionInfo(exe).ProductVersion != GitHubRelease.InstalledVersion.ToString())
                        throw new IOException("ACCT changed while the update was waiting to install.");

                    Exception installError = ApplyPackage(stage, root.FullName, release, () => Relaunch(exe, root.FullName));
                    if (installError != null)
                    {
                        try { File.WriteAllText(Path.Combine(root.FullName, FailureNotice), installError.Message); }
                        finally { Relaunch(exe, root.FullName); }
                    }
                }
                CleanStage(stage);
            }
            catch (Exception ex)
            {
                // Keep the stage and backups if recovery itself fails.
                try { File.WriteAllText(log, ex.ToString()); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                MessageBox.Show(ex.Message, "ACCT", MessageBoxButtons.OK, MessageBoxIcon.None);
            }
            return true;
        }

        private static void WaitForProgram(int parentId, long parentStart, string executable)
        {
            Process process;
            try { process = Process.GetProcessById(parentId); }
            catch (ArgumentException) { return; }
            using (process)
            {
                try
                {
                    if (process.HasExited || process.StartTime.ToUniversalTime().Ticks != parentStart) return;
                    if (!string.Equals(process.MainModule.FileName, executable, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("The process waiting to exit is not this ACCT installation.");
                    if (!process.WaitForExit(45000)) throw new IOException("ACCT did not close in time. No update was installed.");
                }
                catch (InvalidOperationException) when (process.HasExited) { }
                catch (Win32Exception) when (process.HasExited) { }
            }
        }

        private static void Relaunch(string executable, string directory)
        {
            using (var process = Process.Start(new ProcessStartInfo(executable) { WorkingDirectory = directory, UseShellExecute = false }))
            {
                if (process == null) throw new IOException("Could not reopen ACCT.");
                try { process.WaitForInputIdle(15000); }
                catch (InvalidOperationException) when (process.HasExited) { }
                if (process.HasExited) throw new IOException("ACCT closed unexpectedly after the update.");
            }
        }

        private static Exception ApplyPackage(string stage, string root, GitHubRelease release, Action relaunch)
        {
            var installed = new List<(string Destination, string Backup)>();
            try
            {
                using (var archive = OpenVerifiedPackage(Path.Combine(stage, PackageFile), release))
                {
                    var files = FindProgramFiles(archive, release, root);
                    for (int i = 0; i < files.Count; i++)
                        Extract(files[i].Entry, Path.Combine(stage, "incoming-" + i));
                    string incomingExe = Path.Combine(stage, "incoming-" + (files.Count - 1));
                    CheckVersion(incomingExe, release.Version);
                    string incomingInventory = Path.Combine(stage, "incoming-inventory");
                    InstalledUpdateFiles.Write(incomingInventory, release.Version,
                        files.Select((file, i) => (file.Name, Path.Combine(stage, "incoming-" + i))));
                    var previousFiles = InstalledUpdateFiles.Read(root, GitHubRelease.InstalledVersion);
                    var newNames = new HashSet<string>(files.Select(file => file.Name), StringComparer.OrdinalIgnoreCase);

                    // Finish updating the data and recording its inventory before replacing ACCT.exe.
                    for (int i = 0; i < files.Count - 1; i++)
                        InstallFile(stage, Path.Combine(stage, "incoming-" + i), ResolveProgramFile(root, files[i].Name), installed);
                    RemoveRetiredFiles(root, stage, previousFiles, newNames, installed);
                    InstallFile(stage, incomingInventory, ResolveProgramFile(root, InstalledUpdateFiles.FileName), installed);
                    InstalledUpdateFiles.Hide(root);
                    InstallFile(stage, incomingExe, ResolveProgramFile(root, ProgramName), installed);
                }
                relaunch();
                return null;
            }
            catch (Exception installError)
            {
                var recoveryErrors = new List<Exception>();
                for (int i = installed.Count - 1; i >= 0; i--)
                {
                    var file = installed[i];
                    try
                    {
                        if (file.Backup == null) File.Delete(file.Destination);
                        else if (File.Exists(file.Backup))
                        {
                            if (File.Exists(file.Destination)) File.Replace(file.Backup, file.Destination, null);
                            else File.Move(file.Backup, file.Destination);
                        }
                        else if (!File.Exists(file.Destination))
                            throw new IOException("The original file could not be restored: " + file.Destination);
                    }
                    catch (Exception ex) { recoveryErrors.Add(ex); }
                }
                if (recoveryErrors.Count != 0)
                {
                    recoveryErrors.Insert(0, installError);
                    throw new AggregateException("Some files could not be restored. The backups remain in " + stage, recoveryErrors);
                }
                return installError;
            }
        }

        private static void InstallFile(string stage, string incoming, string destination,
            List<(string Destination, string Backup)> installed)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            if (File.Exists(destination))
            {
                string backup = Path.Combine(stage, "backup-" + installed.Count);
                installed.Add((destination, backup));
                File.Replace(incoming, destination, backup);
            }
            else
            {
                File.Move(incoming, destination);
                installed.Add((destination, null));
            }
        }

        private static void RemoveRetiredFiles(string root, string stage, Dictionary<string, string> previousFiles,
            HashSet<string> newNames, List<(string Destination, string Backup)> installed)
        {
            if (previousFiles == null) return;
            string version = GitHubRelease.InstalledVersion.ToString();
            string shortVersion = GitHubRelease.InstalledVersion.ToString(2);
            foreach (var old in previousFiles)
            {
                if (newNames.Contains(old.Key) || !(ProgramFiles.Contains(old.Key) || IsBundledGameFile(old.Key) ||
                    old.Key == "docs/acct-screenshot.jpg" || old.Key == $"ACCT-{version}-RELEASE-NOTES.md" ||
                    old.Key == $"ACCT-{shortVersion}-RELEASE-NOTES.md")) continue;

                try
                {
                    string path = ResolveProgramFile(root, old.Key);
                    if (!File.Exists(path)) continue;
                    // Keep the file protected against writes while checking its identity and moving it to backup.
                    using (var original = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                    {
                        if (!string.Equals(InstalledUpdateFiles.Digest(original), old.Value, StringComparison.OrdinalIgnoreCase)) continue;
                        string backup = Path.Combine(stage, "backup-" + installed.Count);
                        File.Move(path, backup);
                        installed.Add((path, backup));
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static ZipArchive OpenVerifiedPackage(string path, GitHubRelease release)
        {
            CheckForReparsePoint(path);
            var stream = File.OpenRead(path);
            try
            {
                if (stream.Length != release.PackageSize || !string.Equals(InstalledUpdateFiles.Digest(stream), release.Digest,
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The downloaded update did not match the SHA-256 digest published by GitHub.");
                stream.Position = 0;
                return new ZipArchive(stream, ZipArchiveMode.Read);
            }
            catch { stream.Dispose(); throw; }
        }

        private static List<(ZipArchiveEntry Entry, string Name, string Destination)> FindProgramFiles(
            ZipArchive archive, GitHubRelease release, string root)
        {
            string archiveName = Path.GetFileNameWithoutExtension(release.PackageName);
            string prefix = archiveName + "/";
            var files = new List<(ZipArchiveEntry Entry, string Name, string Destination)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long unpacked = 0;
            foreach (var entry in archive.Entries)
            {
                if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidDataException("The ZIP does not have the expected ACCT folder.");
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;

                string name = entry.FullName.Substring(prefix.Length);
                if (!ProgramFiles.Contains(name) && name != archiveName + "-RELEASE-NOTES.md" && !IsBundledGameFile(name))
                    throw new InvalidDataException("Unexpected file in the update ZIP: " + name);
                string destination = ResolveProgramFile(root, name);
                if (!seen.Add(destination)) throw new InvalidDataException("Duplicate file in the update ZIP: " + name);
                unpacked += entry.Length;
                if (unpacked > 1024L * 1024 * 1024 || files.Count >= 10000)
                    throw new InvalidDataException("The unpacked update is larger than expected.");
                files.Add((entry, name, destination));
            }
            if (!files.Any(file => file.Name == ProgramName)) throw new InvalidDataException("The update ZIP is missing ACCT.exe.");
            return files.OrderBy(file => file.Name == ProgramName).ToList();
        }

        private static bool IsBundledGameFile(string name)
        {
            string[] parts = name.Split('/');
            if (parts.Length < 3 || parts[0] != "GameData" || !BundledGames.Contains(parts[1])) return false;
            if (parts.Length == 3) return BundledDataFiles.Contains(parts[2]);
            return (parts[2] == "images" || parts[2] == "thumbnails") &&
                (parts[parts.Length - 1] == ".gitkeep" || ImageTypes.Contains(Path.GetExtension(parts[parts.Length - 1])));
        }

        private static string ResolveProgramFile(string root, string name)
        {
            string path = root;
            foreach (string part in name.Split('/'))
            {
                if (part.Length == 0 || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal) ||
                    part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || IsDeviceName(part))
                    throw new InvalidDataException("Invalid update path: " + name);
                path = Path.Combine(path, part);
                CheckForReparsePoint(path);
            }
            return path;
        }

        private static bool IsDeviceName(string component)
        {
            string stem = component.Split('.')[0].TrimEnd().ToUpperInvariant();
            return stem == "CON" || stem == "NUL" || stem == "AUX" || stem == "PRN" ||
                (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) &&
                    "123456789¹²³".IndexOf(stem[3]) >= 0);
        }

        private static void CheckForReparsePoint(string path)
        {
            if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The updater cannot replace a linked path: " + path);
        }

        private static void VerifyVersion(ZipArchiveEntry executable, string path, Version version)
        {
            Extract(executable, path);
            CheckVersion(path, version);
            File.Delete(path);
        }

        private static void Extract(ZipArchiveEntry entry, string path)
        {
            using (Stream content = entry.Open())
            using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                content.CopyTo(output);
        }

        private static void CheckVersion(string executable, Version version)
        {
            if (FileVersionInfo.GetVersionInfo(executable).ProductVersion != version.ToString())
                throw new InvalidDataException("The executable in the ZIP does not match the release version.");
        }

        internal static void CleanStage(string stage)
        {
            stage = Path.GetFullPath(stage);
            if (!IsStage(stage, Directory.GetParent(stage))) return;
            try { Directory.Delete(stage, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static bool IsStage(string stage, DirectoryInfo parent)
        {
            string name = Path.GetFileName(stage);
            return parent != null && Directory.Exists(stage) &&
                name.StartsWith(StagePrefix, StringComparison.Ordinal) &&
                Guid.TryParseExact(name.Substring(StagePrefix.Length), "N", out _) &&
                (parent.Attributes & FileAttributes.ReparsePoint) == 0 &&
                (File.GetAttributes(stage) & FileAttributes.ReparsePoint) == 0;
        }

        private static void TryDeleteFile(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
