using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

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

        internal static bool JsonContentEquals(string left, string right)
        {
            if (string.Equals(left?.TrimEnd(), right?.TrimEnd(), StringComparison.Ordinal)) return true;
            if (left == null || right == null) return false;
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
            try
            {
                if (!SameValue(serializer.DeserializeObject(left), serializer.DeserializeObject(right))) return false;
                JsonDuplicateKeyValidation.RejectDuplicateProperties(left, "Existing JSON");
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (InvalidDataException) { return false; }

            bool SameValue(object a, object b)
            {
                if (a is Dictionary<string, object> leftFields && b is Dictionary<string, object> rightFields)
                    return leftFields.Count == rightFields.Count && leftFields.All(field =>
                        rightFields.TryGetValue(field.Key, out object value) && SameValue(field.Value, value));
                if (a is object[] leftItems && b is object[] rightItems)
                    return leftItems.Length == rightItems.Length && leftItems.Zip(rightItems, SameValue).All(equal => equal);
                return Equals(a, b);
            }
        }
    }
}
