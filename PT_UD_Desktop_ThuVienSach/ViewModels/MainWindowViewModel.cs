using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Helpers;
using PT_UD_Desktop_ThuVienSach.Models;

namespace PT_UD_Desktop_ThuVienSach.ViewModels;

public sealed record SearchFieldOption(BookSearchField Value, string Label);
public sealed record SortModeOption(BookSortMode Value, string Label);
public sealed record LoanFilterOption(LoanFilterMode Value, string Label);
public sealed record TopicFilterItem(int Id, string Label)
{
    public override string ToString() => Label;
}
public sealed record YearFilterItem(int? Year, string Label)
{
    public override string ToString() => Label;
}

public interface IDialogService
{
    Task<bool> ShowTopicEditorAsync(Topic? editingTopic);
    Task<bool> ShowBookEditorAsync(Book? editingBook, int? preselectedTopicId = null);
    Task<bool> ShowLoanEditorAsync(LoanDirection initialDirection, BookLoan? editingLoan = null, int? preselectedBookId = null);
    Task<bool> ConfirmAsync(string title, string message, string confirmLabel = "Xác nhận");
}

public sealed partial class MainWindowViewModel : ViewModelBase
{
    private readonly LibraryRepository _repository;
    private readonly IDialogService _dialogService;
    private List<AuthorSummary> _allAuthors = new();
    private bool _isRefreshingFilters;

    public string DatabasePath => _repository.DatabasePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBooksTab))]
    [NotifyPropertyChangedFor(nameof(IsByTopicTab))]
    [NotifyPropertyChangedFor(nameof(IsByAuthorTab))]
    [NotifyPropertyChangedFor(nameof(IsLoansTab))]
    [NotifyPropertyChangedFor(nameof(IsTopicsTab))]
    private int _selectedTabIndex;

    public bool IsBooksTab => SelectedTabIndex == 0;
    public bool IsByTopicTab => SelectedTabIndex == 1;
    public bool IsByAuthorTab => SelectedTabIndex == 2;
    public bool IsLoansTab => SelectedTabIndex == 3;
    public bool IsTopicsTab => SelectedTabIndex == 4;

    [ObservableProperty]
    private LibraryStatistics _stats = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatusMessage))]
    private string? _statusMessage;

    [ObservableProperty]
    private bool _isErrorStatus;

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    // Tab 0: Kho sách & Tìm kiếm
    public IReadOnlyList<SearchFieldOption> SearchFieldOptions { get; } =
    [
        new(BookSearchField.All, "Tất cả tiêu chí"),
        new(BookSearchField.Title, "Tựa đề sách"),
        new(BookSearchField.Author, "Tên tác giả"),
        new(BookSearchField.PublicationYear, "Năm xuất bản"),
        new(BookSearchField.Topic, "Chủ đề sách")
    ];

    public IReadOnlyList<SortModeOption> SortModeOptions { get; } =
    [
        new(BookSortMode.AlphabeticalAsc, "Thứ tự từ điển (A → Z)"),
        new(BookSortMode.AlphabeticalDesc, "Thứ tự từ điển (Z → A)"),
        new(BookSortMode.TopicThenTitle, "Nhóm theo chủ đề"),
        new(BookSortMode.AuthorThenTitle, "Nhóm theo tác giả"),
        new(BookSortMode.YearDesc, "Năm xuất bản mới nhất")
    ];

    public ObservableCollection<TopicFilterItem> TopicFilterOptions { get; } = new();
    public ObservableCollection<YearFilterItem> YearFilterOptions { get; } = new();
    public ObservableCollection<Book> Books { get; } = new();

    [ObservableProperty]
    private SearchFieldOption _selectedSearchField;

    [ObservableProperty]
    private SortModeOption _selectedSortMode;

    [ObservableProperty]
    private TopicFilterItem? _selectedTopicFilter;

    [ObservableProperty]
    private YearFilterItem? _selectedYearFilter;

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditBookCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteBookCommand))]
    [NotifyCanExecuteChangedFor(nameof(LendSelectedBookCommand))]
    private Book? _selectedBook;

    // Tab 1: Theo chủ đề
    public ObservableCollection<Topic> Topics { get; } = new();
    public ObservableCollection<Book> BooksInSelectedTopic { get; } = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddBookInSelectedTopicCommand))]
    private Topic? _selectedBrowseTopic;

    [ObservableProperty]
    private Book? _selectedTopicBook;

    // Tab 2: Theo tác giả
    public ObservableCollection<AuthorSummary> FilteredAuthors { get; } = new();
    public ObservableCollection<Book> BooksBySelectedAuthor { get; } = new();

    [ObservableProperty]
    private string _authorSearchKeyword = string.Empty;

    [ObservableProperty]
    private AuthorSummary? _selectedAuthor;

    [ObservableProperty]
    private Book? _selectedAuthorBook;

    // Tab 3: Mượn & Cho mượn
    public IReadOnlyList<LoanFilterOption> LoanFilterOptions { get; } =
    [
        new(LoanFilterMode.All, "Tất cả giao dịch"),
        new(LoanFilterMode.ActiveLentOut, "Đang cho mượn"),
        new(LoanFilterMode.ActiveBorrowedIn, "Đang mượn của người khác"),
        new(LoanFilterMode.Overdue, "Quá hạn trả"),
        new(LoanFilterMode.AllLentOut, "Lịch sử cho mượn"),
        new(LoanFilterMode.AllBorrowedIn, "Lịch sử đi mượn"),
        new(LoanFilterMode.Returned, "Đã trả")
    ];

    public ObservableCollection<BookLoan> Loans { get; } = new();

    [ObservableProperty]
    private LoanFilterOption _selectedLoanFilter;

    [ObservableProperty]
    private string _loanSearchKeyword = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditLoanCommand))]
    [NotifyCanExecuteChangedFor(nameof(MarkLoanReturnedCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteLoanCommand))]
    private BookLoan? _selectedLoan;

    // Tab 4: Quản lý chủ đề
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditTopicCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteTopicCommand))]
    private Topic? _selectedManagedTopic;

    public MainWindowViewModel(LibraryRepository repository, IDialogService dialogService)
    {
        _repository = repository;
        _dialogService = dialogService;
        _selectedSearchField = SearchFieldOptions[0];
        _selectedSortMode = SortModeOptions[0];
        _selectedLoanFilter = LoanFilterOptions[0];

        RefreshAllData();
    }

    [RelayCommand]
    private void SelectTab(string indexText)
    {
        if (int.TryParse(indexText, out int index))
            SelectedTabIndex = index;
    }

    [RelayCommand]
    private void DismissStatus()
    {
        StatusMessage = null;
    }

    partial void OnSearchKeywordChanged(string value) => RefreshBooks();
    partial void OnSelectedSearchFieldChanged(SearchFieldOption value) => RefreshBooks();
    partial void OnSelectedSortModeChanged(SortModeOption value) => RefreshBooks();

    partial void OnSelectedTopicFilterChanged(TopicFilterItem? value)
    {
        if (!_isRefreshingFilters)
            RefreshBooks();
    }

    partial void OnSelectedYearFilterChanged(YearFilterItem? value)
    {
        if (!_isRefreshingFilters)
            RefreshBooks();
    }

    partial void OnSelectedBrowseTopicChanged(Topic? value) => RefreshBooksInSelectedTopic();

    partial void OnAuthorSearchKeywordChanged(string value) => ApplyAuthorFilter();

    partial void OnSelectedAuthorChanged(AuthorSummary? value) => RefreshBooksBySelectedAuthor();

    partial void OnSelectedLoanFilterChanged(LoanFilterOption value) => RefreshLoans();

    partial void OnLoanSearchKeywordChanged(string value) => RefreshLoans();

    private void RefreshAllData()
    {
        Stats = _repository.GetStatistics();
        RefreshTopics();
        RefreshFilterOptions();
        RefreshBooks();
        RefreshAuthors();
        RefreshLoans();
    }

    private void RefreshTopics()
    {
        int? previousBrowseId = SelectedBrowseTopic?.Id;
        int? previousManagedId = SelectedManagedTopic?.Id;

        Topics.Clear();
        foreach (Topic topic in _repository.GetTopics())
        {
            Topics.Add(topic);
        }

        SelectedBrowseTopic = previousBrowseId.HasValue
            ? Topics.FirstOrDefault(t => t.Id == previousBrowseId.Value) ?? Topics.FirstOrDefault()
            : Topics.FirstOrDefault();

        SelectedManagedTopic = previousManagedId.HasValue
            ? Topics.FirstOrDefault(t => t.Id == previousManagedId.Value)
            : null;
    }

    private void RefreshFilterOptions()
    {
        _isRefreshingFilters = true;
        try
        {
            int previousTopicId = SelectedTopicFilter?.Id ?? 0;
            int? previousYear = SelectedYearFilter?.Year;

            TopicFilterOptions.Clear();
            TopicFilterOptions.Add(new TopicFilterItem(0, "Tất cả chủ đề"));
            foreach (Topic t in Topics)
            {
                TopicFilterOptions.Add(new TopicFilterItem(t.Id, $"{t.Name} ({t.BookCount})"));
            }
            SelectedTopicFilter = TopicFilterOptions.FirstOrDefault(x => x.Id == previousTopicId) ?? TopicFilterOptions[0];

            YearFilterOptions.Clear();
            YearFilterOptions.Add(new YearFilterItem(null, "Tất cả năm XB"));
            foreach (int y in _repository.GetPublicationYears())
            {
                YearFilterOptions.Add(new YearFilterItem(y, y.ToString()));
            }
            SelectedYearFilter = YearFilterOptions.FirstOrDefault(x => x.Year == previousYear) ?? YearFilterOptions[0];
        }
        finally
        {
            _isRefreshingFilters = false;
        }
    }

    private void RefreshBooks()
    {
        int? selectedId = SelectedBook?.Id;
        int? topicId = SelectedTopicFilter != null && SelectedTopicFilter.Id > 0 ? SelectedTopicFilter.Id : null;
        int? year = SelectedYearFilter?.Year;

        List<Book> items = _repository.GetBooks(
            searchField: SelectedSearchField.Value,
            keyword: SearchKeyword,
            topicId: topicId,
            publicationYear: year,
            sortMode: SelectedSortMode.Value);

        Books.Clear();
        foreach (Book b in items)
        {
            Books.Add(b);
        }

        if (selectedId.HasValue)
            SelectedBook = Books.FirstOrDefault(b => b.Id == selectedId.Value);
    }

    private void RefreshBooksInSelectedTopic()
    {
        BooksInSelectedTopic.Clear();
        if (SelectedBrowseTopic == null)
            return;

        List<Book> items = _repository.GetBooks(
            topicId: SelectedBrowseTopic.Id,
            sortMode: BookSortMode.AlphabeticalAsc);

        foreach (Book b in items)
        {
            BooksInSelectedTopic.Add(b);
        }
    }

    private void RefreshAuthors()
    {
        _allAuthors = _repository.GetAuthors();
        ApplyAuthorFilter();
    }

    private void ApplyAuthorFilter()
    {
        string? previousAuthor = SelectedAuthor?.AuthorName;
        string kw = VietnameseTextHelper.NormalizeForSearch(AuthorSearchKeyword);

        FilteredAuthors.Clear();
        foreach (AuthorSummary a in _allAuthors)
        {
            if (string.IsNullOrEmpty(kw) || VietnameseTextHelper.NormalizeForSearch(a.AuthorName).Contains(kw))
                FilteredAuthors.Add(a);
        }

        SelectedAuthor = !string.IsNullOrEmpty(previousAuthor)
            ? FilteredAuthors.FirstOrDefault(a => string.Equals(a.AuthorName, previousAuthor, StringComparison.OrdinalIgnoreCase))
              ?? FilteredAuthors.FirstOrDefault()
            : FilteredAuthors.FirstOrDefault();

        RefreshBooksBySelectedAuthor();
    }

    private void RefreshBooksBySelectedAuthor()
    {
        BooksBySelectedAuthor.Clear();
        if (SelectedAuthor == null)
            return;

        List<Book> items = _repository.GetBooks(
            author: SelectedAuthor.AuthorName,
            sortMode: BookSortMode.AlphabeticalAsc);

        foreach (Book b in items)
        {
            BooksBySelectedAuthor.Add(b);
        }
    }

    private void RefreshLoans()
    {
        int? selectedId = SelectedLoan?.Id;
        List<BookLoan> items = _repository.GetLoans(SelectedLoanFilter.Value, LoanSearchKeyword);

        Loans.Clear();
        foreach (BookLoan loan in items)
        {
            Loans.Add(loan);
        }

        if (selectedId.HasValue)
            SelectedLoan = Loans.FirstOrDefault(l => l.Id == selectedId.Value);
    }

    [RelayCommand]
    private void ResetBookFilters()
    {
        _isRefreshingFilters = true;
        try
        {
            SearchKeyword = string.Empty;
            SelectedSearchField = SearchFieldOptions[0];
            SelectedTopicFilter = TopicFilterOptions.FirstOrDefault();
            SelectedYearFilter = YearFilterOptions.FirstOrDefault();
            SelectedSortMode = SortModeOptions[0];
        }
        finally
        {
            _isRefreshingFilters = false;
        }
        RefreshBooks();
    }

    #region Book Commands

    [RelayCommand]
    private async Task AddBookAsync()
    {
        if (Topics.Count == 0)
        {
            ShowError("Chưa có chủ đề sách nào. Hãy thêm ít nhất một chủ đề trước khi thêm sách.");
            return;
        }

        if (await _dialogService.ShowBookEditorAsync(null))
        {
            RefreshAllData();
            ShowSuccess("Đã thêm sách mới vào thư viện.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedBook))]
    private async Task EditBookAsync()
    {
        if (SelectedBook == null) return;
        if (await _dialogService.ShowBookEditorAsync(SelectedBook))
        {
            RefreshAllData();
            ShowSuccess($"Đã cập nhật thông tin sách '{SelectedBook.Title}'.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedBook))]
    private async Task DeleteBookAsync()
    {
        if (SelectedBook == null) return;
        Book target = SelectedBook;

        bool confirmed = await _dialogService.ConfirmAsync(
            "Xóa sách",
            $"Bạn có chắc muốn xóa cuốn sách \"{target.Title}\" của tác giả {target.Author}?",
            "Xóa sách");

        if (!confirmed) return;

        try
        {
            _repository.DeleteBook(target.Id);
            RefreshAllData();
            ShowSuccess($"Đã xóa sách '{target.Title}'.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedBook))]
    private async Task LendSelectedBookAsync()
    {
        if (SelectedBook == null) return;
        if (SelectedBook.ActiveLoanDirection.HasValue)
        {
            ShowError($"Cuốn sách '{SelectedBook.Title}' hiện đang trong trạng thái: {SelectedBook.CurrentStatusDisplay}.");
            return;
        }
        if (SelectedBook.Ownership == BookOwnership.BorrowedFromOther)
        {
            ShowError("Không thể cho mượn sách có nguồn gốc 'Sách mượn của người khác'.");
            return;
        }

        if (await _dialogService.ShowLoanEditorAsync(LoanDirection.LentOut, editingLoan: null, preselectedBookId: SelectedBook.Id))
        {
            RefreshAllData();
            ShowSuccess($"Đã ghi nhận cho mượn sách '{SelectedBook.Title}'.");
        }
    }

    private bool CanModifySelectedBook() => SelectedBook != null;

    [RelayCommand(CanExecute = nameof(CanAddBookInSelectedTopic))]
    private async Task AddBookInSelectedTopicAsync()
    {
        if (SelectedBrowseTopic == null) return;
        if (await _dialogService.ShowBookEditorAsync(null, SelectedBrowseTopic.Id))
        {
            RefreshAllData();
            ShowSuccess($"Đã thêm sách vào chủ đề '{SelectedBrowseTopic.Name}'.");
        }
    }

    private bool CanAddBookInSelectedTopic() => SelectedBrowseTopic != null;

    #endregion

    #region Topic Commands

    [RelayCommand]
    private async Task AddTopicAsync()
    {
        if (await _dialogService.ShowTopicEditorAsync(null))
        {
            RefreshAllData();
            ShowSuccess("Đã thêm chủ đề sách mới.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedTopic))]
    private async Task EditTopicAsync()
    {
        if (SelectedManagedTopic == null) return;
        string name = SelectedManagedTopic.Name;
        if (await _dialogService.ShowTopicEditorAsync(SelectedManagedTopic))
        {
            RefreshAllData();
            ShowSuccess($"Đã cập nhật chủ đề '{name}'.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedTopic))]
    private async Task DeleteTopicAsync()
    {
        if (SelectedManagedTopic == null) return;
        Topic target = SelectedManagedTopic;

        bool confirmed = await _dialogService.ConfirmAsync(
            "Xóa chủ đề sách",
            $"Bạn có chắc muốn xóa chủ đề \"{target.Name}\"?",
            "Xóa chủ đề");

        if (!confirmed) return;

        try
        {
            _repository.DeleteTopic(target.Id);
            RefreshAllData();
            ShowSuccess($"Đã xóa chủ đề '{target.Name}'.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private bool CanModifySelectedTopic() => SelectedManagedTopic != null;

    #endregion

    #region Loan Commands

    [RelayCommand]
    private async Task NewLentOutAsync()
    {
        if (await _dialogService.ShowLoanEditorAsync(LoanDirection.LentOut))
        {
            RefreshAllData();
            ShowSuccess("Đã ghi nhận thông tin cho mượn sách.");
        }
    }

    [RelayCommand]
    private async Task NewBorrowedInAsync()
    {
        if (await _dialogService.ShowLoanEditorAsync(LoanDirection.BorrowedIn))
        {
            RefreshAllData();
            ShowSuccess("Đã ghi nhận thông tin mượn sách từ người khác.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedLoan))]
    private async Task EditLoanAsync()
    {
        if (SelectedLoan == null) return;
        if (await _dialogService.ShowLoanEditorAsync(SelectedLoan.Direction, SelectedLoan))
        {
            RefreshAllData();
            ShowSuccess("Đã cập nhật thông tin mượn / cho mượn.");
        }
    }

    [RelayCommand(CanExecute = nameof(CanMarkSelectedLoanReturned))]
    private async Task MarkLoanReturnedAsync()
    {
        if (SelectedLoan == null || SelectedLoan.IsReturned) return;
        BookLoan target = SelectedLoan;

        bool confirmed = await _dialogService.ConfirmAsync(
            "Xác nhận trả sách",
            $"Đánh dấu cuốn \"{target.BookTitle}\" ({target.DirectionDisplay} - {target.PersonName}) đã được trả hôm nay?",
            "Đã trả");

        if (!confirmed) return;

        try
        {
            _repository.MarkLoanReturned(target.Id, DateTime.Today);
            RefreshAllData();
            ShowSuccess($"Đã ghi nhận trả sách '{target.BookTitle}'.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanModifySelectedLoan))]
    private async Task DeleteLoanAsync()
    {
        if (SelectedLoan == null) return;
        BookLoan target = SelectedLoan;

        bool confirmed = await _dialogService.ConfirmAsync(
            "Xóa giao dịch mượn / cho mượn",
            $"Bạn có chắc muốn xóa giao dịch của cuốn \"{target.BookTitle}\" với {target.PersonName}?",
            "Xóa giao dịch");

        if (!confirmed) return;

        try
        {
            _repository.DeleteLoan(target.Id);
            RefreshAllData();
            ShowSuccess("Đã xóa giao dịch mượn / cho mượn.");
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    private bool CanModifySelectedLoan() => SelectedLoan != null;
    private bool CanMarkSelectedLoanReturned() => SelectedLoan != null && !SelectedLoan.IsReturned;

    #endregion

    private void ShowSuccess(string message)
    {
        IsErrorStatus = false;
        StatusMessage = message;
    }

    private void ShowError(string message)
    {
        IsErrorStatus = true;
        StatusMessage = message;
    }
}
