using Avalonia.Controls;
using PT_UD_Desktop_ThuVienSach.ViewModels;

namespace PT_UD_Desktop_ThuVienSach.Views;

public partial class LoanEditorWindow : Window
{
    public LoanEditorWindow()
    {
        InitializeComponent();
    }

    public LoanEditorWindow(LoanEditorViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.RequestClose += result => Close(result);
    }
}
