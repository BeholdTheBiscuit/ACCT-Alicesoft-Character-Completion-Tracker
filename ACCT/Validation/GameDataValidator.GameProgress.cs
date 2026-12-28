using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    internal sealed partial class GameDataValidator
    {
        private void ValidateGameProgressFile(string path, string databasePath, ValidationResults results)
        {
            try
            {
                string json = File.ReadAllText(path);
                var scanner = new JsonSyntaxScanner(json);
                if (!scanner.IsValid())
                {
                    var location = JsonSourceLocation.FromOffset(json, scanner.ErrorPosition);
                    results.Add("ERROR: " + path + " (" + T("line") + " " + location.Line + ", " +
                        T("column") + " " + location.Column + ") — " + T("Invalid JSON syntax:") + " " + scanner.Error);
                    return;
                }
                var source = new JsonSourceLocationIndex(json, findDuplicateProperties: true);
                string duplicate = source.GetDuplicatePropertyError(T);
                if (duplicate != null)
                {
                    results.Add("ERROR: " + path + " " + duplicate);
                    return;
                }
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                if (ReportGameProgressTypeErrors(serializer.DeserializeObject(json), path, source, results)) return;

                var definition = GameProgressForm.ValidateDefinition(json, path);
                ValidateGameProgressProfileLinks(definition, path, databasePath, source, results);
                results.Add("CHECKED: " + path);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is ArgumentException ||
                ex is InvalidOperationException || ex is UnauthorizedAccessException || ex is FormatException || ex is OverflowException)
            {
                results.Add("ERROR: " + path + " — " + ex.Message);
            }
        }

        private bool ReportGameProgressTypeErrors(object root, string path, JsonSourceLocationIndex locations, ValidationResults results)
        {
            bool invalid = false;
            var modeledFields = new Dictionary<Type, Dictionary<string, Type>>();
            CheckValue(root, typeof(GameProgressDefinition), "$");
            return invalid;

            void Report(string key, string expected)
            {
                invalid = true;
                results.Add("ERROR: " + path + " " + key + FormatJsonLocation(locations, key) + " — " + T(expected));
            }

            void CheckValue(object value, Type expected, string key)
            {
                if (results.HasReachedErrorLimit) return;
                Type nullable = Nullable.GetUnderlyingType(expected);
                if (value == null && (nullable != null || !expected.IsValueType) && key != "$") return;
                expected = nullable ?? expected;
                if (expected == typeof(string))
                {
                    if (!(value is string)) Report(key, "Expected text.");
                    return;
                }
                if (expected == typeof(bool))
                {
                    if (!(value is bool)) Report(key, "Expected true or false.");
                    return;
                }
                if (expected == typeof(int))
                {
                    if (!(value is int) && !(value is decimal number && number >= int.MinValue &&
                        number <= int.MaxValue && number == Math.Truncate(number)))
                        Report(key, "Expected a whole number.");
                    return;
                }

                Type generic = expected.IsGenericType ? expected.GetGenericTypeDefinition() : null;
                if (expected.IsArray || generic == typeof(List<>))
                {
                    if (!(value is object[] array))
                    {
                        Report(key, "Expected a JSON array.");
                        return;
                    }
                    Type element = expected.IsArray ? expected.GetElementType() : expected.GetGenericArguments()[0];
                    for (int i = 0; i < array.Length && !results.HasReachedErrorLimit; i++)
                        CheckValue(array[i], element, key + "[" + i + "]");
                    return;
                }
                if (!(value is Dictionary<string, object> fields))
                {
                    Report(key, "Expected an object.");
                    return;
                }
                if (generic == typeof(Dictionary<,>))
                {
                    Type element = expected.GetGenericArguments()[1];
                    foreach (var field in fields)
                        CheckValue(field.Value, element, key + "." + field.Key);
                    return;
                }

                if (!modeledFields.TryGetValue(expected, out var properties))
                {
                    properties = expected.GetProperties().Where(property => property.CanWrite)
                        .ToDictionary(property => property.Name, property => property.PropertyType, StringComparer.OrdinalIgnoreCase);
                    modeledFields.Add(expected, properties);
                }
                foreach (var field in fields)
                    if (properties.TryGetValue(field.Key, out Type type))
                        CheckValue(field.Value, type, key + "." + field.Key);
            }
        }

        private void ValidateGameProgressProfileLinks(GameProgressDefinition definition, string path, string databasePath,
            JsonSourceLocationIndex locations, ValidationResults results)
        {
            var objectives = definition.Tabs.SelectMany((tab, tabIndex) =>
                tab.Sections.SelectMany((section, sectionIndex) => section.Objectives.Select((objective, objectiveIndex) =>
                    (Objective: objective, Key: $"$.Tabs[{tabIndex}].Sections[{sectionIndex}].Objectives[{objectiveIndex}]"))))
                .ToList();
            if (!objectives.Any(item => GameProgressLayout.ProfileRewardLinks(item.Objective).Any()) ||
                !TryReadCharacterDatabase(databasePath, out var roster, out _)) return;

            var profiles = roster.ToDictionary(character => character.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var item in objectives)
            {
                foreach (var link in GameProgressLayout.ProfileRewardLinks(item.Objective))
                {
                    if (results.HasReachedErrorLimit) return;
                    profiles.TryGetValue(link.Character, out var profile);
                    string issue = GameProgressProfileLinkError(profile, link);
                    if (issue != null)
                        results.Add("ERROR: " + path + " " + item.Key + FormatJsonLocation(locations, item.Key) +
                            " — " + item.Objective.Title + ": " + issue);
                }
            }
        }

        private string GameProgressProfileLinkError(Character profile, ProfileRecruitmentLink link)
        {
            if (profile == null)
                return string.Format(T("The linked character \"{0}\" was not found."), link.Character);
            bool recruitment = link.ProfileCg == null && link.ProfileClear == null;
            if (recruitment && profile.StartsRecruited)
                return string.Format(T("Cannot link to recruitment for \"{0}\" because this character starts recruited."), link.Character);

            string description = link.ProfileCg ?? link.ProfileClear ?? link.CaptureStep;
            string checklist = link.ProfileCg != null ? T("CG") : link.ProfileClear != null ? T("Character Clear") : T("Recruitment");
            var entries = link.ProfileCg != null ? profile.CGRequirements :
                link.ProfileClear != null ? profile.Requirements : profile.CaptureRequirements;
            var matches = (entries ?? Enumerable.Empty<CharacterRequirement>())
                .Where(step => step != null && step.IsCheckable && (description == null || step.Description == description))
                .Take(2).ToArray();
            if (description == null)
                return matches.Length > 0 ? null : string.Format(T("No checkable recruitment steps were found on \"{0}\"."), link.Character);
            if (matches.Length > 1)
                return string.Format(T("More than one checkbox in {0} on \"{1}\" has the linked text \"{2}\"."), checklist, link.Character, description);
            if (matches.Length == 0 || (recruitment && (matches[0].IsNote || matches[0].IsAlternative)))
                return string.Format(T("No eligible checkbox was found in {0} on \"{1}\" for the linked text \"{2}\"."), checklist, link.Character, description);
            return null;
        }
    }
}
