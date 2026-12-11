using System.Data.Common;
using System.IO;
using System.Windows;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string LinearToolId = "Linear";

    public void Arm(string instanceId, string pageId)
    {
        var current = CurrentDraft();
        StoreFacts(
            new GeometryDraftFact(false, Array.Empty<GeometryPoint>(), current.Kind, instanceId ?? "", pageId ?? ""),
            CurrentSelection(),
            CurrentPointer());
        ResetArcScratch();
        if (Window.GetWindow(this) is MainWindow host)
            host.ArmedToolId = LinearToolId;
    }

    public bool StopCircle(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId))
            return false;

        if (ReadPhase() == GeometryPhase.Idle)
            return false;

        return string.Equals(RecordInstanceId, instanceId, StringComparison.Ordinal);
    }

    public void Stop(string instanceId)
    {
        _stopInstanceId = instanceId ?? "";
        _gestureSource = GestureSource.StopButton;
        Dispatch(GeometryGestureKind.Stop, ReadFacts());
    }

    internal void ReleaseRecord(string instanceId)
    {
        var draft = CurrentDraft();
        if (!string.Equals(draft.InstanceId, instanceId, StringComparison.Ordinal))
            return;

        StoreFacts(
            draft with { InstanceId = "", PageId = "" },
            CurrentSelection(),
            CurrentPointer());
    }

    private bool CommitDraftEffect()
    {
        var draft = CurrentDraft();
        if (string.IsNullOrEmpty(draft.InstanceId) || draft.Points.Count < 2)
            return false;

        if (draft.PageId.Length > 0)
        {
            if (!PageStillStored(draft.PageId))
                return false;
        }
        else if (!JobOpen())
        {
            return false;
        }

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        var instance = store.LoadInstance(draft.InstanceId);
        if (instance is null)
            return false;

        var rate = string.IsNullOrEmpty(draft.PageId) ? 0 : FeetPerPaperInch(draft.PageId);
        double? pageScale = rate == 0 ? null : rate;
        var section = new GeometrySection
        {
            PageId = draft.PageId,
            Closed = _circleClosed
        };
        if (draft.Kind == BoxKind && draft.Points.Count == 2)
            AddBoxCorners(section);
        else
        {
            foreach (var point in draft.Points)
                section.Points.Add(point);

            AddArcEdgeFlags(section);
        }

        section.Renumber();
        while (true)
        {
            try
            {
                store.WriteSection(instance, section, pageScale);
                break;
            }
            catch (Exception error) when ((error is IOException or DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(HostWindow(), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is IOException or DbException)
            {
                return false;
            }
        }

        LoadStoredPage(draft.PageId);
        ClearDraftPoints();
        ClearRubber();
        ResetArcScratch();
        _liveMove = false;
        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();

        return true;
    }
}
