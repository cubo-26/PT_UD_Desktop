using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Models;
using PT_UD_Desktop_ThuVienSach.ViewModels;
using Xunit;

namespace PT_UD_Desktop_ThuVienSach.Tests;

public sealed class MainWindowViewModelTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly LibraryRepository _repository;

    public MainWindowViewModelTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"tvs_vm_{Guid.NewGuid():N}.db");
        var db = new LibraryDatabase(_tempDbPath);
        db.Initialize(seedSampleData: true);
        _repository = new LibraryRepository(db);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_tempDbPath))
                File.Delete(_tempDbPath);
        }
        catch
        {
            // Ignore
        }
    }

    private sealed class StubDialogService : IDialogService
    {
        public bool ConfirmResult { get; set; } = true;
        public Task<bool> ShowTopicEditorAsync(Topic? editingTopic) => Task.FromResult(false);
        public Task<bool> ShowBookEditorAsync(Book? editingBook, int? preselectedTopicId = null) => Task.FromResult(false);
        public Task<bool> ShowLoanEditorAsync(LoanDirection initialDirection, BookLoan? editingLoan = null, int? preselectedBookId = null) => Task.FromResult(false);
        public Task<bool> ConfirmAsync(string title, string message, string confirmLabel = "Xác nhận") => Task.FromResult(ConfirmResult);
    }

    [Fact]
    public void ViewModel_InitializesAndFiltersAcrossAllModes()
    {
        var vm = new MainWindowViewModel(_repository, new StubDialogService());

        Assert.True(vm.Topics.Count >= 5);
        Assert.True(vm.Books.Count >= 10);
        Assert.True(vm.Loans.Count >= 5);
        Assert.True(vm.FilteredAuthors.Count >= 5);

        // Tìm theo tác giả
        vm.SelectedSearchField = vm.SearchFieldOptions.First(x => x.Value == BookSearchField.Author);
        vm.SearchKeyword = "nguyen nhat anh";
        Assert.Equal(2, vm.Books.Count);
        Assert.All(vm.Books, b => Assert.Equal("Nguyễn Nhật Ánh", b.Author));

        // Đặt lại bộ lọc
        vm.ResetBookFiltersCommand.Execute(null);
        Assert.True(vm.Books.Count >= 10);
        Assert.Equal(string.Empty, vm.SearchKeyword);

        // Lọc tác giả ở Tab 2
        vm.AuthorSearchKeyword = "martin";
        Assert.Equal(2, vm.FilteredAuthors.Count);

        // Lọc giao dịch ở Tab 3
        vm.SelectedLoanFilter = vm.LoanFilterOptions.First(x => x.Value == LoanFilterMode.ActiveBorrowedIn);
        Assert.All(vm.Loans, l =>
        {
            Assert.Equal(LoanDirection.BorrowedIn, l.Direction);
            Assert.False(l.IsReturned);
        });
    }

    [Fact]
    public async Task ViewModel_DeleteTopicWithBooks_ShowsErrorBannerInsteadOfThrowing()
    {
        var vm = new MainWindowViewModel(_repository, new StubDialogService { ConfirmResult = true });
        vm.SelectedManagedTopic = vm.Topics.First(t => t.BookCount > 0);

        await vm.DeleteTopicCommand.ExecuteAsync(null);

        Assert.True(vm.IsErrorStatus);
        Assert.True(vm.HasStatusMessage);
        Assert.Contains("Không thể xóa chủ đề", vm.StatusMessage);
    }
}
