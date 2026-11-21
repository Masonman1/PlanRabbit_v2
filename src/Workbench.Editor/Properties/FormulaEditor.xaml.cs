using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class FormulaEditor : Window
{
    private Func<string, string>? _evaluate;

    private FormulaEditor(string label, string formula, Func<string, string> evaluate, Window? owner)
    {
        InitializeComponent();
        Title = label ?? "";
        _evaluate = evaluate;
        if (owner is not null && owner.IsVisible)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        FormulaBox.Text = formula ?? "";
        FormulaBox.CaretIndex = FormulaBox.Text.Length;
        ShowResult();
    }

    public static bool TryEdit(
        Window? owner,
        string label,
        string formula,
        Func<string, string> evaluate,
        out string edited)
    {
        var dialog = new FormulaEditor(label, formula, evaluate, owner);
        if (dialog.ShowDialog() == true)
        {
            edited = dialog.FormulaBox.Text ?? "";
            return true;
        }

        edited = "";
        return false;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        FormulaBox.Focus();
        FormulaBox.SelectAll();
    }

    private void FormulaChanged(object sender, TextChangedEventArgs e)
    {
        ShowResult();
    }

    private void ShowResult()
    {
        if (_evaluate is null)
            return;

        ResultLine.Text = "Result: " + _evaluate(FormulaBox.Text ?? "");
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
