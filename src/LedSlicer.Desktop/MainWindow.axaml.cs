using Avalonia.Controls;

namespace LedSlicer.Desktop;

public partial class MainWindow : Window
{
    public MainWindow() : this(new MainWindowViewModel()) { }
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
