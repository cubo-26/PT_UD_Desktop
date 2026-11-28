using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Models;

namespace PT_UD_Desktop_ThuVienSach.ViewModels;

public sealed record LoanDirectionOption(LoanDirection Value, string Label);

public sealed partial class LoanEditorViewModel : ViewModelBase
{
    private readonly LibraryRepository _repository;
    private readonly BookLoan? _editingLoan;

    public bool IsEditMode => _editingLoan != null;

    public string DialogTitle => IsEditMode
        ? "Cập nhật thông tin mượn / cho mượn"
        : (SelectedDirection.Value == LoanDirection.LentOut
            ? "Ghi nhận cho người khác mượn sách"
            : "Ghi nhận mượn sách của người khác");

    public IReadOnlyList<LoanDirectionOption> DirectionOptions { get; } =
    [
        new(LoanDirection.LentOut, "Cho người khác mượn"),
        new(LoanDirection.BorrowedIn, "Mượn của người khác")
    ];

    public ObservableCollection<Book> AvailableBooks { get; } = new();
    public ObservableCollection<Topic> Topics { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DialogTitle))]
    [NotifyPropertyChangedFor(nameof(CanCreateNewBookInline))]
    [NotifyPropertyChangedFor(nameof(PersonLabel))]
    private LoanDirectionOption _selectedDirection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowExistingBookPicker))]
    [NotifyPropertyChangedFor(nameof(ShowNewBookFields))]
    private bool _createNewBorrowedBook;

    [ObservableProperty]
    private Book? _selectedBook;

    // Thông tin sách mới (khi mượn từ người khác mà sách chưa có trong kho)
    [ObservableProperty]
    private string _newBookTitle = string.Empty;

    [ObservableProperty]
    private string _newBookAuthor = string.Empty;

    [ObservableProperty]
    private string _newBookYearText = string.Empty;

    [ObservableProperty]
    private Topic? _newBookTopic;

    // Thông tin giao dịch
    [ObservableProperty]
    private string _personName = string.Empty;

    [ObservableProperty]
    private string _phoneNumber = string.Empty;

    [ObservableProperty]
    private DateTimeOffset? _loanDate = DateTimeOffset.Now.Date;

    [ObservableProperty]
    private bool _hasDueDate = true;

    [ObservableProperty]
    private DateTimeOffset? _dueDate = DateTimeOffset.Now.Date.AddDays(14);

    [ObservableProperty]
    private bool _isReturned;

    [ObservableProperty]
    private DateTimeOffset? _returnDate = DateTimeOffset.Now.Date;

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    public bool CanCreateNewBookInline => !IsEditMode && SelectedDirection.Value == LoanDirection.BorrowedIn;
    public bool ShowExistingBookPicker => !CanCreateNewBookInline || !CreateNewBorrowedBook;
    public bool ShowNewBookFields => CanCreateNewBookInline && CreateNewBorrowedBook;

    public string PersonLabel => SelectedDirection.Value == LoanDirection.LentOut
        ? "Người mượn sách *"
        : "Người / nơi cho mình mượn *";

    public event Action<bool>? RequestClose;

    public LoanEditorViewModel(
        LibraryRepository repository,
        LoanDirection initialDirection = LoanDirection.LentOut,
        BookLoan? editingLoan = null,
        int? preselectedBookId = null)
    {
        _repository = repository;
        _editingLoan = editingLoan;

        LoanDirection effectiveDirection = editingLoan?.Direction ?? initialDirection;
        _selectedDirection = DirectionOptions.First(d => d.Value == effectiveDirection);

        foreach (Topic t in _repository.GetTopics())
        {
            Topics.Add(t);
        }
        NewBookTopic = Topics.FirstOrDefault();

        LoadAvailableBooks(effectiveDirection, editingLoan?.BookId, preselectedBookId);

        if (editingLoan != null)
        {
            PersonName = editingLoan.PersonName;
            PhoneNumber = editingLoan.PhoneNumber;
            LoanDate = new DateTimeOffset(editingLoan.LoanDate);
            HasDueDate = editingLoan.DueDate.HasValue;
            DueDate = editingLoan.DueDate.HasValue
                ? new DateTimeOffset(editingLoan.DueDate.Value)
                : DateTimeOffset.Now.Date.AddDays(14);
            IsReturned = editingLoan.ReturnDate.HasValue;
            ReturnDate = editingLoan.ReturnDate.HasValue
                ? new DateTimeOffset(editingLoan.ReturnDate.Value)
                : DateTimeOffset.Now.Date;
            Notes = editingLoan.Notes;
        }
        else if (effectiveDirection == LoanDirection.BorrowedIn && AvailableBooks.Count == 0)
        {
            CreateNewBorrowedBook = true;
        }
    }

    partial void OnSelectedDirectionChanged(LoanDirectionOption value)
    {
        if (!IsEditMode)
        {
            if (value.Value == LoanDirection.LentOut)
                CreateNewBorrowedBook = false;

            LoadAvailableBooks(value.Value, _editingLoan?.BookId, SelectedBook?.Id);
        }
    }

    private void LoadAvailableBooks(LoanDirection direction, int? editingBookId, int? preselectedBookId)
    {
        AvailableBooks.Clear();
        List<Book> allBooks = _repository.GetBooks(sortMode: BookSortMode.AlphabeticalAsc);

        foreach (Book book in allBooks)
        {
            bool isEditingThisBook = editingBookId.HasValue && book.Id == editingBookId.Value;
            bool isAvailable = !book.ActiveLoanDirection.HasValue;

            if (direction == LoanDirection.LentOut)
            {
                if (book.Ownership == BookOwnership.Personal && (isAvailable || isEditingThisBook))
                    AvailableBooks.Add(book);
            }
            else
            {
                if (isAvailable || isEditingThisBook)
                    AvailableBooks.Add(book);
            }
        }

        if (editingBookId.HasValue)
            SelectedBook = AvailableBooks.FirstOrDefault(b => b.Id == editingBookId.Value);
        else if (preselectedBookId.HasValue)
            SelectedBook = AvailableBooks.FirstOrDefault(b => b.Id == preselectedBookId.Value) ?? AvailableBooks.FirstOrDefault();
        else
            SelectedBook = AvailableBooks.FirstOrDefault();
    }

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = null;
        try
        {
            DateTime loanDt = (LoanDate ?? DateTimeOffset.Now).Date;
            DateTime? dueDt = HasDueDate && DueDate.HasValue ? DueDate.Value.Date : null;
            DateTime? returnDt = IsReturned && ReturnDate.HasValue ? ReturnDate.Value.Date : null;

            if (ShowNewBookFields)
            {
                if (NewBookTopic == null)
                {
                    ErrorMessage = "Vui lòng chọn chủ đề cho cuốn sách mượn.";
                    return;
                }

                int? pubYear = null;
                if (!string.IsNullOrWhiteSpace(NewBookYearText))
                {
                    if (!int.TryParse(NewBookYearText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
                    {
                        ErrorMessage = "Năm xuất bản phải là số nguyên hợp lệ.";
                        return;
                    }
                    pubYear = y;
                }

                var newBook = new Book
                {
                    Title = NewBookTitle,
                    Author = NewBookAuthor,
                    PublicationYear = pubYear,
                    TopicId = NewBookTopic.Id,
                    Ownership = BookOwnership.BorrowedFromOther
                };

                var newLoan = new BookLoan
                {
                    Direction = LoanDirection.BorrowedIn,
                    PersonName = PersonName,
                    PhoneNumber = PhoneNumber,
                    LoanDate = loanDt,
                    DueDate = dueDt,
                    ReturnDate = returnDt,
                    Notes = Notes
                };

                _repository.AddBorrowedBookWithLoan(newBook, newLoan);
            }
            else
            {
                if (SelectedBook == null)
                {
                    ErrorMessage = "Vui lòng chọn một cuốn sách hợp lệ.";
                    return;
                }

                var loan = new BookLoan
                {
                    Id = _editingLoan?.Id ?? 0,
                    BookId = SelectedBook.Id,
                    Direction = SelectedDirection.Value,
                    PersonName = PersonName,
                    PhoneNumber = PhoneNumber,
                    LoanDate = loanDt,
                    DueDate = dueDt,
                    ReturnDate = returnDt,
                    Notes = Notes
                };

                if (IsEditMode)
                    _repository.UpdateLoan(loan);
                else
                    _repository.AddLoan(loan);
            }

            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        RequestClose?.Invoke(false);
    }
}
