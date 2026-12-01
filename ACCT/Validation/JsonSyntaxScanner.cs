using System;

namespace AliceSoftCharacterCompletionTracker.Validation
{
    // JavaScriptSerializer errors do not reliably include an offset, so locate malformed JSON first.
    internal sealed class JsonSyntaxScanner
    {
        private sealed class ScanFailure : Exception
        {
            public int Position { get; private set; }
            public ScanFailure(string message, int position) : base(message) { Position = position; }
        }

        private readonly string source;
        private int position;
        public string Error { get; private set; }
        public int ErrorPosition { get; private set; }

        public JsonSyntaxScanner(string source) { this.source = source ?? string.Empty; }

        public bool IsValid()
        {
            try
            {
                SkipWhitespace();
                ParseValue(0);
                SkipWhitespace();
                if (position != source.Length) Fail("Unexpected content after the JSON value.");
                return true;
            }
            catch (ScanFailure failure)
            {
                Error = failure.Message;
                ErrorPosition = failure.Position;
                return false;
            }
        }

        private void ParseValue(int depth)
        {
            SkipWhitespace();
            if (depth > 100) Fail("The JSON nesting is too deep.");
            if (position >= source.Length) Fail("Expected a JSON value.");

            switch (source[position])
            {
                case '{': ParseObject(depth + 1); return;
                case '[': ParseArray(depth + 1); return;
                case '"': ParseString(); return;
                case 't': ParseLiteral("true"); return;
                case 'f': ParseLiteral("false"); return;
                case 'n': ParseLiteral("null"); return;
                default:
                    if (source[position] == '-' || (source[position] >= '0' && source[position] <= '9'))
                    { ParseNumber(); return; }
                    Fail("Expected a JSON value.");
                    return;
            }
        }

        private void ParseObject(int depth)
        {
            position++; // {
            SkipWhitespace();
            if (Consume('}')) return;
            while (true)
            {
                SkipWhitespace();
                if (position >= source.Length || source[position] != '"') Fail("Expected a quoted property name.");
                ParseString();
                SkipWhitespace();
                if (!Consume(':')) Fail("Expected ':' after the property name.");
                ParseValue(depth);
                SkipWhitespace();
                if (Consume('}')) return;
                if (!Consume(',')) Fail("Expected ',' or '}' after the property value.");
                SkipWhitespace();
                if (position < source.Length && source[position] == '}') Fail("Trailing commas are not allowed.");
            }
        }

        private void ParseArray(int depth)
        {
            position++; // [
            SkipWhitespace();
            if (Consume(']')) return;
            while (true)
            {
                ParseValue(depth);
                SkipWhitespace();
                if (Consume(']')) return;
                if (!Consume(',')) Fail("Expected ',' or ']' after the array item.");
            }
        }

        private void ParseString()
        {
            position++; // opening quote
            while (position < source.Length)
            {
                char current = source[position++];
                if (current == '"') return;
                if (current < 0x20) Fail("A string contains an unescaped control character.", position - 1);
                if (current != '\\') continue;
                if (position >= source.Length) Fail("A string ends after an escape character.");
                char escaped = source[position++];
                if (escaped == '"' || escaped == '\\' || escaped == '/' || escaped == 'b' || escaped == 'f' ||
                    escaped == 'n' || escaped == 'r' || escaped == 't') continue;
                if (escaped != 'u') Fail("Invalid escape sequence in a string.", position - 1);
                for (int i = 0; i < 4; i++)
                {
                    if (position >= source.Length || !Uri.IsHexDigit(source[position]))
                        Fail("A Unicode escape must contain four hexadecimal digits.");
                    position++;
                }
            }
            Fail("A string is missing its closing quote.");
        }

        private void ParseNumber()
        {
            if (Consume('-') && position >= source.Length) Fail("Expected a digit after '-'.");
            if (Consume('0'))
            {
                if (position < source.Length && char.IsDigit(source[position])) Fail("A number cannot have a leading zero.");
            }
            else
            {
                if (position >= source.Length || source[position] < '1' || source[position] > '9') Fail("Expected a digit.");
                while (position < source.Length && source[position] >= '0' && source[position] <= '9') position++;
            }
            if (Consume('.'))
            {
                if (position >= source.Length || source[position] < '0' || source[position] > '9') Fail("Expected digits after the decimal point.");
                while (position < source.Length && source[position] >= '0' && source[position] <= '9') position++;
            }
            if (position < source.Length && (source[position] == 'e' || source[position] == 'E'))
            {
                position++;
                if (position < source.Length && (source[position] == '+' || source[position] == '-')) position++;
                if (position >= source.Length || source[position] < '0' || source[position] > '9') Fail("Expected digits in the exponent.");
                while (position < source.Length && source[position] >= '0' && source[position] <= '9') position++;
            }
        }

        private void ParseLiteral(string literal)
        {
            for (int i = 0; i < literal.Length; i++)
            {
                if (position >= source.Length || source[position] != literal[i])
                    Fail("Expected '" + literal + "'.");
                position++;
            }
        }

        private bool Consume(char value)
        {
            if (position >= source.Length || source[position] != value) return false;
            position++;
            return true;
        }

        private void SkipWhitespace()
        {
            while (position < source.Length && (source[position] == ' ' || source[position] == '\t' ||
                source[position] == '\r' || source[position] == '\n')) position++;
        }

        private void Fail(string message) { Fail(message, position); }
        private void Fail(string message, int errorPosition) { throw new ScanFailure(message, errorPosition); }
    }
}
