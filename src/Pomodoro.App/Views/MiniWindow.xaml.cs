using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Pomodoro.App.Views;

public partial class MiniWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MiniWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void ApplyTopmost(bool topmost) => Topmost = topmost;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        // Auf der Schließen-Schaltfläche nicht ziehen, sondern klicken lassen
        if (IsInsideButton(e.OriginalSource))
            return;

        DragMove();
    }

    private static bool IsInsideButton(object? source)
    {
        DependencyObject? current = source as DependencyObject;

        while (current is not null)
        {
            if (current is Button)
                return true;

            DependencyObject? parent = VisualTreeHelper.GetParent(current);
            if (parent is null && current is FrameworkElement framework)
                parent = framework.Parent;
            current = parent;
        }
        return false;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object sender, CancelEventArgs e)
    {
        // Mini-Fenster schließen → zurück zur normalen Ansicht
        e.Cancel = true;
        App.Instance?.CloseMiniShowMain();
    }
}
