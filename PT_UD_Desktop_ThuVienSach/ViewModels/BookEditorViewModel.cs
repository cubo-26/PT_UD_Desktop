using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Models;

namespace PT_UD_Desktop_ThuVienSach.ViewModels;

public sealed record OwnershipOption(BookOwnership Value, string Label);

public sealed partial class BookEditorViewModel : ViewModelBase
{
    private readonly LibraryRepository _repository;
    private readonly Book? _editingBook;

    public bool IsEditMode => _editingBook != null;
    public string DialogTitle => IsEditMode ? "Cập nhật thông tin sách" : "Thêm sách mới";

    public ObservableCollection<Topic> Topics { get; } = new();

    public IReadOnlyList<OwnershipOption> OwnershipOptions { get; } =
    [
        new(BookOwnership.Personal, "Sách của tôi"),
        new(BookOwnership.BorrowedFromOther, "Sách mượn của người khác")
    ];

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _author = string.Empty;

    [ObservableProperty]
    private Topic? _selectedTopic;

    [ObservableProperty]
    private string _publicationYearText = string.Empty;

    [ObservableProperty]
    private string _publisher = string.Empty;

    [ObservableProperty]
    private string _isbn = string.Empty;

    [ObservableProperty]
    private string _pageCountText = string.Empty;

    [ObservableProperty]
    private string _shelfLocation = string.Empty;

    [ObservableProperty]
    private string _notes = string.Empty;

    [ObservableProperty]
    private OwnershipOption _selectedOwnership;

    [ObservableProperty]
    private string? _errorMessage;

    public event Action<bool>? RequestClose;

    public BookEditorViewModel(LibraryRepository repository, Book? editingBook = null, int? preselectedTopicId = null)
    {
        _repository = repository;
        _editingBook = editingBook;
        _selectedOwnership = OwnershipOptions[0];

        foreach (Topic topic in _repository.GetTopics())
        {
            Topics.Add(topic);
        }

        if (editingBook != null)
        {
            Title = editingBook.Title;
            Author = editingBook.Author;
            PublicationYearText = editingBook.PublicationYear?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            Publisher = editingBook.Publisher;
            Isbn = editingBook.Isbn;
            PageCountText = editingBook.PageCount?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            ShelfLocation = editingBook.ShelfLocation;
            Notes = editingBook.Notes;
            SelectedTopic = Topics.FirstOrDefault(t => t.Id == editingBook.TopicId) ?? Topics.FirstOrDefault();
            SelectedOwnership = OwnershipOptions.FirstOrDefault(o => o.Value == editingBook.Ownership) ?? OwnershipOptions[0];
        }
        else
        {
            if (preselectedTopicId.HasValue)
            {
                SelectedTopic = Topics.FirstOrDefault(t => t.Id == preselectedTopicId.Value) ?? Topics.FirstOrDefault();
            }
            else
            {
                SelectedTopic = Topics.FirstOrDefault();
            }
        }
    }

    [RelayCommand]
    private void Save()
    {
        ErrorMessage = null;
        try
        {
            if (SelectedTopic == null)
            {
                ErrorMessage = "Vui lòng chọn chủ đề sách (hoặc tạo chủ đề trước).";
                return;
            }

            int? pubYear = null;
            if (!string.IsNullOrWhiteSpace(PublicationYearText))
            {
                if (!int.TryParse(PublicationYearText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedYear))
                {
                    ErrorMessage = "Năm xuất bản phải là số nguyên hợp lệ.";
                    return;
                }
                pubYear = parsedYear;
            }

            int? pageCount = null;
            if (!string.IsNullOrWhiteSpace(PageCountText))
            {
                if (!int.TryParse(PageCountText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedPages))
                {
                    ErrorMessage = "Số trang phải là số nguyên hợp lệ.";
                    return;
                }
                pageCount = parsedPages;
            }

            var model = new Book
            {
                Id = _editingBook?.Id ?? 0,
                Title = Title,
                Author = Author,
                TopicId = SelectedTopic.Id,
                PublicationYear = pubYear,
                Publisher = Publisher,
                Isbn = Isbn,
                PageCount = pageCount,
                ShelfLocation = ShelfLocation,
                Notes = Notes,
                Ownership = SelectedOwnership.Value
            };

            if (IsEditMode)
                _repository.UpdateBook(model);
            else
                _repository.AddBook(model);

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
