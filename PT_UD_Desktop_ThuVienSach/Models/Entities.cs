using System.Globalization;

namespace PT_UD_Desktop_ThuVienSach.Models;

/// <summary>
/// Phân loại nguồn gốc sở hữu của cuốn sách trong thư viện cá nhân.
/// </summary>
public enum BookOwnership
{
    Personal = 0,
    BorrowedFromOther = 1
}

/// <summary>
/// Loại giao dịch mượn / cho mượn sách.
/// </summary>
public enum LoanDirection
{
    LentOut = 0,
    BorrowedIn = 1
}

/// <summary>
/// Tiêu chí tìm kiếm sách
/// </summary>
public enum BookSearchField
{
    All = 0,
    Title = 1,
    Author = 2,
    PublicationYear = 3,
    Topic = 4
}

/// <summary>
/// Chế độ sắp xếp / liệt kê danh mục sách.
/// </summary>
public enum BookSortMode
{
    AlphabeticalAsc = 0,
    AlphabeticalDesc = 1,
    TopicThenTitle = 2,
    AuthorThenTitle = 3,
    YearDesc = 4
}

/// <summary>
/// Bộ lọc danh sách giao dịch mượn / cho mượn.
/// </summary>
public enum LoanFilterMode
{
    All = 0,
    ActiveLentOut = 1,
    ActiveBorrowedIn = 2,
    AllLentOut = 3,
    AllBorrowedIn = 4,
    Overdue = 5,
    Returned = 6
}

public sealed class Topic
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string AccentColor { get; set; } = "#2563EB";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int BookCount { get; set; }

    public override string ToString() => Name;
}

public sealed class Book
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public int? PublicationYear { get; set; }
    public string Publisher { get; set; } = string.Empty;
    public string Isbn { get; set; } = string.Empty;
    public int? PageCount { get; set; }
    public string ShelfLocation { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int TopicId { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string TopicColor { get; set; } = "#2563EB";
    public BookOwnership Ownership { get; set; } = BookOwnership.Personal;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Trạng thái giao dịch hiện hành (nếu có)
    public LoanDirection? ActiveLoanDirection { get; set; }
    public string? ActiveLoanPerson { get; set; }
    public DateTime? ActiveLoanDueDate { get; set; }

    public string PublicationYearDisplay => PublicationYear?.ToString(CultureInfo.InvariantCulture) ?? "—";
    public string OwnershipDisplay => Ownership == BookOwnership.Personal ? "Sách của tôi" : "Sách đi mượn";

    public string CurrentStatusDisplay
    {
        get
        {
            if (ActiveLoanDirection == LoanDirection.LentOut)
            {
                return string.IsNullOrWhiteSpace(ActiveLoanPerson)
                    ? "Đang cho mượn"
                    : $"Cho mượn ({ActiveLoanPerson})";
            }

            if (ActiveLoanDirection == LoanDirection.BorrowedIn)
            {
                return string.IsNullOrWhiteSpace(ActiveLoanPerson)
                    ? "Đang mượn"
                    : $"Mượn của {ActiveLoanPerson}";
            }

            return Ownership == BookOwnership.BorrowedFromOther ? "Sách mượn (đã trả)" : "Tại tủ";
        }
    }

    public bool IsOverdue =>
        ActiveLoanDirection.HasValue &&
        ActiveLoanDueDate.HasValue &&
        ActiveLoanDueDate.Value.Date < DateTime.Today;
}

public sealed class BookLoan
{
    public int Id { get; set; }
    public int BookId { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public string BookAuthor { get; set; } = string.Empty;
    public string TopicName { get; set; } = string.Empty;
    public LoanDirection Direction { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public DateTime LoanDate { get; set; } = DateTime.Today;
    public DateTime? DueDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public string Notes { get; set; } = string.Empty;

    public bool IsReturned => ReturnDate.HasValue;
    public bool IsOverdue => !IsReturned && DueDate.HasValue && DueDate.Value.Date < DateTime.Today;

    public string DirectionDisplay =>
        Direction == LoanDirection.LentOut ? "Cho mượn" : "Mượn của người khác";

    public string StatusDisplay
    {
        get
        {
            if (IsReturned)
                return $"Đã trả ({ReturnDate:dd/MM/yyyy})";
            if (IsOverdue)
                return "Quá hạn";
            return Direction == LoanDirection.LentOut ? "Đang cho mượn" : "Đang mượn";
        }
    }

    public string LoanDateDisplay => LoanDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    public string DueDateDisplay => DueDate?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "—";
    public string ReturnDateDisplay => ReturnDate?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "Chưa trả";
}

public sealed class AuthorSummary
{
    public string AuthorName { get; set; } = string.Empty;
    public int BookCount { get; set; }
    public string DisplayLabel => $"{AuthorName} ({BookCount})";
}

public sealed class LibraryStatistics
{
    public int TotalTopics { get; set; }
    public int TotalBooks { get; set; }
    public int TotalAuthors { get; set; }
    public int ActiveLentOutCount { get; set; }
    public int ActiveBorrowedInCount { get; set; }
    public int OverdueCount { get; set; }
}
