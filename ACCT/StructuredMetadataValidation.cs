
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

public static class StructuredMetadataValidation
{
    private static readonly HashSet<string> ObsoleteCharacterFields = new HashSet<string>(
        new[] { "Area", "CaptureRegion", "CaptureRegions", "CaptureRegionTooltip", "LoyaltyType", "LoyaltyTypes",
            "Range", "BrothelAvailability", "CustomFields" }, StringComparer.OrdinalIgnoreCase);

    public static List<string> Check(string charactersJson, string uiJson)
    {
        var errors = new List<string>();
        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var ui = serializer.DeserializeObject(uiJson) as Dictionary<string, object>;
        if (ui == null) { errors.Add("ui.json must be an object."); return errors; }
        foreach (string field in ui.Keys.Where(key =>
            string.Equals(key, "HiddenCharacterFields", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(key, "ExcludedMetadataFields", StringComparison.OrdinalIgnoreCase)))
            errors.Add("ui.json " + field + " — Use VisibleInProfile and IncludeInFilters in MetadataFields.");

        bool structured = ui.TryGetValue("MetadataFields", out object raw);
        var fields = structured ? raw as object[] : new object[0];
        if (fields == null)
        { errors.Add("ui.json MetadataFields must be an array."); return errors; }
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < fields.Length && errors.Count < 100; i++)
        {
            string location = "ui.json MetadataFields[" + i + "]";
            var field = fields[i] as Dictionary<string, object>;
            if (field == null) { errors.Add(location + " must be an object."); continue; }
            if (!field.TryGetValue("Key", out object key) || !(key is string text) || string.IsNullOrWhiteSpace(text))
                errors.Add(location + ".Key must be non-empty text.");
            else if (!keys.Add(text)) errors.Add(location + ".Key duplicates another field.");
            foreach (string flag in new[] { "VisibleInProfile", "BoldProfileLabel", "VisibleInBiography", "IncludeInFilters" })
                if (field.TryGetValue(flag, out object value) && !(value is bool)) errors.Add(location + "." + flag + " must be true or false.");
            if (!field.TryGetValue("Label", out object labels) || !(labels is Dictionary<string, object> translations) ||
                translations.Count == 0 || translations.Values.Any(v => !(v is string)))
                errors.Add(location + ".Label must contain language-to-text labels.");
        }
        if (ui.TryGetValue("BiographyFieldOrder", out object biographyOrder))
        {
            if (!(biographyOrder is object[] orderedFields))
                errors.Add("ui.json BiographyFieldOrder must be an array of metadata field keys.");
            else
            {
                var orderedKeys = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < orderedFields.Length && errors.Count < 100; i++)
                {
                    string location = "ui.json BiographyFieldOrder[" + i + "]";
                    if (!(orderedFields[i] is string key) || !keys.Contains(key))
                        errors.Add(location + " must refer to a field defined in MetadataFields.");
                    else if (!orderedKeys.Add(key))
                        errors.Add(location + " repeats a field key.");
                }
            }
        }
        var definitions = fields.OfType<Dictionary<string, object>>().ToLookup(f =>
            f.TryGetValue("Key", out object key) ? key as string : null, StringComparer.Ordinal);
        for (int i = 0; i < fields.Length && errors.Count < 100; i++)
        {
            if (!(fields[i] is Dictionary<string, object> definition) ||
                !definition.TryGetValue("FilterGroup", out object group) || Equals(group, "")) continue;
            var target = group is string groupKey ? definitions[groupKey].FirstOrDefault() : null;
            if (target == null || ReferenceEquals(target, definition) ||
                (target.TryGetValue("FilterGroup", out object next) && !Equals(next, "")))
                errors.Add("ui.json MetadataFields[" + i + "].FilterGroup must refer directly to a separate field with no FilterGroup.");
        }
        if (charactersJson == null)
        {
            foreach (var property in ui.Where(pair => string.Equals(pair.Key, "AffiliationFieldKey", StringComparison.OrdinalIgnoreCase)))
                if (!(property.Value is string key) || !keys.Contains(key))
                    errors.Add("ui.json " + property.Key + " must refer to a field defined in MetadataFields.");
            return errors;
        }
        if (!(serializer.DeserializeObject(charactersJson) is object[] characters))
        { errors.Add("Character data must be an array."); return errors; }
        for (int i = 0; i < characters.Length && errors.Count < 100; i++)
        {
            var character = characters[i] as Dictionary<string, object>;
            if (character == null) continue;
            foreach (string field in character.Keys)
            {
                string location = "[" + i + "]." + field;
                if (ObsoleteCharacterFields.Contains(field))
                    errors.Add(location + " — Use Metadata and define the field in ui.json MetadataFields.");
                else if (string.Equals(field, "Skill", StringComparison.OrdinalIgnoreCase))
                    errors.Add(location + " — Use Skills.");
            }
            if (character.TryGetValue("Skills", out object skills) && skills is object[] skillEntries)
                for (int n = 0; n < skillEntries.Length && errors.Count < 100; n++)
                    if (skillEntries[n] is Dictionary<string, object> skill)
                        foreach (string field in skill.Keys.Where(key => string.Equals(key, "AvailableByDefault", StringComparison.OrdinalIgnoreCase)))
                            errors.Add("[" + i + "].Skills[" + n + "]." + field + " — Store this value in the skill's Metadata object.");

            if (!character.TryGetValue("Metadata", out object metadata)) continue;
            if (!structured) { errors.Add("[" + i + "].Metadata requires MetadataFields in ui.json."); continue; }
            if (!(metadata is object[] entries))
            { errors.Add("[" + i + "].Metadata must be an array."); continue; }
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int n = 0; n < entries.Length && errors.Count < 100; n++)
            {
                string location = "[" + i + "].Metadata[" + n + "]";
                var entry = entries[n] as Dictionary<string, object>;
                if (entry == null) { errors.Add(location + " must be an object."); continue; }
                if (!entry.TryGetValue("Key", out object key) || !(key is string text) || !keys.Contains(text))
                    errors.Add(location + ".Key refers to an undefined field.");
                else if (!used.Add(text)) errors.Add(location + ".Key duplicates a field for this character.");
                if (!entry.TryGetValue("Values", out object rawValues) || !(rawValues is object[] values))
                { errors.Add(location + ".Values must be an array."); continue; }
                for (int v = 0; v < values.Length && errors.Count < 100; v++)
                {
                    var value = values[v] as Dictionary<string, object>;
                    string valueLocation = location + ".Values[" + v + "]";
                    if (value == null) { errors.Add(valueLocation + " must be an object."); continue; }
                    if (!value.TryGetValue("Text", out object valueText) || !(valueText is string))
                        errors.Add(valueLocation + ".Text must be text.");
                    if (value.TryGetValue("Description", out object description) && !(description is string))
                        errors.Add(valueLocation + ".Description must be text.");
                }
            }
        }
        return errors;
    }
}
