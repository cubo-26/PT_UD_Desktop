using Avalonia.Controls;
using PT_UD_Desktop_ThuVienSach.ViewModels;

namespace PT_UD_Desktop_ThuVienSach.Views;

public partial class BookEditorWindow : Window
{
    public BookEditorWindow()
    {
        InitializeComponent();
    }

    public BookEditorWindow(BookEditorViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.RequestClose += result => Close(result);
    }
}
