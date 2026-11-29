using System.Data.Common;
using System.Globalization;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static partial class FormFields
{
    private const string GapKey = "form-label-gap";

    private const string LeadingKey = "form-leading-gap";

    private const string ExtentKey = "form-grid";

    private const string PointKey = "form-field-xy";

    private const double DefaultExtentWidth = 440;

    private const double DefaultExtentHeight = 320;

    private static readonly Dictionary<string, double> Gaps = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Leading = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, FieldPoint> Points = new(StringComparer.Ordinal);

    private static bool _gapReady;

    private static bool _gapDirty;

    private static string _gapSaved = "";

    private static bool _leadingReady;

    private static bool _leadingDirty;

    private static string _leadingSaved = "";

    private static double _extentWidth = DefaultExtentWidth;

    private static double _extentHeight = DefaultExtentHeight;

    private static bool _extentReady;

    private static bool _extentDirty;

    private static string _extentSaved = "";

    private static bool _pointReady;

    private static bool _pointDirty;

    private static string _pointSaved = "";

    internal static void SetGap(string key, double gap)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsureGap();
        var snapped = SnapGap(gap);
        if (Gaps.TryGetValue(key, out var stored) && stored == snapped)
            return;

        Gaps[key] = snapped;
        _gapDirty = true;
        SaveGap();
    }

    internal static void SetLeading(string key, double gap)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsureLeading();
        var snapped = SnapGap(gap);
        if (Leading.TryGetValue(key, out var stored) && stored == snapped)
            return;

        Leading[key] = snapped;
        _leadingDirty = true;
        SaveLeading();
    }

    internal static void SetExtent(double width, double height)
    {
        EnsureExtent();
        var snappedWidth = Snap(width);
        var snappedHeight = Snap(height);
        if (_extentWidth == snappedWidth && _extentHeight == snappedHeight)
            return;

        _extentWidth = snappedWidth;
        _extentHeight = snappedHeight;
        _extentDirty = true;
        SaveExtent();
    }

    internal static void SetPosition(string key, double x, double y)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsurePoint();
        var snappedX = Clamp(SnapGap(x), ExtentWidth());
        var snappedY = Clamp(SnapGap(y), ExtentHeight());
        if (Points.TryGetValue(key, out var stored) && stored.X == snappedX && stored.Y == snappedY)
            return;

        Points[key] = new FieldPoint(snappedX, snappedY);
        _pointDirty = true;
        SavePoint();
    }

    internal static bool TryPosition(string key, out double x, out double y)
    {
        x = 0;
        y = 0;
        if (string.IsNullOrEmpty(key))
            return false;

        EnsurePoint();
        if (!Points.TryGetValue(key, out var point))
            return false;

        x = point.X;
        y = point.Y;
        return true;
    }

    internal static double ExtentWidth()
    {
        EnsureExtent();
        return _extentWidth;
    }

    internal static double ExtentHeight()
    {
        EnsureExtent();
        return _extentHeight;
    }

    private static void EnsureGap()
    {
        if (_gapReady)
            return;

        try
        {
            var stored = new AppPreference().Read(GapKey).Value ?? "";
            if (!_gapDirty)
                ReadGap(stored);

            _gapReady = true;
            if (_gapDirty)
                SaveGap();
            else
                _gapSaved = FormatGap();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _gapReady = true;
            if (_gapDirty)
                SaveGap();
            else
                _gapSaved = FormatGap();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveGap()
    {
        var text = FormatGap();
        if (string.Equals(text, _gapSaved, StringComparison.Ordinal))
        {
            _gapDirty = false;
            _gapReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = GapKey,
                Value = text
            });
            _gapSaved = text;
            _gapDirty = false;
            _gapReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadGap(string stored)
    {
        Gaps.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            var split = text.LastIndexOf('|');
            if (split <= 0 || split >= text.Length - 1)
                continue;

            var key = text[..split];
            if (key.Length == 0)
                continue;

            if (!double.TryParse(text[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var gap)
                || !double.IsFinite(gap))
                continue;

            Gaps[key] = SnapGap(gap);
        }
    }

    private static string FormatGap()
    {
        var keys = new List<string>(Gaps.Keys);
        keys.Sort(StringComparer.Ordinal);
        var lines = new List<string>(keys.Count);
        foreach (var key in keys)
            lines.Add(key + "|" + Gaps[key].ToString(CultureInfo.InvariantCulture));

        return string.Join("\n", lines);
    }

    private static void EnsureLeading()
    {
        if (_leadingReady)
            return;

        try
        {
            var stored = new AppPreference().Read(LeadingKey).Value ?? "";
            if (!_leadingDirty)
                ReadLeading(stored);

            _leadingReady = true;
            if (_leadingDirty)
                SaveLeading();
            else
                _leadingSaved = FormatLeading();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _leadingReady = true;
            if (_leadingDirty)
                SaveLeading();
            else
                _leadingSaved = FormatLeading();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveLeading()
    {
        var text = FormatLeading();
        if (string.Equals(text, _leadingSaved, StringComparison.Ordinal))
        {
            _leadingDirty = false;
            _leadingReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = LeadingKey,
                Value = text
            });
            _leadingSaved = text;
            _leadingDirty = false;
            _leadingReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadLeading(string stored)
    {
        Leading.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            var split = text.LastIndexOf('|');
            if (split <= 0 || split >= text.Length - 1)
                continue;

            var key = text[..split];
            if (key.Length == 0)
                continue;

            if (!double.TryParse(text[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var gap)
                || !double.IsFinite(gap))
                continue;

            Leading[key] = SnapGap(gap);
        }
    }

    private static string FormatLeading()
    {
        var keys = new List<string>(Leading.Keys);
        keys.Sort(StringComparer.Ordinal);
        var lines = new List<string>(keys.Count);
        foreach (var key in keys)
            lines.Add(key + "|" + Leading[key].ToString(CultureInfo.InvariantCulture));

        return string.Join("\n", lines);
    }

    private static void EnsureExtent()
    {
        if (_extentReady)
            return;

        try
        {
            var stored = new AppPreference().Read(ExtentKey).Value ?? "";
            if (!_extentDirty)
                ReadExtent(stored);

            _extentReady = true;
            if (_extentDirty)
                SaveExtent();
            else
                _extentSaved = FormatExtent();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _extentReady = true;
            if (_extentDirty)
                SaveExtent();
            else
                _extentSaved = FormatExtent();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveExtent()
    {
        var text = FormatExtent();
        if (string.Equals(text, _extentSaved, StringComparison.Ordinal))
        {
            _extentDirty = false;
            _extentReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = ExtentKey,
                Value = text
            });
            _extentSaved = text;
            _extentDirty = false;
            _extentReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadExtent(string stored)
    {
        var text = stored.EndsWith('\r') ? stored[..^1] : stored;
        var split = text.IndexOf('|');
        if (split <= 0 || split != text.LastIndexOf('|') || split >= text.Length - 1)
            return;

        if (!double.TryParse(text[..split], NumberStyles.Float, CultureInfo.InvariantCulture, out var width)
            || !double.IsFinite(width))
            return;

        if (!double.TryParse(text[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var height)
            || !double.IsFinite(height))
            return;

        _extentWidth = Snap(width);
        _extentHeight = Snap(height);
    }

    private static string FormatExtent()
    {
        return _extentWidth.ToString(CultureInfo.InvariantCulture)
            + "|"
            + _extentHeight.ToString(CultureInfo.InvariantCulture);
    }

    private static void EnsurePoint()
    {
        if (_pointReady)
            return;

        try
        {
            var stored = new AppPreference().Read(PointKey).Value ?? "";
            if (!_pointDirty)
                ReadPoint(stored);

            _pointReady = true;
            if (_pointDirty)
                SavePoint();
            else
                _pointSaved = FormatPoint();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _pointReady = true;
            if (_pointDirty)
                SavePoint();
            else
                _pointSaved = FormatPoint();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SavePoint()
    {
        var text = FormatPoint();
        if (string.Equals(text, _pointSaved, StringComparison.Ordinal))
        {
            _pointDirty = false;
            _pointReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = PointKey,
                Value = text
            });
            _pointSaved = text;
            _pointDirty = false;
            _pointReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadPoint(string stored)
    {
        Points.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            var splitY = text.LastIndexOf('|');
            if (splitY <= 0 || splitY >= text.Length - 1)
                continue;

            var splitX = text.LastIndexOf('|', splitY - 1);
            if (splitX <= 0)
                continue;

            var key = text[..splitX];
            if (key.Length == 0)
                continue;

            if (!double.TryParse(text[(splitX + 1)..splitY], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                || !double.IsFinite(x))
                continue;

            if (!double.TryParse(text[(splitY + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
                || !double.IsFinite(y))
                continue;

            Points[key] = new FieldPoint(Clamp(SnapGap(x), ExtentWidth()), Clamp(SnapGap(y), ExtentHeight()));
        }
    }

    private static string FormatPoint()
    {
        var keys = new List<string>(Points.Keys);
        keys.Sort(StringComparer.Ordinal);
        var lines = new List<string>(keys.Count);
        foreach (var key in keys)
        {
            var point = Points[key];
            lines.Add(key
                + "|"
                + point.X.ToString(CultureInfo.InvariantCulture)
                + "|"
                + point.Y.ToString(CultureInfo.InvariantCulture));
        }

        return string.Join("\n", lines);
    }

    private static bool StoreFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private readonly struct FieldPoint
    {
        internal FieldPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        internal double X { get; }

        internal double Y { get; }
    }
}
