using Workbench.Domain;

namespace Workbench.Editor;

public partial class InstanceSheet
{
    private readonly List<Row> _rows;

    public InstanceSheet(GeometryBag bag, IReadOnlyDictionary<string, string> formulas)
    {
        _rows = new List<Row>();
        foreach (var entry in bag.Values)
        {
            var formula = "";
            if (formulas.TryGetValue(entry.Key, out var defined))
                formula = defined;

            _rows.Add(new Row(entry.Key, bag, formula));
        }
    }

    public IReadOnlyList<Row> Rows => _rows;

    public sealed class Row
    {
        private readonly GeometryBag _bag;

        internal Row(string key, GeometryBag bag, string formula)
        {
            Key = key;
            _bag = bag;
            Formula = formula;
        }

        public string Key { get; }

        public string Value
        {
            get => _bag.Values[Key];
            set => _bag.Values[Key] = value;
        }

        public string Formula { get; }
    }
}
