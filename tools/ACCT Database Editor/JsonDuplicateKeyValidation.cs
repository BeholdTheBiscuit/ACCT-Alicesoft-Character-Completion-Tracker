using System.IO;
using AliceSoftCharacterCompletionTracker.Validation;

namespace AcctDatabaseEditor
{
    internal static class JsonDuplicateKeyValidation
    {
        internal static void RejectDuplicateProperties(string json, string source)
        {
            var locations = new JsonSourceLocationIndex(json, findDuplicateProperties: true);
            string error = locations.GetDuplicatePropertyError();
            if (error != null)
                throw new InvalidDataException(source + " " + error + ". Keep one entry.");
        }
    }
}
