using System.Globalization;

namespace UniSplines.Editor
{
    public sealed class SvgReader
    {
        readonly string _text;

        public SvgReader(string text)
        {
            _text = text ?? string.Empty;
        }

        public int Position { get; private set; }

        public bool AtEnd => Position >= _text.Length;

        public char Current => _text[Position];

        public void Advance()
        {
            if (Position < _text.Length) Position++;
        }

        public void SkipSeparators()
        {
            while (Position < _text.Length && (char.IsWhiteSpace(_text[Position]) || _text[Position] == ',')) Position++;
        }

        public bool TryNumber(out double value)
        {
            SkipSeparators();
            value = 0.0;
            var start = Position;
            var i = start;
            var length = _text.Length;
            if (i < length && (_text[i] == '+' || _text[i] == '-')) i++;
            var digits = 0;
            while (i < length && char.IsDigit(_text[i]))
            {
                i++;
                digits++;
            }
            if (i < length && _text[i] == '.')
            {
                i++;
                while (i < length && char.IsDigit(_text[i]))
                {
                    i++;
                    digits++;
                }
            }
            if (digits == 0) return false;
            if (i < length && (_text[i] == 'e' || _text[i] == 'E'))
            {
                var exponent = i + 1;
                if (exponent < length && (_text[exponent] == '+' || _text[exponent] == '-')) exponent++;
                var exponentStart = exponent;
                while (exponent < length && char.IsDigit(_text[exponent])) exponent++;
                if (exponent > exponentStart) i = exponent;
            }
            if (!double.TryParse(_text.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            if (double.IsNaN(value) || double.IsInfinity(value)) return false;
            Position = i;
            return true;
        }

        public bool TryFlag(out bool flag)
        {
            SkipSeparators();
            flag = false;
            if (AtEnd) return false;
            var c = _text[Position];
            if (c != '0' && c != '1') return false;
            flag = c == '1';
            Position++;
            return true;
        }

        public static double Number(string text, double fallback)
        {
            if (string.IsNullOrEmpty(text)) return fallback;
            var reader = new SvgReader(text);
            return reader.TryNumber(out var value) ? value : fallback;
        }
    }
}
