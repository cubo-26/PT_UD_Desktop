using Avalonia.Controls;
using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Models;
using PT_UD_Desktop_ThuVienSach.ViewModels;

namespace PT_UD_Desktop_ThuVienSach.Views;

public partial class MainWindow : Window, IDialogService
{
    private readonly LibraryRepository _repository;

    public MainWindow()
    {
        InitializeComponent();
        var db = new LibraryDatabase();
        db.Initialize(seedSampleData: true);
        _repository = new LibraryRepository(db);
        DataContext = new MainWindowViewModel(_repository, this);
    }

    public MainWindow(LibraryRepository repository)
    {
        InitializeComponent();
        _repository = repository;
        DataContext = new MainWindowViewModel(_repository, this);
    }

    public async Task<bool> ShowTopicEditorAsync(Topic? editingTopic)
    {
        var vm = new TopicEditorViewModel(_repository, editingTopic);
        var dialog = new TopicEditorWindow(vm);
        bool? result = await dialog.ShowDialog<bool?>(this);
        return result == true;
    }

    public async Task<bool> ShowBookEditorAsync(Book? editingBook, int? preselectedTopicId = null)
    {
        var vm = new BookEditorViewModel(_repository, editingBook, preselectedTopicId);
        var dialog = new BookEditorWindow(vm);
        bool? result = await dialog.ShowDialog<bool?>(this);
        return result == true;
    }

    public async Task<bool> ShowLoanEditorAsync(LoanDirection initialDirection, BookLoan? editingLoan = null, int? preselectedBookId = null)
    {
        var vm = new LoanEditorViewModel(_repository, initialDirection, editingLoan, preselectedBookId);
        var dialog = new LoanEditorWindow(vm);
        bool? result = await dialog.ShowDialog<bool?>(this);
        return result == true;
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirmLabel = "Xác nhận")
    {
        var dialog = new ConfirmDialog(title, message, confirmLabel);
        bool? result = await dialog.ShowDialog<bool?>(this);
        return result == true;
    }
}
