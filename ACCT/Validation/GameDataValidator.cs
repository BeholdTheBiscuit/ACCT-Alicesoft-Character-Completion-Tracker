using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    internal sealed partial class GameDataValidator
    {
        private readonly Func<string, string> T;

        internal GameDataValidator(Func<string, string> translate)
        {
            T = translate;
        }

        // The manual validator reports issues across the profile, including optional assets.
        internal ValidationResults ValidateProfile(string databasePath, out bool hasErrors)
        {
            var results = new ValidationResults(T);
            ValidateJsonFile(databasePath, expectCharacterArray: true, results);

            string databaseFolder = Path.GetDirectoryName(Path.GetFullPath(databasePath));
            string routesPath = Path.Combine(databaseFolder, "routes.json");
            if (File.Exists(routesPath))
                ValidateRoutesFile(routesPath, results);
            else
                results.Add("INFO: " + routesPath + " — " + T("Optional routes file is not present."));

            string uiPath = Path.Combine(databaseFolder, "ui.json");
            if (File.Exists(uiPath))
                ValidateJsonFile(uiPath, expectCharacterArray: false, results);
            else
                results.Add("INFO: " + uiPath + " — " + T("Optional UI settings file is not present."));

            string gameProgressPath = Path.Combine(databaseFolder, "game_progress.json");
            if (File.Exists(gameProgressPath))
                ValidateGameProgressFile(gameProgressPath, databasePath, results);

            results.ApplyDisplayLimit();
            hasErrors = results.HasErrors;
            int warningCount = results.Count(result => result.StartsWith("WARNING:", StringComparison.Ordinal));
            int errorCount = results.Count(result => result.StartsWith("ERROR:", StringComparison.Ordinal));
            int filesChecked = results.Count(result => result.StartsWith("CHECKED:", StringComparison.Ordinal));
            results.Add("");
            if (results.SuppressedCount > 0)
                results.Add(T("Validation summary:") + " " + filesChecked + " " + T("files checked") + ". " +
                    T("At least 100 issues were found; additional details were omitted."));
            else
                results.Add(T("Validation summary:") + " " + filesChecked + " " + T("files checked") + ", " +
                    errorCount + " " + T("errors") + ", " + warningCount + " " + T("warnings") + ".");

            return results;
        }

        // The load path rejects critical character-data issues before replacing the active game.
        internal bool TryReadCharacterDatabase(string databasePath, out List<Character> characters, out string error)
        {
            characters = null;
            error = string.Empty;

            if (!File.Exists(databasePath))
            {
                error = Path.GetFullPath(databasePath) + Environment.NewLine + T("File not found.");
                return false;
            }

            string json = string.Empty;
            try
            {
                json = File.ReadAllText(databasePath);
                var syntaxScanner = new JsonSyntaxScanner(json);
                if (!syntaxScanner.IsValid())
                {
                    var syntaxLocation = JsonSourceLocation.FromOffset(json, syntaxScanner.ErrorPosition);
                    error = Path.GetFullPath(databasePath) + " (" + T("line") + " " + syntaxLocation.Line + ", " +
                        T("column") + " " + syntaxLocation.Column + ")" + Environment.NewLine +
                        T("Invalid JSON syntax:") + " " + syntaxScanner.Error;
                    return false;
                }
                var sourceLocations = new JsonSourceLocationIndex(json, findDuplicateProperties: true);
                string duplicateError = sourceLocations.GetDuplicatePropertyError(T);
                if (duplicateError != null)
                {
                    error = Path.GetFullPath(databasePath) + Environment.NewLine + duplicateError;
                    return false;
                }
                string routesPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath)), "routes.json");
                string duplicateRouteKey = ReadDuplicateRouteKey(routesPath);
                if (duplicateRouteKey != null)
                {
                    error = routesPath + Environment.NewLine + duplicateRouteKey;
                    return false;
                }
                object parsedRoot = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).DeserializeObject(json);
                var parsedEntries = parsedRoot as object[];
                if (parsedEntries == null)
                {
                    error = Path.GetFullPath(databasePath) + FormatJsonLocation(sourceLocations, "$" ) + Environment.NewLine +
                        T("The JSON root must be a character list.");
                    return false;
                }

                var issues = new List<string>();
                for (int i = 0; i < parsedEntries.Length; i++)
                {
                    string item = "[" + i + "]";
                    if (!(parsedEntries[i] is Dictionary<string, object> record))
                    {
                        if (!AddCriticalIssue(issues, item + FormatJsonLocation(sourceLocations, "$" + item) +
                            " — " + T("Character entry must be an object."))) break;
                    }
                    else if (TryGetJsonProperty(record, "Name", out object name) && name != null && !(name is string) &&
                        !AddCriticalIssue(issues, item + ".Name" + FormatJsonLocation(sourceLocations, "$" + item + ".Name") +
                            " — " + T("Expected text."))) break;
                }
                if (issues.Count > 0)
                {
                    error = Path.GetFullPath(databasePath) + Environment.NewLine + string.Join(Environment.NewLine, issues);
                    return false;
                }

                foreach (var issue in ChecklistIdValidation.Check(parsedEntries, T))
                    if (!AddCriticalIssue(issues, issue.Path + FormatJsonLocation(sourceLocations, "$" + issue.Path) +
                        " — " + issue.Message)) break;
                if (issues.Count > 0)
                {
                    error = Path.GetFullPath(databasePath) + Environment.NewLine + string.Join(Environment.NewLine, issues);
                    return false;
                }

                JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                string structuredUi = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath)), "ui.json");
                string metadataUiJson = File.Exists(structuredUi) ? File.ReadAllText(structuredUi) : "{}";
                var uiLocations = new JsonSourceLocationIndex(metadataUiJson, findDuplicateProperties: true);
                string duplicateUiKey = uiLocations.GetDuplicatePropertyError(T);
                if (duplicateUiKey != null)
                {
                    error = structuredUi + Environment.NewLine + duplicateUiKey;
                    return false;
                }
                var structuredErrors = StructuredMetadataValidation.Check(json, metadataUiJson);
                if (structuredErrors.Count > 0)
                {
                    error = string.Join(Environment.NewLine, structuredErrors); return false;
                }
                characters = serializer.Deserialize<List<Character>>(json);
                if (characters == null)
                {
                    error = Path.GetFullPath(databasePath) + Environment.NewLine + T("The JSON root must be a character list.");
                    return false;
                }

                var metadataUi = serializer.Deserialize<Dictionary<string, object>>(metadataUiJson);
                var metadataDefinitions = metadataUi.TryGetValue("MetadataFields", out object definitions)
                    ? serializer.Deserialize<List<MetadataField>>(serializer.Serialize(definitions))
                    : new List<MetadataField>();
                if (metadataUi.TryGetValue("BiographyFieldOrder", out object order))
                {
                    var positions = serializer.Deserialize<List<string>>(serializer.Serialize(order))
                        .Select((key, index) => new { key, index }).ToDictionary(entry => entry.key, entry => entry.index);
                    foreach (var field in metadataDefinitions)
                        if (positions.TryGetValue(field.Key, out int index))
                            field.BiographyOrder = index;
                }
                foreach (Character character in characters.Where(character => character != null))
                {
                    character.CGRequirements = NormalizeCgEntries(character.CGList, serializer);
                    character.MetadataFields = metadataDefinitions;

                }

                var seenNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < characters.Count; i++)
                {
                    Character character = characters[i];
                    if (string.IsNullOrWhiteSpace(character.Name))
                    {
                        string namePath = sourceLocations.TryGet("$[" + i + "].Name", out JsonSourceLocation nameLocation)
                            ? "$[" + i + "].Name" : "$[" + i + "]";
                        if (!AddCriticalIssue(issues, "[" + i + "].Name" + FormatJsonLocation(sourceLocations, namePath) +
                            " — " + T("Character name is missing or empty."))) break;
                        continue;
                    }
                    string nameKey = character.Name.Trim();
                    if (seenNames.TryGetValue(nameKey, out int firstIndex))
                    {
                        string duplicateIssue = "[" + i + "].Name" + FormatJsonLocation(sourceLocations, "$[" + i + "].Name") +
                            " — " + T("Duplicate character name") + " '" + character.Name + "' (" + T("first seen at") +
                            " [" + firstIndex + "]";
                        if (sourceLocations.TryGet("$[" + firstIndex + "].Name", out JsonSourceLocation firstLocation))
                            duplicateIssue += ", " + T("line") + " " + firstLocation.Line;
                        duplicateIssue += ").";
                        if (!AddCriticalIssue(issues, duplicateIssue)) break;
                    }
                    else
                        seenNames.Add(nameKey, i);
                }

                if (issues.Count > 0)
                {
                    error = Path.GetFullPath(databasePath) + Environment.NewLine + string.Join(Environment.NewLine, issues);
                    characters = null;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = Path.GetFullPath(databasePath) + GetJsonErrorLocation(ex.Message, json) + Environment.NewLine +
                    GetReadableFileError(ex);
                characters = null;
                return false;
            }
        }

        private string GetReadableFileError(Exception exception)
        {
            if (exception is UnauthorizedAccessException)
                return T("Access to the file was denied.");
            if (exception is IOException)
                return T("The file could not be read because it is in use or unavailable.");
            return exception.Message;
        }

        private bool AddCriticalIssue(List<string> issues, string issue)
        {
            const int maximumCriticalDiagnostics = ValidationResults.MaximumDiagnostics;
            if (issues.Count < maximumCriticalDiagnostics)
            {
                issues.Add(issue);
                return true;
            }
            if (issues.Count == maximumCriticalDiagnostics)
                issues.Add(T("Additional critical issues were omitted after 100."));
            return false;
        }

        private void ValidateJsonFile(string path, bool expectCharacterArray, ValidationResults results)
        {
            string label = Path.GetFullPath(path);
            int firstResultIndex = results.Count;
            if (!File.Exists(path))
            {
                results.Add("ERROR: " + label + " — " + T("File not found."));
                return;
            }

            string json = string.Empty;
            JsonSourceLocationIndex sourceLocations = null;
            try
            {
                json = File.ReadAllText(path);
                var syntaxScanner = new JsonSyntaxScanner(json);
                if (!syntaxScanner.IsValid())
                {
                    var syntaxLocation = JsonSourceLocation.FromOffset(json, syntaxScanner.ErrorPosition);
                    results.Add("ERROR: " + label + " (" + T("line") + " " + syntaxLocation.Line + ", " +
                        T("column") + " " + syntaxLocation.Column + ") — " + T("Invalid JSON syntax:") + " " + syntaxScanner.Error);
                    return;
                }
                sourceLocations = new JsonSourceLocationIndex(json, findDuplicateProperties: expectCharacterArray);
                if (expectCharacterArray)
                {
                    string duplicateError = sourceLocations.GetDuplicatePropertyError(T);
                    if (duplicateError != null)
                    {
                        results.Add("ERROR: " + label + " " + duplicateError);
                        return;
                    }
                }
                object root = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).DeserializeObject(json);
                if (expectCharacterArray)
                {
                    HashSet<string> knownRoutes = ReadRouteNames(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "routes.json"));
                    var characters = root as object[];
                    if (characters == null)
                    {
                        results.Add("ERROR: " + label + " — " + T("Expected a JSON array of characters."));
                        AddJsonSourceLocations(results, firstResultIndex, label, expectCharacterArray, sourceLocations);
                        return;
                    }

                    int errorsBefore = results.Count;
                    var seenNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < characters.Length; i++)
                    {
                        var character = characters[i] as Dictionary<string, object>;
                        string item = "[" + i + "]";
                        if (character == null)
                        {
                            results.Add("ERROR: " + label + " " + item + " — " + T("Expected a character object."));
                            if (results.HasReachedErrorLimit) break;
                            continue;
                        }

                        if (!TryGetJsonProperty(character, "Name", out object name) || name == null ||
                            (name is string text && string.IsNullOrWhiteSpace(text)))
                            results.Add("ERROR: " + label + " " + item + " — " + T("Name is missing or empty."));
                        else if (!(name is string))
                            results.Add("ERROR: " + label + " " + item + ".Name — " + T("Expected text."));
                        else if (seenNames.TryGetValue(((string)name).Trim(), out int firstIndex))
                            results.Add("ERROR: " + label + " " + item + ".Name — " + T("Duplicate character name") +
                                " '" + name + "' (" + T("first seen at") + " [" + firstIndex + "]).");
                        else
                            seenNames.Add(((string)name).Trim(), i);

                        foreach (string field in new[] { "HowToObtain", "OtherEvents", "OtherNotes", "Biography", "ImagePath", "DetailImagePath", "ThumbnailPath", "ImageBackground" })
                            ValidateOptionalText(character, field, label, item, results);
                        ValidateBoolean(character, "IsCompleted", label, item, results);
                        ValidateBoolean(character, "StartsRecruited", label, item, results);
                        ValidateBoolean(character, "StartsCompleted", label, item, results);
                        ValidateBoolean(character, "AllowManualCompletion", label, item, results);
                        ValidateAvailableRoutes(character, label, item, knownRoutes, results);
                        ValidateCgEntries(character, label, item, results);
                        ValidateSkillsArray(character, label, item, results);
                        ValidateRequirementArray(character, "CaptureRequirements", label, item, results);
                        ValidateRequirementArray(character, "Requirements", label, item, results);
                        ValidateStatisticsContentArray(character, label, item, results);
                        ValidateThumbnail(character, label, item, results);
                        ValidateImageReference(character, "ImagePath", label, item, path, results);
                        ValidateImageReference(character, "DetailImagePath", label, item, path, results);
                        ValidateImageReference(character, "ThumbnailPath", label, item, path, results);
                        if (results.HasReachedErrorLimit) break;
                    }

                    foreach (var issue in ChecklistIdValidation.Check(characters, T))
                    {
                        if (results.HasReachedErrorLimit) break;
                        results.Add("ERROR: " + label + " " + issue.Path + " — " + issue.Message);
                    }

                    string structuredUi = Path.Combine(Path.GetDirectoryName(path), "ui.json");
                    foreach (string issue in StructuredMetadataValidation.Check(json,
                        File.Exists(structuredUi) ? File.ReadAllText(structuredUi) : "{}"))
                        results.Add("ERROR: " + label + " " + issue);

                    results.Insert(errorsBefore, "CHECKED: " + label + " — " + characters.Length + " " + T("character records."));
                }
                else
                {
                    var duplicates = new JsonSourceLocationIndex(json, findDuplicateProperties: true);
                    string duplicateError = duplicates.GetDuplicatePropertyError(T);
                    if (duplicateError != null)
                        results.Add("ERROR: " + label + " " + duplicateError);
                    var settings = root as Dictionary<string, object>;
                    if (settings == null)
                    {
                        results.Add("ERROR: " + label + " — " + T("Expected a JSON object for UI settings."));
                        AddJsonSourceLocations(results, firstResultIndex, label, expectCharacterArray, sourceLocations);
                        return;
                    }
                    foreach (string issue in StructuredMetadataValidation.Check(null, File.ReadAllText(path)))
                        results.Add("ERROR: " + label + " " + issue);
                    ValidateUiTranslations(settings, "GameName", label, results, valuesAreNested: false);
                    ValidateUiTranslations(settings, "AffiliationFilterLabels", label, results, valuesAreNested: true);
                    ValidateUiTranslations(settings, "SectionLabels", label, results, valuesAreNested: true);
                    ValidateUiTranslations(settings, "CharacterFieldLabels", label, results, valuesAreNested: true);
                    if (TryGetJsonProperty(settings, "ShowSkillsOnCharacterCard", out object showSkills) && !(showSkills is bool))
                        results.Add("ERROR: " + label + " ShowSkillsOnCharacterCard — " + T("Expected true or false."));
                    if (TryGetJsonProperty(settings, "TooltipFontFamily", out object fontFamily) &&
                        (!(fontFamily is string family) || string.IsNullOrWhiteSpace(family)))
                        results.Add("ERROR: " + label + " TooltipFontFamily — " + T("Expected non-empty text."));
                    if (TryGetJsonProperty(settings, "InterfaceFontFamily", out object interfaceFont) &&
                        (!(interfaceFont is string interfaceFamily) || string.IsNullOrWhiteSpace(interfaceFamily)))
                        results.Add("ERROR: " + label + " InterfaceFontFamily — " + T("Expected non-empty text."));
                    if (TryGetJsonProperty(settings, "InterfaceFontPath", out object interfacePath))
                    {
                        string resolved = PrototypeFont.ResolveProfileFontPath(path, (interfacePath as string)?.Trim());
                        if (resolved == null)
                            results.Add("ERROR: " + label + " InterfaceFontPath — " + T("Expected a relative .ttf or .otf path inside the game folder."));
                        else
                            using (var profileFont = PrototypeFont.ProfileFont.TryOpen(resolved))
                                if (profileFont == null)
                                    results.Add("WARNING: " + label + " InterfaceFontPath — ACCT will use the fallback font. " + resolved);
                    }
                    if (TryGetJsonProperty(settings, "TooltipFontPath", out object fontPath))
                    {
                        string resolved = PrototypeFont.ResolveProfileFontPath(path, fontPath as string);
                        if (resolved == null)
                            results.Add("ERROR: " + label + " TooltipFontPath — " + T("Expected a relative .ttf or .otf path inside the game folder."));
                        else if (!File.Exists(resolved))
                            results.Add("WARNING: " + label + " TooltipFontPath — " + T("Font file not found. The tooltip will use the fallback font.") + " " + resolved);
                        else
                        {
                            using (var profileFont = PrototypeFont.ProfileFont.TryOpen(resolved))
                                if (profileFont == null)
                                    results.Add("WARNING: " + label + " TooltipFontPath — " +
                                        T("Font file cannot be read. The tooltip will use the fallback font.") + " " + resolved);
                        }
                    }
                    ValidateAlternateNameIconPath(settings, label, results);
                    ValidateSkillMetadataFields(settings, label, results);
                    ValidateGalleryMarkers(settings, "GalleryMarkers", label, results);
                    ValidateGalleryMarkers(settings, "OverlayMarkers", label, results);
                    results.Insert(results.Count, "CHECKED: " + label + " — " + T("UI settings structure checked."));
                }
            }
            catch (Exception ex)
            {
                string location = GetJsonErrorLocation(ex.Message, json);
                results.Add("ERROR: " + label + location + " — " + GetReadableFileError(ex));
            }
            AddJsonSourceLocations(results, firstResultIndex, label, expectCharacterArray, sourceLocations);
        }

        private string ReadDuplicateRouteKey(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var locations = new JsonSourceLocationIndex(File.ReadAllText(path), findDuplicateProperties: true);
                return locations.GetDuplicatePropertyError(T);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private HashSet<string> ReadRouteNames(string path)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path)) return names;
            try
            {
                string json = File.ReadAllText(path);
                var locations = new JsonSourceLocationIndex(json, findDuplicateProperties: true);
                if (locations.GetDuplicatePropertyError(T) != null) return names;
                var root = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).DeserializeObject(json) as Dictionary<string, object>;
                if (root != null && root.TryGetValue("Routes", out object value) && value is System.Collections.IEnumerable routes)
                    foreach (object route in routes)
                        if (route is string name && !string.IsNullOrWhiteSpace(name)) names.Add(name.Trim());
            }
            catch { }
            return names;
        }

        private void ValidateAvailableRoutes(Dictionary<string, object> character, string file, string item,
            HashSet<string> knownRoutes, ValidationResults results)
        {
            if (!character.TryGetValue("AvailableRoutes", out object value)) return;
            var routes = value as object[];
            if (routes == null)
            {
                results.Add("ERROR: " + file + " " + item + ".AvailableRoutes — " + T("must be a JSON array of route names."));
                return;
            }
            for (int i = 0; i < routes.Length && !results.HasReachedErrorLimit; i++)
            {
                if (!(routes[i] is string route) || string.IsNullOrWhiteSpace(route))
                    results.Add("ERROR: " + file + " " + item + ".AvailableRoutes[" + i + "] — " + T("Expected a non-empty route name."));
                else if (knownRoutes.Count > 0 && !knownRoutes.Contains(route))
                    results.Add("ERROR: " + file + " " + item + ".AvailableRoutes[" + i + "] — " + T("Route is not defined in routes.json:") + " " + route);
            }
        }

        private void ValidateRoutesFile(string path, ValidationResults results)
        {
            string label = Path.GetFullPath(path);
            int firstResultIndex = results.Count;
            string json = string.Empty;
            JsonSourceLocationIndex sourceLocations = null;
            try
            {
                json = File.ReadAllText(path);
                var scanner = new JsonSyntaxScanner(json);
                if (!scanner.IsValid())
                {
                    var location = JsonSourceLocation.FromOffset(json, scanner.ErrorPosition);
                    results.Add("ERROR: " + label + " (" + T("line") + " " + location.Line + ", " + T("column") + " " + location.Column + ") — " + T("Invalid JSON syntax:") + " " + scanner.Error);
                    return;
                }
                sourceLocations = new JsonSourceLocationIndex(json, findDuplicateProperties: true);
                string duplicateError = sourceLocations.GetDuplicatePropertyError(T);
                if (duplicateError != null)
                {
                    results.Add("ERROR: " + label + " " + duplicateError);
                    return;
                }
                var root = (new JavaScriptSerializer { MaxJsonLength = int.MaxValue }).DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    results.Add("ERROR: " + label + " — " + T("Expected a JSON object for route settings."));
                    return;
                }
                var routes = root.TryGetValue("Routes", out object value) ? value as System.Collections.IEnumerable : null;
                if (routes == null)
                    results.Add("ERROR: " + label + " Routes — " + T("must be a JSON array of route names."));
                else
                {
                    List<object> routeList = routes.Cast<object>().ToList();
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < routeList.Count && !results.HasReachedErrorLimit; i++)
                    {
                        if (!(routeList[i] is string name) || string.IsNullOrWhiteSpace(name))
                            results.Add("ERROR: " + label + " Routes[" + i + "] — " + T("Expected a non-empty route name."));
                        else if (!seen.Add(name.Trim()))
                            results.Add("ERROR: " + label + " Routes[" + i + "] — " + T("Duplicate route name:") + " " + name);
                    }
                    results.Insert(firstResultIndex, "CHECKED: " + label + " — " + routeList.Count + " " + T("route names."));
                }
            }
            catch (Exception ex)
            {
                results.Add("ERROR: " + label + " — " + GetReadableFileError(ex));
            }
            AddJsonSourceLocations(results, firstResultIndex, label, isCharacterArray: false, sourceLocations: sourceLocations);
        }

        private void AddJsonSourceLocations(ValidationResults results, int startIndex, string filePath,
            bool isCharacterArray, JsonSourceLocationIndex sourceLocations)
        {
            if (sourceLocations == null) return;
            for (int i = startIndex; i < results.Count; i++)
            {
                string result = results[i];
                if (!(result.StartsWith("ERROR: " + filePath, StringComparison.Ordinal) ||
                    result.StartsWith("WARNING: " + filePath, StringComparison.Ordinal))) continue;

                int contentStart = result.IndexOf(filePath, StringComparison.Ordinal) + filePath.Length;
                if (contentStart >= result.Length || result[contentStart] != ' ') continue;
                contentStart++;
                int separator = result.IndexOf(" — ", contentStart, StringComparison.Ordinal);
                string displayedPath = separator < 0 ? string.Empty : result.Substring(contentStart, separator - contentStart).Trim();
                string jsonPath;
                if (displayedPath.Length == 0)
                    jsonPath = "$";
                else if (isCharacterArray)
                    jsonPath = "$" + displayedPath;
                else
                    jsonPath = "$." + displayedPath;

                if (sourceLocations.TryGet(jsonPath, out JsonSourceLocation location))
                {
                    string locationText = " (" + T("line") + " " + location.Line + ", " + T("column") + " " + location.Column + ")";
                    if (separator >= 0)
                        result = result.Insert(separator, locationText);
                    else
                        result += locationText;

                    var firstOccurrence = System.Text.RegularExpressions.Regex.Match(result,
                        @"first seen at \[(\d+)\]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (firstOccurrence.Success && int.TryParse(firstOccurrence.Groups[1].Value, out int firstIndex) &&
                        sourceLocations.TryGet("$[" + firstIndex + "].Name", out JsonSourceLocation firstLocation))
                        result += " (" + T("first occurrence line") + " " + firstLocation.Line + ")";

                    results[i] = result;
                }
            }
        }

        private string GetJsonErrorLocation(string message, string json)
        {
            message = message ?? string.Empty;
            var lineMatch = System.Text.RegularExpressions.Regex.Match(message,
                @"line\s+(\d+)[, ]+position\s+(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (lineMatch.Success)
                return " (" + T("line") + " " + lineMatch.Groups[1].Value + ", " + T("column") + " " + lineMatch.Groups[2].Value + ")";

            var positionMatch = System.Text.RegularExpressions.Regex.Match(message,
                @"(?:at\s+)?(?:character|position|index)\s+(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!positionMatch.Success || string.IsNullOrEmpty(json) ||
                !int.TryParse(positionMatch.Groups[1].Value, out int position)) return string.Empty;

            position = Math.Max(0, Math.Min(position, json.Length));
            int line = 1, column = 1;
            for (int i = 0; i < position; i++)
            {
                if (json[i] == '\n') { line++; column = 1; }
                else column++;
            }
            return " (" + T("line") + " " + line + ", " + T("column") + " " + column + ")";
        }

        private static bool TryGetJsonProperty(Dictionary<string, object> properties, string propertyName, out object value)
        {
            foreach (var property in properties)
            {
                if (string.Equals(property.Key, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
            value = null;
            return false;
        }

        private void ValidateOptionalText(Dictionary<string, object> character, string field,
            string fileName, string item, ValidationResults results)
        {
            if (TryGetJsonProperty(character, field, out object value) && value != null && !(value is string))
                results.Add("ERROR: " + fileName + " " + item + "." + field + " — " + T("Expected text."));
        }

        private void ValidateBoolean(Dictionary<string, object> character, string field,
            string fileName, string item, ValidationResults results)
        {
            if (TryGetJsonProperty(character, field, out object value) && value != null && !(value is bool))
                results.Add("ERROR: " + fileName + " " + item + "." + field + " — " + T("Expected true or false."));
        }

        private void ValidateSkillsArray(Dictionary<string, object> character,
            string fileName, string item, ValidationResults results)
        {
            if (!TryGetJsonProperty(character, "Skills", out object value) || value == null) return;
            var entries = value as object[];
            if (entries == null)
            {
                results.Add("ERROR: " + fileName + " " + item + ".Skills — " + T("must be a JSON array."));
                return;
            }
            for (int i = 0; i < entries.Length && !results.HasReachedErrorLimit; i++)
            {
                string location = item + ".Skills[" + i + "]";
                var skill = entries[i] as Dictionary<string, object>;
                if (skill == null)
                {
                    results.Add("ERROR: " + fileName + " " + location + " — " + T("Expected a skill object."));
                    continue;
                }
                if (!TryGetJsonProperty(skill, "Name", out object name) || !(name is string) || string.IsNullOrWhiteSpace((string)name))
                    results.Add("ERROR: " + fileName + " " + location + ".Name — " + T("Skill name is missing or empty."));
                if (TryGetJsonProperty(skill, "Description", out object description) && description != null && !(description is string))
                    results.Add("ERROR: " + fileName + " " + location + ".Description — " + T("Expected text."));
                if (TryGetJsonProperty(skill, "Metadata", out object metadataValue) && metadataValue != null && !(metadataValue is Dictionary<string, object>))
                    results.Add("ERROR: " + fileName + " " + location + ".Metadata — " + T("must be a JSON object."));
            }
        }

        private void ValidateRequirementArray(Dictionary<string, object> character, string field,
            string fileName, string item, ValidationResults results)
        {
            if (!TryGetJsonProperty(character, field, out object value) || value == null) return;
            var entries = value as object[];
            if (entries == null)
            {
                results.Add("ERROR: " + fileName + " " + item + "." + field + " — " + T("must be a JSON array."));
                return;
            }
            for (int i = 0; i < entries.Length && !results.HasReachedErrorLimit; i++)
            {
                string location = item + "." + field + "[" + i + "]";
                var requirement = entries[i] as Dictionary<string, object>;
                if (requirement == null)
                {
                    results.Add("ERROR: " + fileName + " " + location + " — " + T("Expected a requirement object."));
                    continue;
                }
                if (!TryGetJsonProperty(requirement, "Description", out object description) ||
                    !(description is string) || string.IsNullOrWhiteSpace((string)description))
                    results.Add("ERROR: " + fileName + " " + location + ".Description — " + T("Description is missing or empty."));
                foreach (string flag in new[] { "IsDone", "IsNote", "IsAlternative" })
                    ValidateBoolean(requirement, flag, fileName, location, results);
                if (TryGetJsonProperty(requirement, "AlternativeScope", out object scope) && !Equals(scope, "previousStep") && !Equals(scope, "wholeSection"))
                    results.Add("ERROR: " + fileName + " " + location + ".AlternativeScope — expected previousStep or wholeSection.");
                if (IsOrphanAlternative(requirement, entries.Take(i)))
                    results.Add("ERROR: " + fileName + " " + location + ".AlternativeScope — An alternative to the preceding step needs an earlier checklist step in this section.");
                if (TryGetJsonProperty(requirement, "SubNotes", out object subNoteValue) && subNoteValue != null)
                {
                    var subNotes = subNoteValue as object[];
                    if (subNotes == null) results.Add("ERROR: " + fileName + " " + location + ".SubNotes — " + T("must be a JSON array."));
                    else for (int n = 0; n < subNotes.Length && !results.HasReachedErrorLimit; n++)
                        if (!(subNotes[n] is string)) results.Add("ERROR: " + fileName + " " + location + ".SubNotes[" + n + "] — " + T("Expected text."));
                }
            }
        }

        private void ValidateStatisticsContentArray(Dictionary<string, object> character,
            string fileName, string item, ValidationResults results)
        {
            if (!TryGetJsonProperty(character, "StatisticsContent", out object value) || value == null) return;
            var blocks = value as object[];
            if (blocks == null)
            {
                results.Add("ERROR: " + fileName + " " + item + ".StatisticsContent — " + T("must be a JSON array."));
                return;
            }

            for (int i = 0; i < blocks.Length && !results.HasReachedErrorLimit; i++)
            {
                string location = item + ".StatisticsContent[" + i + "]";
                var block = blocks[i] as Dictionary<string, object>;
                if (block == null)
                {
                    results.Add("ERROR: " + fileName + " " + location + " — Statistics content block must be an object.");
                    continue;
                }

                if (!TryGetJsonProperty(block, "Type", out object typeValue) || !(typeValue is string))
                {
                    results.Add("ERROR: " + fileName + " " + location + ".Type — Expected text ('text' or 'table').");
                    continue;
                }

                string type = ((string)typeValue).Trim();
                if (!string.Equals(type, "text", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(type, "table", StringComparison.OrdinalIgnoreCase))
                {
                    results.Add("ERROR: " + fileName + " " + location + ".Type — Expected 'text' or 'table'.");
                    continue;
                }
                ValidateOptionalText(block, "Title", fileName, location, results);

                if (string.Equals(type, "text", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryGetJsonProperty(block, "Text", out object textValue) ||
                        !(textValue is string) || string.IsNullOrWhiteSpace((string)textValue))
                        results.Add("ERROR: " + fileName + " " + location + ".Text — Expected non-empty text.");
                    continue;
                }

                ValidateBoolean(block, "ShadeFirstColumn", fileName, location, results);
                var columns = TryGetJsonProperty(block, "Columns", out object columnValue) ? columnValue as object[] : null;
                if (columns == null || columns.Length == 0)
                {
                    results.Add("ERROR: " + fileName + " " + location + ".Columns — Expected a non-empty array of column headings.");
                    continue;
                }
                bool validColumns = true;
                for (int column = 0; column < columns.Length; column++)
                {
                    if (columns[column] is string && !string.IsNullOrWhiteSpace((string)columns[column])) continue;
                    results.Add("ERROR: " + fileName + " " + location + ".Columns[" + column + "] — Expected non-empty text.");
                    validColumns = false;
                }

                var rows = TryGetJsonProperty(block, "Rows", out object rowValue) ? rowValue as object[] : null;
                if (rows == null || rows.Length == 0)
                {
                    results.Add("ERROR: " + fileName + " " + location + ".Rows — Expected a non-empty array of table rows.");
                    continue;
                }
                for (int row = 0; row < rows.Length && !results.HasReachedErrorLimit; row++)
                {
                    var cells = rows[row] as object[];
                    if (cells == null)
                    {
                        results.Add("ERROR: " + fileName + " " + location + ".Rows[" + row + "] — Expected an array of text cells.");
                        continue;
                    }
                    if (validColumns && cells.Length != columns.Length)
                        results.Add("ERROR: " + fileName + " " + location + ".Rows[" + row + "] — Cell count must match the number of columns.");
                    for (int column = 0; column < cells.Length && !results.HasReachedErrorLimit; column++)
                        if (!(cells[column] is string))
                            results.Add("ERROR: " + fileName + " " + location + ".Rows[" + row + "][" + column + "] — Expected text.");
                }
            }
        }

        private void ValidateThumbnail(Dictionary<string, object> character,
            string fileName, string item, ValidationResults results)
        {
            if (!TryGetJsonProperty(character, "Thumbnail", out object value) || value == null) return;
            var settings = value as Dictionary<string, object>;
            if (settings == null)
            {
                results.Add("ERROR: " + fileName + " " + item + ".Thumbnail — " + T("Expected a thumbnail settings object."));
                return;
            }
            foreach (string propertyName in new[] { "CropOffsetX", "CropOffsetY", "CropSize" })
                if (TryGetJsonProperty(settings, propertyName, out object number) && number != null && !IsInteger(number))
                    results.Add("ERROR: " + fileName + " " + item + ".Thumbnail." + propertyName + " — " + T("Expected a whole number."));
        }

        private static bool IsInteger(object value)
        {
            switch (Type.GetTypeCode(value.GetType()))
            {
                case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16:
                case TypeCode.Int32: case TypeCode.UInt32: case TypeCode.Int64: case TypeCode.UInt64:
                    return true;
                case TypeCode.Decimal:
                    return decimal.Truncate((decimal)value) == (decimal)value;
                case TypeCode.Double:
                    return Math.Truncate((double)value) == (double)value;
                default:
                    return false;
            }
        }

        private void ValidateImageReference(Dictionary<string, object> character, string field,
            string fileName, string item, string databasePath, ValidationResults results)
        {
            if (!TryGetJsonProperty(character, field, out object rawPath) || !(rawPath is string imagePath) ||
                string.IsNullOrWhiteSpace(imagePath)) return;
            TryGetJsonProperty(character, "Name", out object name);
            bool checkImplicitThumbnail = field == "ImagePath" &&
                (!TryGetJsonProperty(character, "ThumbnailPath", out object thumbnail) || thumbnail == null ||
                    thumbnail is string path && string.IsNullOrWhiteSpace(path));
            ValidateImagePath(imagePath, databasePath, fileName + " " + item + "." + field, results, name as string, checkImplicitThumbnail);
        }

        private static List<CharacterRequirement> NormalizeCgEntries(List<object> entries, JavaScriptSerializer serializer)
        {
            return (entries ?? new List<object>()).Select(entry =>
            {
                if (entry is string text) return new CharacterRequirement(text);
                var record = entry as Dictionary<string, object>;
                return record == null ? null : serializer.Deserialize<CharacterRequirement>(serializer.Serialize(record));
            }).Where(requirement => requirement != null && !string.IsNullOrWhiteSpace(requirement.Description)).ToList();
        }


        private static bool IsOrphanAlternative(Dictionary<string, object> entry, IEnumerable<object> preceding)
        {
            entry.TryGetValue("AlternativeScope", out object scope);
            bool previous = Equals(scope, "previousStep");
            if (scope == null && entry.TryGetValue("IsNote", out object note) && Equals(note, true) &&
                entry.TryGetValue("Description", out object description) && description is string text)
                previous = text.StartsWith("Alternative to the preceding step: ", StringComparison.Ordinal);
            if (!previous) return false;
            return !preceding.Any(value =>
            {
                if (value is string) return true;
                var step = value as Dictionary<string, object>;
                if (step == null || step.ContainsKey("AlternativeScope")) return false;
                if (step.TryGetValue("IsNote", out object isNote) && Equals(isNote, true)) return false;
                if (step.TryGetValue("IsAlternative", out object alternative) && Equals(alternative, true)) return false;
                return step.TryGetValue("Description", out object label) && label is string name &&
                    !string.IsNullOrWhiteSpace(name) && !string.Equals(name.Trim(), "none", StringComparison.OrdinalIgnoreCase);
            });
        }

        private void ValidateCgEntries(Dictionary<string, object> character, string fileName, string item, ValidationResults results)
        {
            if (!TryGetJsonProperty(character, "CGList", out object value) || value == null) return;
            var entries = value as object[];
            if (entries == null)
            {
                results.Add("ERROR: " + fileName + " " + item + ".CGList — " + T("must be a JSON array."));
                return;
            }
            for (int i = 0; i < entries.Length && !results.HasReachedErrorLimit; i++)
            {
                string location = item + ".CGList[" + i + "]";
                if (entries[i] is string) continue;
                var entry = entries[i] as Dictionary<string, object>;
                if (entry == null)
                {
                    results.Add("ERROR: " + fileName + " " + location + " — " + T("Expected text or a CG entry object."));
                    continue;
                }
                if (!TryGetJsonProperty(entry, "Description", out object description) || !(description is string) || string.IsNullOrWhiteSpace((string)description))
                    results.Add("ERROR: " + fileName + " " + location + ".Description — " + T("Description is missing or empty."));
                foreach (string flag in new[] { "IsDone", "IsNote", "IsAlternative" }) ValidateBoolean(entry, flag, fileName, location, results);
                if (TryGetJsonProperty(entry, "AlternativeScope", out object scope) && !Equals(scope, "previousStep") && !Equals(scope, "wholeSection"))
                    results.Add("ERROR: " + fileName + " " + location + ".AlternativeScope — expected previousStep or wholeSection.");
                if (IsOrphanAlternative(entry, entries.Take(i)))
                    results.Add("ERROR: " + fileName + " " + location + ".AlternativeScope — An alternative to the preceding step needs an earlier checklist step in this section.");
                if (TryGetJsonProperty(entry, "SubNotes", out object subNoteValue) && subNoteValue != null)
                {
                    var subNotes = subNoteValue as object[];
                    if (subNotes == null) results.Add("ERROR: " + fileName + " " + location + ".SubNotes — " + T("must be a JSON array."));
                    else for (int n = 0; n < subNotes.Length && !results.HasReachedErrorLimit; n++)
                        if (!(subNotes[n] is string)) results.Add("ERROR: " + fileName + " " + location + ".SubNotes[" + n + "] — " + T("Expected text."));
                }
            }
        }

        private void ValidateUiTranslations(Dictionary<string, object> settings, string field,
            string fileName, ValidationResults results, bool valuesAreNested)
        {
            if (!TryGetJsonProperty(settings, field, out object value) || value == null)
                return;

            var translations = value as Dictionary<string, object>;
            if (translations == null)
            {
                results.Add("ERROR: " + fileName + " " + field + " — " + T("must be a JSON object."));
                return;
            }

            if (!valuesAreNested)
            {
                ValidateUiLanguageMap(translations, new HashSet<string>(StringComparer.OrdinalIgnoreCase), fileName + " " + field, results);
                return;
            }

            var languagesByLabel = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in translations)
            {
                if (results.HasReachedErrorLimit) break;
                var localizedValues = entry.Value as Dictionary<string, object>;
                if (localizedValues == null)
                {
                    results.Add("ERROR: " + fileName + " " + field + "." + entry.Key + " — " +
                        T("Expected a language-to-text object."));
                    continue;
                }

                string key = entry.Key.Trim();
                if (!languagesByLabel.TryGetValue(key, out HashSet<string> languages))
                {
                    languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    languagesByLabel.Add(key, languages);
                }
                ValidateUiLanguageMap(localizedValues, languages, fileName + " " + field + "." + entry.Key, results);
            }
        }

        private void ValidateUiLanguageMap(Dictionary<string, object> translations, HashSet<string> languages,
            string location, ValidationResults results)
        {
            foreach (var entry in translations)
            {
                if (results.HasReachedErrorLimit) break;
                string field = location + "." + entry.Key;
                if (!languages.Add(entry.Key.Trim()))
                    results.Add("ERROR: " + field + " — " + T("Duplicate translation for this language."));
                if (!(entry.Value is string))
                    results.Add("ERROR: " + field + " — " + T("Expected text."));
            }
        }

        private void ValidateGalleryMarkers(Dictionary<string, object> settings, string property, string fileName, ValidationResults results)
        {
            if (!TryGetJsonProperty(settings, property, out object value)) return;
            var markers = value as Dictionary<string, object>;
            if (markers == null)
            {
                results.Add("ERROR: " + fileName + " " + property + " — Expected a JSON object.");
                return;
            }
            var supported = new HashSet<string>(new[] { "Recruitment", "CharacterClear", "CG", "Complete" }, StringComparer.OrdinalIgnoreCase);
            var imageFields = property == "GalleryMarkers" ? new[] { "ImagePath", "DarkImagePath" } : new[] { "ImagePath" };
            foreach (var pair in markers)
            {
                string location = fileName + " " + property + "." + pair.Key;
                if (!supported.Contains(pair.Key))
                    results.Add("WARNING: " + location + " — Unknown gallery marker category; this setting is ignored.");
                var marker = pair.Value as Dictionary<string, object>;
                if (marker == null) { results.Add("ERROR: " + location + " — Expected a JSON object."); continue; }
                foreach (var field in marker.Keys)
                    if (!string.Equals(field, "Text", StringComparison.OrdinalIgnoreCase) && !imageFields.Contains(field, StringComparer.OrdinalIgnoreCase))
                        results.Add("WARNING: " + location + "." + field + " — Unknown gallery marker property; this setting is ignored.");
                if (TryGetJsonProperty(marker, "Text", out object text))
                {
                    if (!(text is string)) results.Add("ERROR: " + location + ".Text — Expected text.");
                    else if (((string)text).Trim().Length > 2) results.Add("ERROR: " + location + ".Text — " + T("Use at most 2 characters."));
                }
                if (imageFields.Any(field => TryGetJsonProperty(marker, field, out object image) &&
                    image is string path && !string.IsNullOrWhiteSpace(path)) && string.IsNullOrWhiteSpace(text as string))
                    results.Add("WARNING: " + location + " — " + T("Add an acronym of up to 2 characters for this badge image."));
                foreach (string field in imageFields)
                {
                    if (!TryGetJsonProperty(marker, field, out object imagePath)) continue;
                    string imageLocation = location + "." + field;
                    if (!(imagePath is string path)) { results.Add("ERROR: " + imageLocation + " — Expected text."); continue; }
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    string fallback = field == "DarkImagePath" ? "The default badge will be used instead. " : "Text will be used instead. ";
                    try
                    {
                        string fullPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(fileName)), path));
                        if (!File.Exists(fullPath))
                            results.Add("WARNING: " + imageLocation + " — Image file not found (this may be intentional). " + fallback + fullPath);
                        else
                        {
                            try { using (var image = Image.FromFile(fullPath)) { } }
                            catch { results.Add("WARNING: " + imageLocation + " — Image cannot be read or has an unsupported format. " + fallback + fullPath); }
                        }
                    }
                    catch { results.Add("ERROR: " + imageLocation + " — " + T("Invalid image path.")); }
                }
            }
        }

        private void ValidateSkillMetadataFields(Dictionary<string, object> settings, string fileName, ValidationResults results)
        {
            if (!TryGetJsonProperty(settings, "SkillMetadataFields", out object value) || value == null) return;
            var fields = value as System.Collections.IEnumerable;
            if (fields == null || value is string || value is Dictionary<string, object>)
            {
                results.Add("ERROR: " + fileName + " SkillMetadataFields — " + T("must be a JSON array."));
                return;
            }

            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int index = 0;
            foreach (object entry in fields)
            {
                var field = entry as Dictionary<string, object>;
                string location = "SkillMetadataFields[" + index + "]";
                if (field == null)
                {
                    results.Add("ERROR: " + fileName + " " + location + " — " + T("Expected an object."));
                    index++;
                    continue;
                }
                string key = field.TryGetValue("Key", out object keyValue) ? keyValue as string : null;
                string label = field.TryGetValue("Label", out object labelValue) ? labelValue as string : null;
                string type = field.TryGetValue("Type", out object typeValue) ? typeValue as string : null;
                if (string.IsNullOrWhiteSpace(key)) results.Add("ERROR: " + fileName + " " + location + ".Key — " + T("Expected nonempty text."));
                else if (!keys.Add(key)) results.Add("ERROR: " + fileName + " " + location + ".Key — " + T("Duplicate skill metadata key."));
                if (string.IsNullOrWhiteSpace(label)) results.Add("ERROR: " + fileName + " " + location + ".Label — " + T("Expected nonempty text."));
                if (!string.Equals(type, "Text", StringComparison.OrdinalIgnoreCase) && !string.Equals(type, "Boolean", StringComparison.OrdinalIgnoreCase))
                    results.Add("ERROR: " + fileName + " " + location + ".Type — " + T("Expected Text or Boolean."));
                if (field.TryGetValue("Icon", out object icon) &&
                    (!(icon is string iconName) || !new[] { "info", "none", "lock", "star", "warning", "dungeon" }.Contains(iconName)))
                    results.Add("ERROR: " + fileName + " " + location + ".Icon — expected info, none, lock, star, warning or dungeon.");
                foreach (string textField in new[] { "TrueTooltipText", "FalseTooltipText" })
                    if (field.TryGetValue(textField, out object textValue) && textValue != null && !(textValue is string))
                        results.Add("ERROR: " + fileName + " " + location + "." + textField + " — " + T("Expected text."));
                if (field.TryGetValue("ShowInTooltip", out object showValue) && showValue != null && !(showValue is bool))
                    results.Add("ERROR: " + fileName + " " + location + ".ShowInTooltip — " + T("Expected true or false."));
                if (field.TryGetValue("ShowTrueValue", out object showTrueValue) && showTrueValue != null && !(showTrueValue is bool))
                    results.Add("ERROR: " + fileName + " " + location + ".ShowTrueValue — " + T("Expected true or false."));
                index++;
                if (results.HasReachedErrorLimit) break;
            }
        }

        private void ValidateAlternateNameIconPath(Dictionary<string, object> settings, string fileName, ValidationResults results)
        {
            if (!TryGetJsonProperty(settings, "AlternateNameIconPath", out object value) || value == null) return;
            if (!(value is string iconPath))
            {
                results.Add("ERROR: " + fileName + " AlternateNameIconPath — " + T("Expected text."));
                return;
            }
            if (string.IsNullOrWhiteSpace(iconPath)) return;
            ValidateImagePath(iconPath, fileName, fileName + " AlternateNameIconPath", results);
        }

        private void ValidateImagePath(string imagePath, string profilePath, string location, ValidationResults results,
            string characterName = null, bool checkImplicitThumbnail = false)
        {
            try
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(profilePath));
                string fullPath = Path.GetFullPath(Path.Combine(directory, imagePath));
                // Still check path syntax after omitting warnings. Invalid paths are errors.
                if (results.SkipAssetWarnings) return;
                ProfileImageStatus status = ProfileImageFile.Read(fullPath);
                if (status == ProfileImageStatus.Missing)
                    results.Add("WARNING: " + location + " — " + T("Image file not found (this may be intentional).") + " " + fullPath);
                else if (status == ProfileImageStatus.Unreadable)
                    results.Add("WARNING: " + location + " — " + T("Image file cannot be read or has an unsupported format.") + " " + fullPath);

                if (checkImplicitThumbnail)
                {
                    string thumbnailPath = Path.Combine(directory, "thumbnails", Path.GetFileName(fullPath));
                    if (ProfileImageFile.Read(thumbnailPath) == ProfileImageStatus.Unreadable)
                        results.Add("WARNING: " + location + " — " + T("Image file cannot be read or has an unsupported format.") + " " + thumbnailPath);
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                string character = string.IsNullOrWhiteSpace(characterName) ? "" : " (" + characterName + ")";
                results.Add("ERROR: " + location + " — " + T("Invalid image path.") + character);
            }
        }

        private string FormatJsonLocation(JsonSourceLocationIndex locations, string path)
        {
            if (locations != null && locations.TryGet(path, out JsonSourceLocation location))
                return " (" + T("line") + " " + location.Line + ", " + T("column") + " " + location.Column + ")";
            return string.Empty;
        }
    }
}
