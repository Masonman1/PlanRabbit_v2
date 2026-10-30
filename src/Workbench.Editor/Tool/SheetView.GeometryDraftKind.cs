using System.Windows;
using System.Windows.Controls;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public const string FreehandKind = "Freehand";

    public const string BoxKind = "Box";

    private bool _kindHooked;

    private StackPanel? _kindBar;

    public string DraftKind { get; private set; } = "";

    public void SetDraftKind(string kind)
    {
        DraftKind = kind ?? "";
        Draft = new GeometryDraft();
    }

    public void ArmLinearDraft()
    {
        ArmedToolId = LinearToolId;
        Draft = new GeometryDraft();
    }

    protected override void OnVisualChildrenChanged(DependencyObject visualAdded, DependencyObject visualRemoved)
    {
        base.OnVisualChildrenChanged(visualAdded, visualRemoved);
        if (_kindHooked)
            return;

        _kindHooked = true;
        Loaded += (_, _) => EnsureKindButtons();
        if (IsLoaded)
            EnsureKindButtons();
    }

    private void EnsureKindButtons()
    {
        if (_kindBar is not null || Content is not Grid grid)
            return;

        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top
        };
        Panel.SetZIndex(bar, 3);
        bar.Children.Add(KindButton(FreehandKind, FreehandKind));
        bar.Children.Add(KindButton(BoxKind, BoxKind));
        _kindBar = bar;
        grid.Children.Add(bar);
    }

    private Button KindButton(string caption, string kind)
    {
        var button = new Button
        {
            Content = caption,
            Margin = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        button.Click += (_, _) => SetDraftKind(kind);
        return button;
    }
}
