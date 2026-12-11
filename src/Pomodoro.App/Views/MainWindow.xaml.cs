using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Pomodoro.Core.Models;

namespace Pomodoro.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnPhaseChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } &&
            Enum.TryParse<PomodoroPhase>(tag, out var phase))
        {
            _viewModel.SelectPhase(phase);
        }
    }

    private void OnClosing(object sender, CancelEventArgs e) =>
        App.Instance?.HandleMainWindowClosing(e);
}
