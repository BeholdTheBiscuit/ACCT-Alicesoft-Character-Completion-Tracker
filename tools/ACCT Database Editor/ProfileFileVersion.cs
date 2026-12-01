using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace AcctDatabaseEditor
{
    internal static class ProfileFileVersion
    {
        internal static string ReadText(string path, Dictionary<string, string> versions)
        {
            byte[] bytes = ReadBytes(path);
            versions.Add(path, GetVersion(bytes));
            return DecodeText(bytes);
        }

        internal static string DecodeText(byte[] bytes)
        {
            if (bytes == null) return null;
            using (var stream = new MemoryStream(bytes))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        internal static byte[] ReadBytes(string path)
        {
            try { return File.ReadAllBytes(path); }
            catch (FileNotFoundException) { return null; }
        }

        internal static string GetVersion(byte[] bytes)
        {
            if (bytes == null) return null;
            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(bytes));
        }
    }
}
