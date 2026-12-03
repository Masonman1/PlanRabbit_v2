using System.Data.Common;
using System.IO;
using System.Windows;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void Arm(GeometryInstance instance)
    {
        ArmLinearDraft();
        if (_mode != SheetMode.VertexDrag && _mode != SheetMode.SelectWindow)
            _mode = SheetMode.Armed;

        if (Window.GetWindow(this) is not MainWindow host)
            return;

        host.ArmedToolId = LinearToolId;
        host.NextFinish = instance;
    }

    public bool StopCircle(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId))
            return false;

        if (_mode != SheetMode.Armed && _mode != SheetMode.Recording)
            return false;

        var finish = FinishInstance();
        return finish is not null && string.Equals(finish.Id, instanceId, StringComparison.Ordinal);
    }

    public void ReleaseNextFinish()
    {
        if (Window.GetWindow(this) is MainWindow host)
            host.NextFinish = null;
    }

    public void Stop()
    {
        NoteDraftMode();
        if (_mode == SheetMode.Recording
            && FinishInstance() is not null
            && !CommitRecording())
            return;

        Draft.RubberBandEnd = null;
        EnterIdle();
    }

    public void Esc()
    {
        Stop();
    }

    private bool CommitRecording()
    {
        var instance = FinishInstance();
        if (instance is null || Draft.Points.Count < 2)
            return false;

        var pageId = ScalePageId();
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

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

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

        if (!LoadStoredPage(pageId))
        {
            var listed = new List<GeometrySection>(Sections.Count + 1);
            foreach (var item in Sections)
                listed.Add(item);

            listed.Add(section);
            Sections = listed;
        }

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
