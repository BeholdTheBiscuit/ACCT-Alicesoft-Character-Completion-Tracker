using System;
using System.Collections.Generic;
using System.Text;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    internal sealed class JsonSourceLocation
    {
        public int Line { get; private set; }
        public int Column { get; private set; }
        public JsonSourceLocation(int line, int column) { Line = line; Column = column; }

        internal static JsonSourceLocation FromOffset(string source, int position)
        {
            int line = 1, column = 1;
            if (source == null) source = string.Empty;
            position = Math.Max(0, Math.Min(position, source.Length));
            for (int i = 0; i < position; i++)
            {
                if (source[i] == '\n') { line++; column = 1; }
                else if (source[i] != '\r') column++;
            }
            return new JsonSourceLocation(line, column);
        }
    }

    // Maps JSON property paths and array indices to their source line and column.
    internal sealed class JsonSourceLocationIndex
    {
        private const int MaximumDepth = 100;
        // The scanner advances depth entering a container and visiting its children.
        private const int MaximumDuplicateScanDepth = 2 * 256;
        private const int MaximumIndexedLocations = 50000;
        private readonly string source;
        private readonly bool findDuplicateProperties;
        private readonly Dictionary<string, JsonSourceLocation> locations =
            new Dictionary<string, JsonSourceLocation>(StringComparer.Ordinal);
        private int position;
        private int line = 1;
        private int column = 1;
        private string duplicatePropertyPath;
        private JsonSourceLocation duplicatePropertyLocation;
        private JsonSourceLocation firstPropertyLocation;

        public JsonSourceLocationIndex(string source, bool findDuplicateProperties = false)
        {
            this.source = source ?? string.Empty;
            this.findDuplicateProperties = findDuplicateProperties;
            try
            {
                ParseValue("$", 0);
            }
            catch
            {
                // The primary JSON parser reports syntax errors. Keep any locations mapped so far.
            }
        }

        public bool TryGet(string path, out JsonSourceLocation location)
        {
            if (locations.TryGetValue(path, out location)) return true;
            foreach (var entry in locations)
            {
                if (!string.Equals(entry.Key, path, StringComparison.OrdinalIgnoreCase)) continue;
                location = entry.Value;
                return true;
            }
            return false;
        }

        public string GetDuplicatePropertyError(Func<string, string> translate = null)
        {
            if (duplicatePropertyPath == null) return null;
            if (translate == null) translate = text => text;
            string Position(JsonSourceLocation location) =>
                $"{translate("line")} {location.Line}, {translate("column")} {location.Column}";
            return $"{duplicatePropertyPath} ({Position(duplicatePropertyLocation)}) — {translate("Duplicate JSON key.")} " +
                $"({translate("First occurrence")} {Position(firstPropertyLocation)})";
        }

        private void ParseValue(string path, int depth)
        {
            SkipWhitespace();
            Record(path);
            if (position >= source.Length || depth > DepthLimit || duplicatePropertyPath != null) return;

            char current = source[position];
            if (current == '{') ParseObject(path, depth + 1);
            else if (current == '[') ParseArray(path, depth + 1);
            else if (current == '"') ReadString();
            else ReadPrimitive();
        }

        private void ParseObject(string path, int depth)
        {
            Advance(); // {
            SkipWhitespace();
            if (Peek('}')) { Advance(); return; }

            var keys = findDuplicateProperties ? new Dictionary<string, JsonSourceLocation>(StringComparer.OrdinalIgnoreCase) : null;
            while (position < source.Length && depth <= DepthLimit && duplicatePropertyPath == null)
            {
                SkipWhitespace();
                if (!Peek('"')) return;
                int keyLine = line;
                int keyColumn = column;
                string key = ReadString();
                string childPath = path + "." + key;
                if (keys != null)
                {
                    if (keys.TryGetValue(key, out JsonSourceLocation first))
                    {
                        duplicatePropertyPath = childPath;
                        duplicatePropertyLocation = new JsonSourceLocation(keyLine, keyColumn);
                        firstPropertyLocation = first;
                        return;
                    }
                    keys.Add(key, new JsonSourceLocation(keyLine, keyColumn));
                }
                Record(childPath, keyLine, keyColumn);
                SkipWhitespace();
                if (!Peek(':')) return;
                Advance();
                ParseValue(childPath, depth + 1);
                SkipWhitespace();
                if (Peek('}')) { Advance(); return; }
                if (!Peek(',')) return;
                Advance();
            }
        }

        private void ParseArray(string path, int depth)
        {
            Advance(); // [
            SkipWhitespace();
            if (Peek(']')) { Advance(); return; }

            int index = 0;
            while (position < source.Length && depth <= DepthLimit && duplicatePropertyPath == null)
            {
                ParseValue(path + "[" + index + "]", depth + 1);
                index++;
                SkipWhitespace();
                if (Peek(']')) { Advance(); return; }
                if (!Peek(',')) return;
                Advance();
            }
        }

        private string ReadString()
        {
            if (!Peek('"')) return string.Empty;
            Advance();
            var value = new StringBuilder();
            while (position < source.Length)
            {
                char current = source[position];
                Advance();
                if (current == '"') break;
                if (current != '\\') { value.Append(current); continue; }
                if (position >= source.Length) break;

                char escaped = source[position];
                Advance();
                switch (escaped)
                {
                    case '"': value.Append('"'); break;
                    case '\\': value.Append('\\'); break;
                    case '/': value.Append('/'); break;
                    case 'b': value.Append('\b'); break;
                    case 'f': value.Append('\f'); break;
                    case 'n': value.Append('\n'); break;
                    case 'r': value.Append('\r'); break;
                    case 't': value.Append('\t'); break;
                    case 'u':
                        if (position + 4 <= source.Length && ushort.TryParse(source.Substring(position, 4),
                            System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out ushort code))
                        {
                            value.Append((char)code);
                            for (int i = 0; i < 4; i++) Advance();
                        }
                        break;
                }
            }
            return value.ToString();
        }

        private void ReadPrimitive()
        {
            while (position < source.Length && source[position] != ',' && source[position] != ']' &&
                source[position] != '}' && !char.IsWhiteSpace(source[position])) Advance();
        }

        private void SkipWhitespace()
        {
            while (position < source.Length && char.IsWhiteSpace(source[position])) Advance();
        }

        private bool Peek(char value) { return position < source.Length && source[position] == value; }

        private void Advance()
        {
            if (position >= source.Length) return;
            char current = source[position++];
            if (current == '\n') { line++; column = 1; }
            else if (current != '\r') column++;
        }

        private void Record(string path) { Record(path, line, column); }

        private void Record(string path, int sourceLine, int sourceColumn)
        {
            if (locations.Count < MaximumIndexedLocations && !locations.ContainsKey(path))
                locations.Add(path, new JsonSourceLocation(sourceLine, sourceColumn));
        }

        private int DepthLimit => findDuplicateProperties ? MaximumDuplicateScanDepth : MaximumDepth;
    }
}
