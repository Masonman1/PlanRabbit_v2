using Workbench.Domain;

namespace Workbench.Editor;

public partial class InstanceSheet
{
    public LengthRow Length(GeometryInstance instance)
    {
        return new LengthRow(instance);
    }

    public sealed class LengthRow
    {
        private readonly GeometryInstance _instance;

        internal LengthRow(GeometryInstance instance)
        {
            _instance = instance;
        }

        public string Key => "Length";

        public string Value => "";

        public string Formula => "";

        public double Result
        {
            get
            {
                var sum = 0.0;
                foreach (var section in _instance.Sections)
                    sum += section.Length;

                return sum;
            }
        }
    }
}
