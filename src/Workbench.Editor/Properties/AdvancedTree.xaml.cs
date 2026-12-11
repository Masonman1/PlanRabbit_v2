using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedTree : UserControl
{
    public AdvancedTree()
    {
        InitializeComponent();
    }

    internal readonly struct AdvancedKey
    {
        internal AdvancedKey(string key, PropertyTarget target)
        {
            Key = key ?? "";
            Target = target ?? throw new ArgumentNullException(nameof(target));
        }

        internal string Key { get; }

        internal PropertyTarget Target { get; }
    }

    internal void Commit()
    {
        List.Commit();
    }

    internal void Show(
        IReadOnlyList<AdvancedKey> keys,
        ObservableCollection<AdvancedRow> rows,
        GeometryPrimitive.Target target,
        string? jobFolder,
        PropertySurface surface,
        IReadOnlyList<string> groups,
        bool customLock,
        Func<string, PropertyValue, bool>? note)
    {
        List.ShowDraft(keys, rows, target, jobFolder, surface, groups, customLock, note);
    }

    internal void WriteInstance()
    {
        List.WriteInstance();
    }

    internal sealed class AdvancedRow : IComputedRow, IPropertyFlag, IScaleRow, INotifyPropertyChanged
    {
        private string _name = "";

        private string _formula = "";

        private string _inputUnits = "";

        private string _scaleFormula = "";

        private string _result = "";

        private string _outputUnits = "";

        private string _lock = "";

        private string _lightbulb = "";

        private string _advancedGroup = "";

        private string _group = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        bool IPropertyFlag.RowLocked =>
            string.Equals(Lock, "True", StringComparison.OrdinalIgnoreCase);

        bool IPropertyFlag.RowLit => PropertyColumns.Lit(Lightbulb);

        bool IPropertyFlag.RowHidden => Hidden != 0;

        string IScaleRow.ScaleFormula
        {
            get => _scaleFormula;
            set
            {
                var text = value ?? "";
                if (string.Equals(_scaleFormula, text, StringComparison.Ordinal))
                    return;

                _scaleFormula = text;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InputUnits)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OutputUnits)));
            }
        }

        public string OriginName { get; set; } = "";

        public int OrderIndex { get; set; }

        public int FormOrder { get; set; }

        public string FormWidth { get; set; } = "";

        public string FormHeight { get; set; } = "";

        public string FormX { get; set; } = "";

        public string FormY { get; set; } = "";

        public string FormLabelGap { get; set; } = "";

        public string FormLeadingGap { get; set; } = "";

        public string ValueType { get; set; } = "";

        private string _type = "";

        public int DecimalPlaces { get; set; }

        public int Hidden { get; set; }

        internal string StoredInputUnits => _inputUnits;

        internal string StoredOutputUnits => _outputUnits;

        internal void KeepUnits(string? input, string? output)
        {
            Set(ref _inputUnits, input ?? "", nameof(InputUnits));
            Set(ref _outputUnits, output ?? "", nameof(OutputUnits));
        }

        private bool _onForm;

        public bool OnForm
        {
            get => _onForm;
            set
            {
                if (_onForm == value)
                    return;

                _onForm = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OnForm)));
            }
        }

        public string Name
        {
            get => _name;
            set => Set(ref _name, value, nameof(Name));
        }

        public string Formula
        {
            get => _formula;
            set => Set(ref _formula, value, nameof(Formula));
        }

        public string InputUnits
        {
            get => PropertyColumns.EffectiveUnit(_inputUnits, _scaleFormula);
            set => Set(ref _inputUnits, PropertyColumns.StoreUnit(_inputUnits, value, _scaleFormula), nameof(InputUnits));
        }

        public string Result
        {
            get => _result;
            set => Set(ref _result, value, nameof(Result));
        }

        public string OutputUnits
        {
            get => PropertyColumns.EffectiveUnit(_outputUnits, _scaleFormula);
            set => Set(ref _outputUnits, PropertyColumns.StoreUnit(_outputUnits, value, _scaleFormula), nameof(OutputUnits));
        }

        public string Lock
        {
            get => _lock;
            set => Set(ref _lock, value, nameof(Lock));
        }

        public string Lightbulb
        {
            get => _lightbulb;
            set => Set(ref _lightbulb, value, nameof(Lightbulb));
        }

        public string AdvancedGroup
        {
            get => _advancedGroup;
            set => Set(ref _advancedGroup, value, nameof(AdvancedGroup));
        }

        public string Group
        {
            get => _group;
            set => Set(ref _group, value, nameof(Group));
        }

        internal string Key()
        {
            var origin = OriginName ?? "";
            if (origin.Length > 0)
                return origin;

            return Name ?? "";
        }

        internal bool LayoutDiffers(PropertyValue stored)
        {
            return OnForm != (stored.OnForm != 0)
                || FormOrder != stored.FormOrder
                || !string.Equals(FormWidth ?? "", stored.FormWidth ?? "", StringComparison.Ordinal)
                || !string.Equals(FormHeight ?? "", stored.FormHeight ?? "", StringComparison.Ordinal)
                || !string.Equals(FormX ?? "", stored.FormX ?? "", StringComparison.Ordinal)
                || !string.Equals(FormY ?? "", stored.FormY ?? "", StringComparison.Ordinal)
                || !string.Equals(FormLabelGap ?? "", stored.FormLabelGap ?? "", StringComparison.Ordinal)
                || !string.Equals(FormLeadingGap ?? "", stored.FormLeadingGap ?? "", StringComparison.Ordinal);
        }

        internal static bool Held(string? key)
        {
            return string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal)
                || GeometryPrimitive.Is(key);
        }

        public string Type
        {
            get => _type;
            set => Set(ref _type, value, nameof(Type));
        }

        private void Set(ref string field, string value, string name)
        {
            if (string.Equals(field, value, StringComparison.Ordinal))
                return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
