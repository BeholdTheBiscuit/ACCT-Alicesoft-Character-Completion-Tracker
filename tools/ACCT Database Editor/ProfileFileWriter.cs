using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AcctDatabaseEditor;

internal sealed class ProfileSaveConflictException : IOException
{
    public IReadOnlyDictionary<string, string> CurrentVersions { get; }

    public ProfileSaveConflictException(IEnumerable<string> changes, IReadOnlyDictionary<string, string> currentVersions)
        : base(string.Join(Environment.NewLine, changes))
    {
        CurrentVersions = currentVersions;
    }
}

internal static class ProfileFileWriter
{
    private sealed class PendingFile
    {
        public string Path { get; }
        public string StagedPath { get; }
        public string RollbackPath { get; }
        public bool Existed { get; }
        public bool Installed { get; set; }

        public PendingFile(string path)
        {
            Path = path;
            StagedPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            RollbackPath = StagedPath + ".original";
            Existed = File.Exists(path);
        }
    }

    public static Dictionary<string, string> Save(Dictionary<string, string> files, Dictionary<string, string> assets,
        IReadOnlyDictionary<string, string> expectedVersions)
    {
        using (var paths = files.Keys.GetEnumerator())
        {
            if (!paths.MoveNext()) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string lockPath = Path.Combine(Path.GetDirectoryName(paths.Current), ".acct-profile-save.lock");
            // Serialize saves from separate editor instances editing the same profile folder.
            using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 4096, FileOptions.DeleteOnClose))
            {
                CheckVersions(expectedVersions);
                return SaveFiles(files, assets, expectedVersions);
            }
        }
    }

    private static void CheckVersions(IReadOnlyDictionary<string, string> expectedVersions)
    {
        if (expectedVersions == null) return;
        var currentVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var changedFiles = new List<string>();
        foreach (var file in expectedVersions)
        {
            byte[] current = ProfileFileVersion.ReadBytes(file.Key);
            string version = ProfileFileVersion.GetVersion(current);
            currentVersions.Add(file.Key, version);
            if (string.Equals(version, file.Value, StringComparison.Ordinal)) continue;

            changedFiles.Add(file.Key);
            if (current != null && string.Equals(Path.GetFileName(file.Key), "ui.json", StringComparison.OrdinalIgnoreCase))
            {
                try { JsonDuplicateKeyValidation.RejectDuplicateProperties(ProfileFileVersion.DecodeText(current), "ui.json"); }
                catch (InvalidDataException ex) { changedFiles.Add(ex.Message); }
            }
        }
        if (changedFiles.Count > 0)
            throw new ProfileSaveConflictException(changedFiles, currentVersions);
    }

    private static Dictionary<string, string> SaveFiles(Dictionary<string, string> files, Dictionary<string, string> assets,
        IReadOnlyDictionary<string, string> expectedVersions)
    {
        var pending = new List<PendingFile>();
        var recoveryErrors = new List<string>();
        var savedVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string currentPath = "";
        try
        {
            foreach (var file in files)
            {
                currentPath = file.Key;
                byte[] original = ProfileFileVersion.ReadBytes(currentPath);
                // Repeated saves of the same data must preserve the backup of the last real edit.
                if (original != null && ProfileFileVersion.JsonContentEquals(ProfileFileVersion.DecodeText(original), file.Value))
                {
                    savedVersions.Add(currentPath, ProfileFileVersion.GetVersion(original));
                    continue;
                }
                var target = PrepareFile(currentPath, pending);
                if (target.Existed && string.Equals(Path.GetFileName(currentPath), "ui.json", StringComparison.OrdinalIgnoreCase))
                    JsonDuplicateKeyValidation.RejectDuplicateProperties(ProfileFileVersion.DecodeText(original), "ui.json");
                byte[] content = Encoding.UTF8.GetBytes(file.Value + Environment.NewLine);
                File.WriteAllBytes(target.StagedPath, content);
                savedVersions.Add(currentPath, ProfileFileVersion.GetVersion(content));

                if (target.Existed)
                {
                    currentPath = target.Path + ".bak";
                    var backup = PrepareFile(currentPath, pending);
                    File.Copy(target.Path, backup.StagedPath);
                }
            }

            if (assets != null)
            {
                int assetIndex = 0;
                foreach (var asset in assets)
                {
                    currentPath = asset.Key;
                    if (File.Exists(currentPath) || Directory.Exists(currentPath))
                        throw new IOException("This asset destination is already in use.");
                    Directory.CreateDirectory(Path.GetDirectoryName(currentPath));
                    var target = new PendingFile(currentPath);
                    if (target.Existed) throw new IOException("This asset destination is already in use.");
                    pending.Insert(assetIndex++, target);
                    using (var source = File.OpenRead(asset.Value))
                    using (var staged = new FileStream(target.StagedPath, FileMode.CreateNew, FileAccess.Write))
                        source.CopyTo(staged);
                }
            }

            // Another program can edit the originals while the temporary files are being prepared.
            // Check again before replacing any destination file.
            CheckVersions(expectedVersions);
            foreach (var file in pending)
            {
                currentPath = file.Path;
                if (file.Existed)
                    File.Replace(file.StagedPath, file.Path, file.RollbackPath, true);
                else
                    File.Move(file.StagedPath, file.Path);
                file.Installed = true;
            }
            return savedVersions;
        }
        catch (Exception ex) when (!(ex is ProfileSaveConflictException))
        {
            // Undo replacements in reverse order, including backups and newly imported assets.
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var file = pending[i];
                try
                {
                    if (File.Exists(file.RollbackPath))
                    {
                        if (File.Exists(file.Path))
                            File.Replace(file.RollbackPath, file.Path, null, true);
                        else
                            File.Move(file.RollbackPath, file.Path);
                    }
                    else if (file.Installed)
                    {
                        if (file.Existed)
                            throw new IOException("The original file could not be found at " + file.RollbackPath);
                        File.Delete(file.Path);
                    }
                }
                catch (Exception restoreError)
                {
                    recoveryErrors.Add(file.Path + " — " + restoreError.Message +
                        (File.Exists(file.RollbackPath) ? "\r\nOriginal file: " + file.RollbackPath : ""));
                }
            }
            string recovery = recoveryErrors.Count == 0
                ? ""
                : "\r\n\r\nSome files could not be restored:\r\n" + string.Join(Environment.NewLine, recoveryErrors);
            throw new IOException(currentPath + "\r\n" + ex.Message + recovery, ex);
        }
        finally
        {
            foreach (var file in pending)
            {
                DeleteTemporaryFile(file.StagedPath);
                if (recoveryErrors.Count == 0) DeleteTemporaryFile(file.RollbackPath);
            }
        }
    }

    private static PendingFile PrepareFile(string path, List<PendingFile> pending)
    {
        if (Directory.Exists(path)) throw new IOException("A folder already exists at this path.");
        var file = new PendingFile(path);
        if (file.Existed)
        {
            // Detect locked files before any destination or backup is replaced.
            using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }
        pending.Add(file);
        return file;
    }

    private static void DeleteTemporaryFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
