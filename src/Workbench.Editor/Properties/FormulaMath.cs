using System.Globalization;
using System.Text;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class FormulaMath
{
    internal static Dictionary<string, string> Results(
        IReadOnlyList<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)> rows,
        GeometryPrimitive.Target target,
        string? jobFolder)
    {
        var results = new Dictionary<string, string>(StringComparer.Ordinal);
        var byLabel = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < rows.Count; i++)
        {
            var name = (rows[i].Name ?? "").Trim();
            if (name.Length == 0 || byLabel.ContainsKey(name))
                continue;

            byLabel[name] = i;
        }

        var run = new Run(rows, byLabel, target, UnitConvert.ScaleUsable(target, jobFolder));
        foreach (var pair in byLabel)
        {
            var shown = rows[pair.Value].Name ?? "";
            var text = run.ResultOf(pair.Key);
            results[shown] = text;
            if (!string.Equals(shown, pair.Key, StringComparison.Ordinal) && !results.ContainsKey(pair.Key))
                results[pair.Key] = text;
        }

        return results;
    }

    internal static string Format(double value, int places)
    {
        if (!double.IsFinite(value))
            return "";

        places = Clamp(places);
        var rounded = Math.Round(value, places, MidpointRounding.AwayFromZero);
        return rounded.ToString("F" + places.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    internal static int DisplayPlaces(string? formula, int decimalPlaces)
    {
        var places = Clamp(decimalPlaces);
        if (string.IsNullOrEmpty(formula))
            return places;

        var reader = new Reader(formula, _ => 0);
        if (!reader.TryParse(out _, out var used) || used is null)
            return places;

        return Clamp(used.Value);
    }

    private static int Clamp(int places)
    {
        if (places < 0)
            return 0;

        if (places > 15)
            return 15;

        return places;
    }

    private static bool Joins(string? type)
    {
        return string.Equals(type, AppCatalog.TypeText, StringComparison.Ordinal)
            || string.Equals(type, AppCatalog.TypeCheckBox, StringComparison.Ordinal)
            || string.Equals(type, AppCatalog.TypeColor, StringComparison.Ordinal)
            || string.Equals(type, AppCatalog.TypeMemo, StringComparison.Ordinal);
    }

    private readonly struct Slot
    {
        internal bool HasNumber { get; init; }

        internal double Raw { get; init; }

        internal string Result { get; init; }
    }

    private sealed class Run
    {
        private readonly IReadOnlyList<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)> _rows;

        private readonly Dictionary<string, int> _byLabel;

        private readonly GeometryPrimitive.Target _target;

        private readonly GeometryPrimitive.Amounts _amounts;

        private readonly bool _scaleUsable;

        private readonly Dictionary<string, Slot> _done = new(StringComparer.Ordinal);

        private readonly HashSet<string> _poison = new(StringComparer.Ordinal);

        private readonly List<string> _stack = new();

        internal Run(
            IReadOnlyList<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)> rows,
            Dictionary<string, int> byLabel,
            GeometryPrimitive.Target target,
            bool scaleUsable)
        {
            _rows = rows;
            _byLabel = byLabel;
            _target = target;
            _amounts = GeometryPrimitive.Evaluate(target);
            _scaleUsable = scaleUsable;
        }

        internal string ResultOf(string label)
        {
            if (_done.TryGetValue(label, out var ready))
                return ready.Result;

            var seen = _stack.IndexOf(label);
            if (seen >= 0)
            {
                for (var i = seen; i < _stack.Count; i++)
                    _poison.Add(_stack[i]);

                return "";
            }

            _stack.Add(label);
            try
            {
                var slot = _poison.Contains(label) ? Blank() : Compute(label);
                if (_poison.Contains(label))
                    slot = Blank();

                _done[label] = slot;
                return slot.Result;
            }
            finally
            {
                _stack.RemoveAt(_stack.Count - 1);
            }
        }

        private Slot Compute(string label)
        {
            if (GeometryPrimitive.Is(label) && _byLabel.TryGetValue(label, out var primitive))
            {
                var row = _rows[primitive];
                var amount = _amounts.For(label);
                return Number(amount, row.InputUnits, row.OutputUnits, row.DecimalPlaces);
            }

            if (!_byLabel.TryGetValue(label, out var index))
            {
                if (!GeometryPrimitive.Is(label))
                    return Blank();

                var amount = GeometryPrimitive.Value(_target, label);
                return Number(amount, "", "", 0);
            }

            var item = _rows[index];
            var formula = item.Formula ?? "";
            if (formula.Length == 0)
                return Blank();

            if (Joins(item.Type))
                return new Slot { Result = Join(formula) };

            if (!TryNumber(formula, out var raw, out var places))
                return Blank();

            return Number(raw, item.InputUnits, item.OutputUnits, places ?? item.DecimalPlaces);
        }

        private Slot Number(double raw, string? inputUnits, string? outputUnits, int places)
        {
            var shown = UnitConvert.Apply(raw, inputUnits, outputUnits, _scaleUsable);
            return new Slot
            {
                HasNumber = true,
                Raw = raw,
                Result = Format(shown, places)
            };
        }

        private string Join(string formula)
        {
            var text = new StringBuilder();
            var index = 0;
            while (index < formula.Length)
            {
                if (formula[index] != '[')
                {
                    text.Append(formula[index]);
                    index++;
                    continue;
                }

                var close = formula.IndexOf(']', index + 1);
                if (close < 0)
                {
                    text.Append(formula[index]);
                    index++;
                    continue;
                }

                var label = formula.Substring(index + 1, close - index - 1).Trim();
                if (label.Length == 0)
                    text.Append(formula, index, close - index + 1);
                else
                    text.Append(ResultOf(label));

                index = close + 1;
            }

            return text.ToString();
        }

        private double? LookupNumber(string label)
        {
            var wanted = (label ?? "").Trim();
            if (wanted.Length == 0)
                return null;

            ResultOf(wanted);
            if (!_done.TryGetValue(wanted, out var slot) || !slot.HasNumber)
                return null;

            return slot.Raw;
        }

        private bool TryNumber(string formula, out double value, out int? places)
        {
            var reader = new Reader(formula, LookupNumber);
            if (!reader.TryParse(out value, out places))
            {
                value = 0;
                places = null;
                return false;
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                value = 0;
                return false;
            }

            return true;
        }

        private static Slot Blank()
        {
            return new Slot { Result = "" };
        }
    }

    private sealed class Reader
    {
        private readonly string _text;

        private readonly Func<string, double?> _lookup;

        private int _index;

        private int? _places;

        internal Reader(string text, Func<string, double?> lookup)
        {
            _text = text;
            _lookup = lookup;
        }

        internal bool TryParse(out double value, out int? places)
        {
            places = null;
            if (!TrySum(out value))
                return false;

            Skip();
            if (_index < _text.Length)
                return false;

            places = _places;
            return true;
        }

        private bool TrySum(out double value)
        {
            if (!TryProduct(out value))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '+' && op != '-')
                    return true;

                _index++;
                if (!TryProduct(out var right))
                    return false;

                value = op == '+' ? value + right : value - right;
            }
        }

        private bool TryProduct(out double value)
        {
            if (!TryUnary(out value))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '*' && op != '/')
                    return true;

                _index++;
                if (!TryUnary(out var right))
                    return false;

                if (op == '*')
                {
                    value *= right;
                    continue;
                }

                if (right == 0)
                    return false;

                value /= right;
            }
        }

        private bool TryUnary(out double value)
        {
            Skip();
            var op = Peek();
            if (op != '+' && op != '-')
                return TryPrimary(out value);

            _index++;
            if (!TryUnary(out value))
                return false;

            if (op == '-')
                value = -value;

            return true;
        }

        private bool TryPrimary(out double value)
        {
            Skip();
            value = 0;
            if (Peek() == '(')
            {
                _index++;
                if (!TrySum(out value))
                    return false;

                Skip();
                if (Peek() != ')')
                    return false;

                _index++;
                return true;
            }

            if (StartsWithWord("Round"))
                return TryRound(out value);

            if (IsNumberStart(Peek()))
                return TryNumber(out value);

            if (Peek() == '[')
                return TryLabel(out value);

            return false;
        }

        private bool TryRound(out double value)
        {
            value = 0;
            var mark = _index;
            _index += "Round".Length;
            Skip();
            if (Peek() != '(')
            {
                _index = mark;
                return false;
            }

            var outermost = _places is null;
            _index++;
            if (!TrySum(out value))
                return false;

            Skip();
            var places = 0;
            if (Peek() == ',')
            {
                _index++;
                Skip();
                if (!TryInteger(out places) || places > 15)
                    return false;
            }

            Skip();
            if (Peek() != ')')
                return false;

            _index++;
            value = Math.Round(value, places, MidpointRounding.AwayFromZero);
            if (outermost)
                _places = places;

            return true;
        }

        private bool TryInteger(out int value)
        {
            value = 0;
            if (!char.IsDigit(Peek()))
                return false;

            var start = _index;
            while (char.IsDigit(Peek()))
                _index++;

            return int.TryParse(
                _text[start.._index],
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out value);
        }

        private bool StartsWithWord(string word)
        {
            Skip();
            if (_index + word.Length > _text.Length)
                return false;

            if (!string.Equals(_text.Substring(_index, word.Length), word, StringComparison.OrdinalIgnoreCase))
                return false;

            var after = _index + word.Length;
            if (after < _text.Length && (char.IsLetterOrDigit(_text[after]) || _text[after] == '_'))
                return false;

            return true;
        }

        private bool TryLabel(out double value)
        {
            value = 0;
            _index++;
            var start = _index;
            while (_index < _text.Length && _text[_index] != ']')
                _index++;

            if (_index >= _text.Length)
                return false;

            var label = _text.Substring(start, _index - start).Trim();
            _index++;
            if (label.Length == 0)
                return false;

            var found = _lookup(label);
            if (found is null)
                return false;

            value = found.Value;
            return true;
        }

        private bool TryNumber(out double value)
        {
            var start = _index;
            var dot = false;
            while (_index < _text.Length)
            {
                var current = _text[_index];
                if (char.IsDigit(current))
                {
                    _index++;
                    continue;
                }

                if (current == '.' && !dot)
                {
                    dot = true;
                    _index++;
                    continue;
                }

                break;
            }

            return double.TryParse(
                _text[start.._index],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        private bool IsNumberStart(char current)
        {
            if (char.IsDigit(current))
                return true;

            return current == '.'
                && _index + 1 < _text.Length
                && char.IsDigit(_text[_index + 1]);
        }

        private void Skip()
        {
            while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                _index++;
        }

        private char Peek()
        {
            return _index < _text.Length ? _text[_index] : '\0';
        }
    }
}
