using System.Data.Common;
using System.IO;
using System.Windows;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private string _recordInstanceId = "";

    private string _recordPageId = "";

    internal string RecordInstanceId => _recordInstanceId;

    public void Arm(string instanceId, string pageId)
    {
        ArmLinearDraft();
        if (_mode != SheetMode.VertexDrag && _mode != SheetMode.SelectWindow)
            _mode = SheetMode.Armed;

        _recordInstanceId = instanceId ?? "";
        _recordPageId = pageId ?? "";
        if (Window.GetWindow(this) is not MainWindow host)
            return;

        host.ArmedToolId = LinearToolId;
    }

    public bool StopCircle(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId))
            return false;

        if (_mode != SheetMode.Armed && _mode != SheetMode.Recording)
            return false;

        return string.Equals(_recordInstanceId, instanceId, StringComparison.Ordinal);
    }

    public void Stop(string instanceId)
    {
        NoteDraftMode();
        if (_mode == SheetMode.Recording
            && string.Equals(_recordInstanceId, instanceId, StringComparison.Ordinal)
            && _recordInstanceId.Length > 0
            && !CommitRecording(instanceId, _recordPageId))
            return;

        Draft.RubberBandEnd = null;
        EnterIdle();
    }

    internal void ReleaseRecord(string instanceId)
    {
        if (!string.Equals(_recordInstanceId, instanceId, StringComparison.Ordinal))
            return;

        _recordInstanceId = "";
        _recordPageId = "";
    }

    private bool CommitRecording(string instanceId, string pageId)
    {
        if (string.IsNullOrEmpty(instanceId) || Draft.Points.Count < 2)
            return false;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        GeometryInstance? instance = null;
        foreach (var row in store.LoadJob())
        {
            if (!string.Equals(row.Id, instanceId, StringComparison.Ordinal))
                continue;

            instance = row;
            break;
        }

        if (instance is null)
            return false;

        var rate = string.IsNullOrEmpty(pageId) ? 0 : FeetPerPaperInch(pageId);
        double? pageScale = rate == 0 ? null : rate;
        var section = new GeometrySection
        {
            PageId = pageId,
            Closed = _circleClosed
        };
        if (DraftKind == BoxKind && Draft.Points.Count == 2)
            AddBoxCorners(section);
        else
        {
            foreach (var point in Draft.Points)
                section.Points.Add(point);

            AddArcEdgeFlags(section);
        }

        section.Renumber();
        try
        {
            store.WriteSection(instance, section, pageScale);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }

        LoadStoredPage(pageId);

        Draft.Points.Clear();
        Draft.RubberBandEnd = null;
        _arcPhase = 0;
        _arcStartIndex = -1;
        _arcEnds.Clear();
        _circleClosed = false;
        _liveMove = false;
        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();

        return true;
    }

    private void EnterIdle()
    {
        _recordInstanceId = "";
        _recordPageId = "";
        ArmedToolId = "";
        if (Window.GetWindow(this) is MainWindow host && ReferenceEquals(host.Sheet, this))
        {
            host.ArmedToolId = "";
            host.ToolDisarm();
        }

        Draft = new GeometryDraft();
        BindRecordDraft();
        GeometrySelectClear(false, false);
        if (_mode != SheetMode.VertexDrag && _mode != SheetMode.SelectWindow)
            _mode = SheetMode.Idle;

        InvalidateOverlay();
    }
}
