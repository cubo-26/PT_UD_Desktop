using PT_UD_Desktop_ThuVienSach.Data;
using PT_UD_Desktop_ThuVienSach.Models;
using Xunit;

namespace PT_UD_Desktop_ThuVienSach.Tests;

public sealed class LibraryRepositoryTests : IDisposable
{
    private readonly string _tempDbPath;
    private readonly LibraryDatabase _database;
    private readonly LibraryRepository _repository;

    public LibraryRepositoryTests()
    {
        _tempDbPath = Path.Combine(Path.GetTempPath(), $"tvs_test_{Guid.NewGuid():N}.db");
        _database = new LibraryDatabase(_tempDbPath);
        _database.Initialize(seedSampleData: false);
        _repository = new LibraryRepository(_database);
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
            // Ignore cleanup lock errors on exit
        }
    }

    private int CreateTopic(string name, string desc = "") =>
        _repository.AddTopic(new Topic { Name = name, Description = desc });

    private int CreateBook(
        string title,
        string author,
        int topicId,
        int? year = 2022,
        BookOwnership ownership = BookOwnership.Personal) =>
        _repository.AddBook(new Book
        {
            Title = title,
            Author = author,
            TopicId = topicId,
            PublicationYear = year,
            Ownership = ownership
        });

    [Fact]
    public void TopicCrud_AddUpdateDelete_WorksAndEnforcesConstraints()
    {
        int id = CreateTopic("Khoa học máy tính", "Sách CNTT");
        Topic? loaded = _repository.GetTopicById(id);
        Assert.NotNull(loaded);
        Assert.Equal("Khoa học máy tính", loaded.Name);
        Assert.Equal(0, loaded.BookCount);

        // Không cho phép trùng tên chủ đề (không phân biệt hoa thường)
        Assert.Throws<InvalidOperationException>(() => CreateTopic("khoa học máy tính"));

        // Cập nhật chủ đề
        loaded.Name = "Công nghệ phần mềm";
        loaded.Description = "Kiến trúc và kiểm thử";
        _repository.UpdateTopic(loaded);
        Topic? updated = _repository.GetTopicById(id);
        Assert.Equal("Công nghệ phần mềm", updated!.Name);
        Assert.Equal("Kiến trúc và kiểm thử", updated.Description);

        // Thêm sách vào chủ đề -> không cho xóa chủ đề
        int bookId = CreateBook("Clean Architecture", "Robert C. Martin", id);
        Assert.Throws<InvalidOperationException>(() => _repository.DeleteTopic(id));

        // Xóa sách trước rồi mới xóa được chủ đề
        _repository.DeleteBook(bookId);
        _repository.DeleteTopic(id);
        Assert.Null(_repository.GetTopicById(id));
    }

    [Fact]
    public void BookCrud_ValidationAndDeleteRules_AreEnforced()
    {
        int topicId = CreateTopic("Văn học");

        Assert.Throws<ArgumentException>(() => CreateBook("", "Tác giả", topicId));
        Assert.Throws<ArgumentException>(() => CreateBook("Tựa đề", "", topicId));
        Assert.Throws<ArgumentException>(() => CreateBook("Tựa đề", "Tác giả", 0));
        Assert.Throws<ArgumentException>(() => CreateBook("Tựa đề", "Tác giả", topicId, year: 900));
        Assert.Throws<ArgumentException>(() => _repository.AddBook(new Book
        {
            Title = "Tựa đề",
            Author = "Tác giả",
            TopicId = topicId,
            PageCount = 0
        }));

        int bookId = CreateBook("Số đỏ", "Vũ Trọng Phụng", topicId, year: 2018);
        Book? book = _repository.GetBookById(bookId);
        Assert.NotNull(book);
        Assert.Equal("Văn học", book.TopicName);
        Assert.Equal("Tại tủ", book.CurrentStatusDisplay);

        book.Title = "Số đỏ (Tái bản)";
        book.ShelfLocation = "Kệ B2";
        _repository.UpdateBook(book);
        Book? updated = _repository.GetBookById(bookId);
        Assert.Equal("Số đỏ (Tái bản)", updated!.Title);
        Assert.Equal("Kệ B2", updated.ShelfLocation);

        _repository.DeleteBook(bookId);
        Assert.Null(_repository.GetBookById(bookId));
    }

    [Fact]
    public void ListBooks_AlphabeticalVietnameseAndByTopicAndByAuthor_WorksAccurately()
    {
        int t1 = CreateTopic("Văn học Việt Nam");
        int t2 = CreateTopic("Kỹ năng");

        CreateBook("Tôi thấy hoa vàng trên cỏ xanh", "Nguyễn Nhật Ánh", t1, 2015);
        CreateBook("Đắc nhân tâm", "Dale Carnegie", t2, 2021);
        CreateBook("Dế Mèn phiêu lưu ký", "Tô Hoài", t1, 2019);
        CreateBook("Ánh sáng và bóng tối", "Nguyễn Nhật Ánh", t1, 2020);

        // Thứ tự từ điển tiếng Việt: Ánh -> Dế -> Đắc -> Tôi
        List<Book> asc = _repository.GetBooks(sortMode: BookSortMode.AlphabeticalAsc);
        Assert.Equal(
            new[]
            {
                "Ánh sáng và bóng tối",
                "Dế Mèn phiêu lưu ký",
                "Đắc nhân tâm",
                "Tôi thấy hoa vàng trên cỏ xanh"
            },
            asc.Select(b => b.Title).ToArray());

        // Liệt kê theo chủ đề
        List<Book> vanHoc = _repository.GetBooks(topicId: t1, sortMode: BookSortMode.AlphabeticalAsc);
        Assert.Equal(3, vanHoc.Count);
        Assert.All(vanHoc, b => Assert.Equal(t1, b.TopicId));

        // Liệt kê theo tác giả
        List<AuthorSummary> authors = _repository.GetAuthors();
        Assert.Equal(3, authors.Count);
        AuthorSummary nna = authors.Single(a => a.AuthorName == "Nguyễn Nhật Ánh");
        Assert.Equal(2, nna.BookCount);

        List<Book> nnaBooks = _repository.GetBooks(author: "Nguyễn Nhật Ánh", sortMode: BookSortMode.AlphabeticalAsc);
        Assert.Equal(2, nnaBooks.Count);
    }

    [Fact]
    public void SearchBooks_ByTitleAuthorYearTopic_SupportsVietnameseAccentInsensitiveSearch()
    {
        int tIt = CreateTopic("Công nghệ thông tin");
        int tLit = CreateTopic("Văn học Việt Nam");

        CreateBook("Lập trình Cơ sở dữ liệu", "Nguyễn Văn An", tIt, 2020);
        CreateBook("Mắt biếc", "Nguyễn Nhật Ánh", tLit, 2019);
        CreateBook("Nhà giả kim", "Paulo Coelho", tLit, 2020);

        // Tìm theo tựa đề (không dấu vẫn khớp có dấu)
        List<Book> byTitle = _repository.GetBooks(BookSearchField.Title, "co so du lieu");
        Assert.Single(byTitle);
        Assert.Equal("Lập trình Cơ sở dữ liệu", byTitle[0].Title);

        // Tìm theo tác giả
        List<Book> byAuthor = _repository.GetBooks(BookSearchField.Author, "nguyen nhat anh");
        Assert.Single(byAuthor);
        Assert.Equal("Mắt biếc", byAuthor[0].Title);

        // Tìm theo năm xuất bản
        List<Book> byYear = _repository.GetBooks(BookSearchField.PublicationYear, "2020");
        Assert.Equal(2, byYear.Count);

        // Tìm theo chủ đề
        List<Book> byTopic = _repository.GetBooks(BookSearchField.Topic, "cong nghe");
        Assert.Single(byTopic);
        Assert.Equal("Lập trình Cơ sở dữ liệu", byTopic[0].Title);

        // Tìm tất cả tiêu chí
        List<Book> byAll = _repository.GetBooks(BookSearchField.All, "van hoc");
        Assert.Equal(2, byAll.Count);
    }

    [Fact]
    public void Loans_LentOutBorrowedInReturnOverdueAndDeleteRules_WorkProperly()
    {
        int topicId = CreateTopic("Công nghệ");
        int myBookId = CreateBook("Clean Code", "Robert C. Martin", topicId, 2020, BookOwnership.Personal);

        // Cho mượn sách cá nhân
        int lentId = _repository.AddLoan(new BookLoan
        {
            BookId = myBookId,
            Direction = LoanDirection.LentOut,
            PersonName = "Trần Minh Quân",
            PhoneNumber = "0912345678",
            LoanDate = DateTime.Today.AddDays(-10),
            DueDate = DateTime.Today.AddDays(-2) // Quá hạn
        });

        // Không cho phép tạo giao dịch mượn thứ 2 khi chưa trả
        Assert.Throws<InvalidOperationException>(() => _repository.AddLoan(new BookLoan
        {
            BookId = myBookId,
            Direction = LoanDirection.LentOut,
            PersonName = "Người khác",
            LoanDate = DateTime.Today
        }));

        // Không cho phép xóa sách khi đang cho mượn
        Assert.Throws<InvalidOperationException>(() => _repository.DeleteBook(myBookId));

        // Thêm đồng thời sách mượn từ người khác + giao dịch mượn
        (int borrowedBookId, int borrowedLoanId) = _repository.AddBorrowedBookWithLoan(
            new Book
            {
                Title = "Design Patterns",
                Author = "Erich Gamma",
                TopicId = topicId,
                PublicationYear = 2018
            },
            new BookLoan
            {
                PersonName = "Lê Thảo Vy",
                LoanDate = DateTime.Today.AddDays(-3),
                DueDate = DateTime.Today.AddDays(7)
            });

        // Không cho phép đem sách đi mượn của người khác để cho người khác nữa mượn
        Book? borrowedBook = _repository.GetBookById(borrowedBookId);
        Assert.Equal(BookOwnership.BorrowedFromOther, borrowedBook!.Ownership);
        Assert.Equal(LoanDirection.BorrowedIn, borrowedBook.ActiveLoanDirection);

        // Kiểm tra bộ lọc danh mục cho mượn / sách mượn / quá hạn
        Assert.Single(_repository.GetLoans(LoanFilterMode.ActiveLentOut));
        Assert.Single(_repository.GetLoans(LoanFilterMode.ActiveBorrowedIn));
        Assert.Single(_repository.GetLoans(LoanFilterMode.Overdue));

        LibraryStatistics stats = _repository.GetStatistics();
        Assert.Equal(1, stats.TotalTopics);
        Assert.Equal(2, stats.TotalBooks);
        Assert.Equal(1, stats.ActiveLentOutCount);
        Assert.Equal(1, stats.ActiveBorrowedInCount);
        Assert.Equal(1, stats.OverdueCount);

        // Đánh dấu đã trả sách cho mượn
        _repository.MarkLoanReturned(lentId, DateTime.Today);
        BookLoan? returnedLoan = _repository.GetLoanById(lentId);
        Assert.True(returnedLoan!.IsReturned);
        Assert.Single(_repository.GetLoans(LoanFilterMode.Returned));
        Assert.Empty(_repository.GetLoans(LoanFilterMode.ActiveLentOut));

        // Sau khi trả xong thì có thể xóa sách (kèm lịch sử đã trả)
        _repository.DeleteBook(myBookId);
        Assert.Null(_repository.GetBookById(myBookId));
        Assert.Null(_repository.GetLoanById(lentId));

        // Trả sách đi mượn -> kiểm tra không cho đánh dấu trả 2 lần
        _repository.MarkLoanReturned(borrowedLoanId, DateTime.Today);
        Assert.Throws<InvalidOperationException>(() => _repository.MarkLoanReturned(borrowedLoanId, DateTime.Today));
    }

    [Fact]
    public void SeedData_InitializesWithoutDuplicatesOnReopen()
    {
        string seededDbPath = Path.Combine(Path.GetTempPath(), $"tvs_seed_{Guid.NewGuid():N}.db");
        try
        {
            var db = new LibraryDatabase(seededDbPath);
            db.Initialize(seedSampleData: true);
            var repo = new LibraryRepository(db);

            int firstTopicCount = repo.GetTopics().Count;
            int firstBookCount = repo.GetBooks().Count;
            Assert.True(firstTopicCount >= 5);
            Assert.True(firstBookCount >= 10);

            // Re-initialize should not duplicate seeded rows
            db.Initialize(seedSampleData: true);
            Assert.Equal(firstTopicCount, repo.GetTopics().Count);
            Assert.Equal(firstBookCount, repo.GetBooks().Count);
        }
        finally
        {
            if (File.Exists(seededDbPath))
                File.Delete(seededDbPath);
        }
    }
}
