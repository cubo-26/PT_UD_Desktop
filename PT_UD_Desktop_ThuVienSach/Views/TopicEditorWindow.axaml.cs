using Avalonia.Controls;
using PT_UD_Desktop_ThuVienSach.ViewModels;

namespace PT_UD_Desktop_ThuVienSach.Views;

public partial class TopicEditorWindow : Window
{
    public TopicEditorWindow()
    {
        InitializeComponent();
    }

    public TopicEditorWindow(TopicEditorViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.RequestClose += result => Close(result);
    }
}
