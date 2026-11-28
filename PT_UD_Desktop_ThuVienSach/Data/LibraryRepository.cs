using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using PT_UD_Desktop_ThuVienSach.Helpers;
using PT_UD_Desktop_ThuVienSach.Models;

namespace PT_UD_Desktop_ThuVienSach.Data;

public sealed class LibraryRepository
{
    private readonly LibraryDatabase _database;

    public LibraryRepository(LibraryDatabase database)
    {
        _database = database;
    }

    public string DatabasePath => _database.DatabasePath;

    #region Topics (Chủ đề)

    public List<Topic> GetTopics()
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT cd.Id, cd.TenChuDe, cd.MoTa, cd.MauSac, cd.NgayTao, COUNT(s.Id) AS SoLuongSach
            FROM ChuDe cd
            LEFT JOIN Sach s ON s.ChuDeId = cd.Id
            GROUP BY cd.Id, cd.TenChuDe, cd.MoTa, cd.MauSac, cd.NgayTao
            ORDER BY cd.TenChuDe COLLATE VI_VN ASC;
            """;

        var result = new List<Topic>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(ReadTopic(reader));
        }
        return result;
    }

    public Topic? GetTopicById(int id)
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT cd.Id, cd.TenChuDe, cd.MoTa, cd.MauSac, cd.NgayTao, COUNT(s.Id) AS SoLuongSach
            FROM ChuDe cd
            LEFT JOIN Sach s ON s.ChuDeId = cd.Id
            WHERE cd.Id = @id
            GROUP BY cd.Id, cd.TenChuDe, cd.MoTa, cd.MauSac, cd.NgayTao;
            """;
        cmd.Parameters.AddWithValue("@id", id);

        using SqliteDataReader reader = cmd.ExecuteReader();
        return reader.Read() ? ReadTopic(reader) : null;
    }

    public int AddTopic(Topic topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        string name = topic.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tên chủ đề không được để trống.");

        string desc = topic.Description?.Trim() ?? string.Empty;
        string color = string.IsNullOrWhiteSpace(topic.AccentColor) ? "#2563EB" : topic.AccentColor.Trim();

        using SqliteConnection conn = _database.OpenConnection();
        EnsureTopicNameUnique(conn, name, excludeId: null);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO ChuDe (TenChuDe, MoTa, MauSac, NgayTao)
            VALUES (@name, @desc, @color, @createdAt);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@desc", desc);
        cmd.Parameters.AddWithValue("@color", color);
        cmd.Parameters.AddWithValue("@createdAt", DateTime.Now.ToString("O"));

        int newId = Convert.ToInt32(cmd.ExecuteScalar());
        topic.Id = newId;
        topic.Name = name;
        topic.Description = desc;
        topic.AccentColor = color;
        return newId;
    }

    public void UpdateTopic(Topic topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        string name = topic.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Tên chủ đề không được để trống.");

        string desc = topic.Description?.Trim() ?? string.Empty;
        string color = string.IsNullOrWhiteSpace(topic.AccentColor) ? "#2563EB" : topic.AccentColor.Trim();

        using SqliteConnection conn = _database.OpenConnection();
        EnsureTopicExists(conn, topic.Id);
        EnsureTopicNameUnique(conn, name, excludeId: topic.Id);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE ChuDe
            SET TenChuDe = @name,
                MoTa = @desc,
                MauSac = @color
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", topic.Id);
        cmd.Parameters.AddWithValue("@name", name);
        cmd.Parameters.AddWithValue("@desc", desc);
        cmd.Parameters.AddWithValue("@color", color);
        cmd.ExecuteNonQuery();

        topic.Name = name;
        topic.Description = desc;
        topic.AccentColor = color;
    }

    public void DeleteTopic(int id)
    {
        using SqliteConnection conn = _database.OpenConnection();
        EnsureTopicExists(conn, id);

        using (var countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM Sach WHERE ChuDeId = @id;";
            countCmd.Parameters.AddWithValue("@id", id);
            long count = Convert.ToInt64(countCmd.ExecuteScalar());
            if (count > 0)
            {
                throw new InvalidOperationException(
                    $"Không thể xóa chủ đề vì đang có {count} cuốn sách thuộc chủ đề này. Hãy chuyển sách sang chủ đề khác hoặc xóa sách trước.");
            }
        }

        using var delCmd = conn.CreateCommand();
        delCmd.CommandText = "DELETE FROM ChuDe WHERE Id = @id;";
        delCmd.Parameters.AddWithValue("@id", id);
        delCmd.ExecuteNonQuery();
    }

    #endregion

    #region Books (Sách)

    public List<Book> GetBooks(
        BookSearchField searchField = BookSearchField.All,
        string? keyword = null,
        int? topicId = null,
        string? author = null,
        int? publicationYear = null,
        BookSortMode sortMode = BookSortMode.AlphabeticalAsc)
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();

        var sql = new StringBuilder("""
            SELECT s.Id, s.TuaDe, s.TacGia, s.NamXuatBan, s.NhaXuatBan, s.Isbn, s.SoTrang,
                   s.ViTriKe, s.GhiChu, s.ChuDeId, cd.TenChuDe, cd.MauSac, s.NguonGoc, s.NgayTao,
                   mt.LoaiGiaoDich AS ActiveLoanDirection,
                   mt.NguoiLienQuan AS ActiveLoanPerson,
                   mt.HanTra AS ActiveLoanDueDate
            FROM Sach s
            INNER JOIN ChuDe cd ON cd.Id = s.ChuDeId
            LEFT JOIN MuonTraSach mt ON mt.SachId = s.Id AND mt.NgayTraThucTe IS NULL
            WHERE 1 = 1
            """);
        sql.AppendLine();

        if (topicId.HasValue && topicId.Value > 0)
        {
            sql.AppendLine("AND s.ChuDeId = @topicId");
            cmd.Parameters.AddWithValue("@topicId", topicId.Value);
        }

        if (!string.IsNullOrWhiteSpace(author))
        {
            sql.AppendLine("AND s.TacGia = @author COLLATE VI_VN");
            cmd.Parameters.AddWithValue("@author", author.Trim());
        }

        if (publicationYear.HasValue)
        {
            sql.AppendLine("AND s.NamXuatBan = @pubYear");
            cmd.Parameters.AddWithValue("@pubYear", publicationYear.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            string kwRaw = keyword.Trim();
            string kwNorm = VietnameseTextHelper.NormalizeForSearch(kwRaw);
            cmd.Parameters.AddWithValue("@kwRaw", kwRaw);
            cmd.Parameters.AddWithValue("@kwNorm", kwNorm);

            sql.AppendLine(searchField switch
            {
                BookSearchField.Title => "AND VN_NORM(s.TuaDe) LIKE '%' || @kwNorm || '%'",
                BookSearchField.Author => "AND VN_NORM(s.TacGia) LIKE '%' || @kwNorm || '%'",
                BookSearchField.PublicationYear => "AND CAST(COALESCE(s.NamXuatBan, '') AS TEXT) LIKE '%' || @kwRaw || '%'",
                BookSearchField.Topic => "AND VN_NORM(cd.TenChuDe) LIKE '%' || @kwNorm || '%'",
                _ => """
                     AND (
                         VN_NORM(s.TuaDe) LIKE '%' || @kwNorm || '%'
                         OR VN_NORM(s.TacGia) LIKE '%' || @kwNorm || '%'
                         OR CAST(COALESCE(s.NamXuatBan, '') AS TEXT) LIKE '%' || @kwRaw || '%'
                         OR VN_NORM(cd.TenChuDe) LIKE '%' || @kwNorm || '%'
                     )
                     """
            });
        }

        sql.AppendLine(sortMode switch
        {
            BookSortMode.AlphabeticalDesc => "ORDER BY s.TuaDe COLLATE VI_VN DESC, s.Id ASC;",
            BookSortMode.TopicThenTitle => "ORDER BY cd.TenChuDe COLLATE VI_VN ASC, s.TuaDe COLLATE VI_VN ASC;",
            BookSortMode.AuthorThenTitle => "ORDER BY s.TacGia COLLATE VI_VN ASC, s.TuaDe COLLATE VI_VN ASC;",
            BookSortMode.YearDesc => "ORDER BY COALESCE(s.NamXuatBan, 0) DESC, s.TuaDe COLLATE VI_VN ASC;",
            _ => "ORDER BY s.TuaDe COLLATE VI_VN ASC, s.Id ASC;"
        });

        cmd.CommandText = sql.ToString();

        var books = new List<Book>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            books.Add(ReadBook(reader));
        }
        return books;
    }

    public Book? GetBookById(int id)
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT s.Id, s.TuaDe, s.TacGia, s.NamXuatBan, s.NhaXuatBan, s.Isbn, s.SoTrang,
                   s.ViTriKe, s.GhiChu, s.ChuDeId, cd.TenChuDe, cd.MauSac, s.NguonGoc, s.NgayTao,
                   mt.LoaiGiaoDich AS ActiveLoanDirection,
                   mt.NguoiLienQuan AS ActiveLoanPerson,
                   mt.HanTra AS ActiveLoanDueDate
            FROM Sach s
            INNER JOIN ChuDe cd ON cd.Id = s.ChuDeId
            LEFT JOIN MuonTraSach mt ON mt.SachId = s.Id AND mt.NgayTraThucTe IS NULL
            WHERE s.Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", id);

        using SqliteDataReader reader = cmd.ExecuteReader();
        return reader.Read() ? ReadBook(reader) : null;
    }

    public int AddBook(Book book)
    {
        ValidateBook(book);

        using SqliteConnection conn = _database.OpenConnection();
        EnsureTopicExists(conn, book.TopicId);

        return InsertBookInternal(conn, transaction: null, book);
    }

    public void UpdateBook(Book book)
    {
        ValidateBook(book);

        using SqliteConnection conn = _database.OpenConnection();
        EnsureBookExists(conn, book.Id);
        EnsureTopicExists(conn, book.TopicId);

        // Kiểm tra tương thích giữa nguồn gốc sách và giao dịch đang diễn ra (nếu có).
        using (var activeLoanCmd = conn.CreateCommand())
        {
            activeLoanCmd.CommandText = """
                SELECT LoaiGiaoDich
                FROM MuonTraSach
                WHERE SachId = @bookId AND NgayTraThucTe IS NULL
                LIMIT 1;
                """;
            activeLoanCmd.Parameters.AddWithValue("@bookId", book.Id);
            object? dirObj = activeLoanCmd.ExecuteScalar();
            if (dirObj != null && dirObj != DBNull.Value)
            {
                var activeDir = (LoanDirection)Convert.ToInt32(dirObj);
                if (activeDir == LoanDirection.LentOut && book.Ownership == BookOwnership.BorrowedFromOther)
                {
                    throw new InvalidOperationException(
                        "Không thể đổi sang 'Sách đi mượn' khi cuốn sách đang ở trạng thái cho người khác mượn.");
                }
                if (activeDir == LoanDirection.BorrowedIn && book.Ownership == BookOwnership.Personal)
                {
                    throw new InvalidOperationException(
                        "Không thể đổi sang 'Sách của tôi' khi cuốn sách đang ở trạng thái mượn của người khác.");
                }
            }
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Sach
            SET TuaDe = @title,
                TacGia = @author,
                NamXuatBan = @year,
                NhaXuatBan = @publisher,
                Isbn = @isbn,
                SoTrang = @pages,
                ViTriKe = @shelf,
                GhiChu = @notes,
                ChuDeId = @topicId,
                NguonGoc = @ownership
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", book.Id);
        BindBookParameters(cmd, book);
        cmd.ExecuteNonQuery();
    }

    public void DeleteBook(int id)
    {
        using SqliteConnection conn = _database.OpenConnection();
        EnsureBookExists(conn, id);

        using (var activeCmd = conn.CreateCommand())
        {
            activeCmd.CommandText = "SELECT COUNT(*) FROM MuonTraSach WHERE SachId = @id AND NgayTraThucTe IS NULL;";
            activeCmd.Parameters.AddWithValue("@id", id);
            long activeCount = Convert.ToInt64(activeCmd.ExecuteScalar());
            if (activeCount > 0)
            {
                throw new InvalidOperationException(
                    "Không thể xóa sách đang được cho mượn hoặc đang mượn của người khác. Vui lòng đánh dấu đã trả trước.");
            }
        }

        using SqliteTransaction tx = conn.BeginTransaction();
        using (var delHistory = conn.CreateCommand())
        {
            delHistory.Transaction = tx;
            delHistory.CommandText = "DELETE FROM MuonTraSach WHERE SachId = @id;";
            delHistory.Parameters.AddWithValue("@id", id);
            delHistory.ExecuteNonQuery();
        }

        using (var delBook = conn.CreateCommand())
        {
            delBook.Transaction = tx;
            delBook.CommandText = "DELETE FROM Sach WHERE Id = @id;";
            delBook.Parameters.AddWithValue("@id", id);
            delBook.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public List<AuthorSummary> GetAuthors()
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT TacGia, COUNT(*) AS SoLuong
            FROM Sach
            GROUP BY TacGia COLLATE VI_VN
            ORDER BY TacGia COLLATE VI_VN ASC;
            """;

        var list = new List<AuthorSummary>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new AuthorSummary
            {
                AuthorName = reader.GetString(0),
                BookCount = reader.GetInt32(1)
            });
        }
        return list;
    }

    public List<int> GetPublicationYears()
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT DISTINCT NamXuatBan
            FROM Sach
            WHERE NamXuatBan IS NOT NULL
            ORDER BY NamXuatBan DESC;
            """;

        var years = new List<int>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            years.Add(reader.GetInt32(0));
        }
        return years;
    }

    #endregion

    #region Book Loans (Sách mượn & Cho mượn)

    public List<BookLoan> GetLoans(LoanFilterMode filterMode = LoanFilterMode.All, string? keyword = null)
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();

        var sql = new StringBuilder("""
            SELECT mt.Id, mt.SachId, s.TuaDe, s.TacGia, cd.TenChuDe,
                   mt.LoaiGiaoDich, mt.NguoiLienQuan, mt.SoDienThoai,
                   mt.NgayGiaoDich, mt.HanTra, mt.NgayTraThucTe, mt.GhiChu
            FROM MuonTraSach mt
            INNER JOIN Sach s ON s.Id = mt.SachId
            INNER JOIN ChuDe cd ON cd.Id = s.ChuDeId
            WHERE 1 = 1
            """);
        sql.AppendLine();

        string todayStr = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        switch (filterMode)
        {
            case LoanFilterMode.ActiveLentOut:
                sql.AppendLine("AND mt.LoaiGiaoDich = 0 AND mt.NgayTraThucTe IS NULL");
                break;
            case LoanFilterMode.ActiveBorrowedIn:
                sql.AppendLine("AND mt.LoaiGiaoDich = 1 AND mt.NgayTraThucTe IS NULL");
                break;
            case LoanFilterMode.AllLentOut:
                sql.AppendLine("AND mt.LoaiGiaoDich = 0");
                break;
            case LoanFilterMode.AllBorrowedIn:
                sql.AppendLine("AND mt.LoaiGiaoDich = 1");
                break;
            case LoanFilterMode.Overdue:
                sql.AppendLine("AND mt.NgayTraThucTe IS NULL AND mt.HanTra IS NOT NULL AND mt.HanTra < @today");
                cmd.Parameters.AddWithValue("@today", todayStr);
                break;
            case LoanFilterMode.Returned:
                sql.AppendLine("AND mt.NgayTraThucTe IS NOT NULL");
                break;
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            string kwNorm = VietnameseTextHelper.NormalizeForSearch(keyword);
            cmd.Parameters.AddWithValue("@kwNorm", kwNorm);
            sql.AppendLine("""
                AND (
                    VN_NORM(s.TuaDe) LIKE '%' || @kwNorm || '%'
                    OR VN_NORM(s.TacGia) LIKE '%' || @kwNorm || '%'
                    OR VN_NORM(mt.NguoiLienQuan) LIKE '%' || @kwNorm || '%'
                    OR VN_NORM(cd.TenChuDe) LIKE '%' || @kwNorm || '%'
                )
                """);
        }

        sql.AppendLine("""
            ORDER BY
                CASE WHEN mt.NgayTraThucTe IS NULL THEN 0 ELSE 1 END ASC,
                mt.NgayGiaoDich DESC,
                mt.Id DESC;
            """);

        cmd.CommandText = sql.ToString();

        var result = new List<BookLoan>();
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(ReadLoan(reader));
        }
        return result;
    }

    public BookLoan? GetLoanById(int id)
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT mt.Id, mt.SachId, s.TuaDe, s.TacGia, cd.TenChuDe,
                   mt.LoaiGiaoDich, mt.NguoiLienQuan, mt.SoDienThoai,
                   mt.NgayGiaoDich, mt.HanTra, mt.NgayTraThucTe, mt.GhiChu
            FROM MuonTraSach mt
            INNER JOIN Sach s ON s.Id = mt.SachId
            INNER JOIN ChuDe cd ON cd.Id = s.ChuDeId
            WHERE mt.Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", id);

        using SqliteDataReader reader = cmd.ExecuteReader();
        return reader.Read() ? ReadLoan(reader) : null;
    }

    public int AddLoan(BookLoan loan)
    {
        ValidateLoan(loan);

        using SqliteConnection conn = _database.OpenConnection();
        BookOwnership ownership = GetBookOwnershipOrThrow(conn, loan.BookId);
        ValidateLoanCompatibility(ownership, loan.Direction);

        if (!loan.ReturnDate.HasValue)
        {
            EnsureNoActiveLoan(conn, loan.BookId, excludeLoanId: null);
        }

        return InsertLoanInternal(conn, transaction: null, loan);
    }

    /// <summary>
    /// Thêm đồng thời một cuốn sách mượn từ người khác và giao dịch mượn sách tương ứng trong 1 transaction.
    /// </summary>
    public (int BookId, int LoanId) AddBorrowedBookWithLoan(Book book, BookLoan loan)
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(loan);

        book.Ownership = BookOwnership.BorrowedFromOther;
        loan.Direction = LoanDirection.BorrowedIn;
        ValidateBook(book);
        ValidateLoan(loan);

        using SqliteConnection conn = _database.OpenConnection();
        EnsureTopicExists(conn, book.TopicId);

        using SqliteTransaction tx = conn.BeginTransaction();
        int bookId = InsertBookInternal(conn, tx, book);
        loan.BookId = bookId;
        int loanId = InsertLoanInternal(conn, tx, loan);
        tx.Commit();

        return (bookId, loanId);
    }

    public void UpdateLoan(BookLoan loan)
    {
        ValidateLoan(loan);

        using SqliteConnection conn = _database.OpenConnection();
        EnsureLoanExists(conn, loan.Id);
        BookOwnership ownership = GetBookOwnershipOrThrow(conn, loan.BookId);
        ValidateLoanCompatibility(ownership, loan.Direction);

        if (!loan.ReturnDate.HasValue)
        {
            EnsureNoActiveLoan(conn, loan.BookId, excludeLoanId: loan.Id);
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE MuonTraSach
            SET SachId = @bookId,
                LoaiGiaoDich = @dir,
                NguoiLienQuan = @person,
                SoDienThoai = @phone,
                NgayGiaoDich = @loanDate,
                HanTra = @dueDate,
                NgayTraThucTe = @returnDate,
                GhiChu = @notes
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", loan.Id);
        BindLoanParameters(cmd, loan);
        cmd.ExecuteNonQuery();
    }

    public void MarkLoanReturned(int loanId, DateTime? returnDate = null)
    {
        DateTime actualReturn = (returnDate ?? DateTime.Today).Date;

        using SqliteConnection conn = _database.OpenConnection();
        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT NgayGiaoDich, NgayTraThucTe FROM MuonTraSach WHERE Id = @id;";
        checkCmd.Parameters.AddWithValue("@id", loanId);

        using SqliteDataReader reader = checkCmd.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("Không tìm thấy thông tin giao dịch mượn/cho mượn.");

        DateTime loanDate = ParseDate(reader.GetString(0));
        if (!reader.IsDBNull(1))
            throw new InvalidOperationException("Giao dịch này đã được đánh dấu trả trước đó.");

        if (actualReturn < loanDate.Date)
            throw new ArgumentException("Ngày trả thực tế không được nhỏ hơn ngày mượn/cho mượn.");

        reader.Close();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE MuonTraSach SET NgayTraThucTe = @returnDate WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", loanId);
        cmd.Parameters.AddWithValue("@returnDate", actualReturn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
    }

    public void DeleteLoan(int id)
    {
        using SqliteConnection conn = _database.OpenConnection();
        EnsureLoanExists(conn, id);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM MuonTraSach WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    #endregion

    #region Statistics

    public LibraryStatistics GetStatistics()
    {
        using SqliteConnection conn = _database.OpenConnection();
        using var cmd = conn.CreateCommand();
        string todayStr = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        cmd.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM ChuDe),
                (SELECT COUNT(*) FROM Sach),
                (SELECT COUNT(DISTINCT TacGia COLLATE VI_VN) FROM Sach),
                (SELECT COUNT(*) FROM MuonTraSach WHERE LoaiGiaoDich = 0 AND NgayTraThucTe IS NULL),
                (SELECT COUNT(*) FROM MuonTraSach WHERE LoaiGiaoDich = 1 AND NgayTraThucTe IS NULL),
                (SELECT COUNT(*) FROM MuonTraSach WHERE NgayTraThucTe IS NULL AND HanTra IS NOT NULL AND HanTra < @today);
            """;
        cmd.Parameters.AddWithValue("@today", todayStr);

        using SqliteDataReader reader = cmd.ExecuteReader();
        reader.Read();
        return new LibraryStatistics
        {
            TotalTopics = reader.GetInt32(0),
            TotalBooks = reader.GetInt32(1),
            TotalAuthors = reader.GetInt32(2),
            ActiveLentOutCount = reader.GetInt32(3),
            ActiveBorrowedInCount = reader.GetInt32(4),
            OverdueCount = reader.GetInt32(5)
        };
    }

    #endregion

    #region Validation & Mapping Helpers

    private static void ValidateBook(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        if (string.IsNullOrWhiteSpace(book.Title))
            throw new ArgumentException("Tựa đề sách không được để trống.");

        if (string.IsNullOrWhiteSpace(book.Author))
            throw new ArgumentException("Tên tác giả không được để trống.");

        if (book.TopicId <= 0)
            throw new ArgumentException("Vui lòng chọn chủ đề cho cuốn sách.");

        if (book.PublicationYear.HasValue)
        {
            int maxYear = DateTime.Today.Year + 1;
            if (book.PublicationYear.Value < 1000 || book.PublicationYear.Value > maxYear)
                throw new ArgumentException($"Năm xuất bản phải nằm trong khoảng 1000 đến {maxYear}.");
        }

        if (book.PageCount.HasValue && book.PageCount.Value <= 0)
            throw new ArgumentException("Số trang phải lớn hơn 0.");
    }

    private static void ValidateLoan(BookLoan loan)
    {
        ArgumentNullException.ThrowIfNull(loan);

        if (string.IsNullOrWhiteSpace(loan.PersonName))
            throw new ArgumentException("Tên người mượn / người cho mượn không được để trống.");

        if (loan.DueDate.HasValue && loan.DueDate.Value.Date < loan.LoanDate.Date)
            throw new ArgumentException("Hạn trả không được nhỏ hơn ngày giao dịch.");

        if (loan.ReturnDate.HasValue && loan.ReturnDate.Value.Date < loan.LoanDate.Date)
            throw new ArgumentException("Ngày trả thực tế không được nhỏ hơn ngày giao dịch.");
    }

    private static void ValidateLoanCompatibility(BookOwnership ownership, LoanDirection direction)
    {
        if (direction == LoanDirection.LentOut && ownership == BookOwnership.BorrowedFromOther)
        {
            throw new InvalidOperationException(
                "Không thể cho người khác mượn cuốn sách đang thuộc nguồn 'Sách mượn của người khác'.");
        }
    }

    private static int InsertBookInternal(SqliteConnection conn, SqliteTransaction? transaction, Book book)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO Sach (TuaDe, TacGia, NamXuatBan, NhaXuatBan, Isbn, SoTrang, ViTriKe, GhiChu, ChuDeId, NguonGoc, NgayTao)
            VALUES (@title, @author, @year, @publisher, @isbn, @pages, @shelf, @notes, @topicId, @ownership, @createdAt);
            SELECT last_insert_rowid();
            """;
        BindBookParameters(cmd, book);
        cmd.Parameters.AddWithValue("@createdAt", DateTime.Now.ToString("O"));

        int newId = Convert.ToInt32(cmd.ExecuteScalar());
        book.Id = newId;
        return newId;
    }

    private static void BindBookParameters(SqliteCommand cmd, Book book)
    {
        cmd.Parameters.AddWithValue("@title", book.Title.Trim());
        cmd.Parameters.AddWithValue("@author", book.Author.Trim());
        cmd.Parameters.AddWithValue("@year", book.PublicationYear.HasValue ? book.PublicationYear.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@publisher", book.Publisher?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@isbn", book.Isbn?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@pages", book.PageCount.HasValue ? book.PageCount.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("@shelf", book.ShelfLocation?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@notes", book.Notes?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@topicId", book.TopicId);
        cmd.Parameters.AddWithValue("@ownership", (int)book.Ownership);
    }

    private static int InsertLoanInternal(SqliteConnection conn, SqliteTransaction? transaction, BookLoan loan)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO MuonTraSach (SachId, LoaiGiaoDich, NguoiLienQuan, SoDienThoai, NgayGiaoDich, HanTra, NgayTraThucTe, GhiChu)
            VALUES (@bookId, @dir, @person, @phone, @loanDate, @dueDate, @returnDate, @notes);
            SELECT last_insert_rowid();
            """;
        BindLoanParameters(cmd, loan);

        int newId = Convert.ToInt32(cmd.ExecuteScalar());
        loan.Id = newId;
        return newId;
    }

    private static void BindLoanParameters(SqliteCommand cmd, BookLoan loan)
    {
        cmd.Parameters.AddWithValue("@bookId", loan.BookId);
        cmd.Parameters.AddWithValue("@dir", (int)loan.Direction);
        cmd.Parameters.AddWithValue("@person", loan.PersonName.Trim());
        cmd.Parameters.AddWithValue("@phone", loan.PhoneNumber?.Trim() ?? string.Empty);
        cmd.Parameters.AddWithValue("@loanDate", loan.LoanDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("@dueDate", loan.DueDate.HasValue ? loan.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
        cmd.Parameters.AddWithValue("@returnDate", loan.ReturnDate.HasValue ? loan.ReturnDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
        cmd.Parameters.AddWithValue("@notes", loan.Notes?.Trim() ?? string.Empty);
    }

    private static void EnsureTopicExists(SqliteConnection conn, int topicId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM ChuDe WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", topicId);
        if (Convert.ToInt64(cmd.ExecuteScalar()) == 0)
            throw new InvalidOperationException("Chủ đề được chọn không tồn tại.");
    }

    private static void EnsureTopicNameUnique(SqliteConnection conn, string name, int? excludeId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = excludeId.HasValue
            ? "SELECT COUNT(*) FROM ChuDe WHERE TenChuDe = @name COLLATE VI_VN AND Id <> @id;"
            : "SELECT COUNT(*) FROM ChuDe WHERE TenChuDe = @name COLLATE VI_VN;";
        cmd.Parameters.AddWithValue("@name", name);
        if (excludeId.HasValue)
            cmd.Parameters.AddWithValue("@id", excludeId.Value);

        if (Convert.ToInt64(cmd.ExecuteScalar()) > 0)
            throw new InvalidOperationException($"Chủ đề '{name}' đã tồn tại.");
    }

    private static void EnsureBookExists(SqliteConnection conn, int bookId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Sach WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", bookId);
        if (Convert.ToInt64(cmd.ExecuteScalar()) == 0)
            throw new InvalidOperationException("Cuốn sách không tồn tại.");
    }

    private static BookOwnership GetBookOwnershipOrThrow(SqliteConnection conn, int bookId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT NguonGoc FROM Sach WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", bookId);
        object? result = cmd.ExecuteScalar();
        if (result == null || result == DBNull.Value)
            throw new InvalidOperationException("Cuốn sách được chọn không tồn tại.");

        return (BookOwnership)Convert.ToInt32(result);
    }

    private static void EnsureLoanExists(SqliteConnection conn, int loanId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM MuonTraSach WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", loanId);
        if (Convert.ToInt64(cmd.ExecuteScalar()) == 0)
            throw new InvalidOperationException("Giao dịch mượn/cho mượn không tồn tại.");
    }

    private static void EnsureNoActiveLoan(SqliteConnection conn, int bookId, int? excludeLoanId)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = excludeLoanId.HasValue
            ? "SELECT COUNT(*) FROM MuonTraSach WHERE SachId = @bookId AND NgayTraThucTe IS NULL AND Id <> @excludeId;"
            : "SELECT COUNT(*) FROM MuonTraSach WHERE SachId = @bookId AND NgayTraThucTe IS NULL;";
        cmd.Parameters.AddWithValue("@bookId", bookId);
        if (excludeLoanId.HasValue)
            cmd.Parameters.AddWithValue("@excludeId", excludeLoanId.Value);

        if (Convert.ToInt64(cmd.ExecuteScalar()) > 0)
            throw new InvalidOperationException("Cuốn sách này hiện đang ở trạng thái chưa trả trong một giao dịch khác.");
    }

    private static Topic ReadTopic(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0),
        Name = reader.GetString(1),
        Description = reader.GetString(2),
        AccentColor = reader.GetString(3),
        CreatedAt = DateTime.TryParse(reader.GetString(4), out DateTime dt) ? dt : DateTime.Now,
        BookCount = reader.GetInt32(5)
    };

    private static Book ReadBook(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0),
        Title = reader.GetString(1),
        Author = reader.GetString(2),
        PublicationYear = reader.IsDBNull(3) ? null : reader.GetInt32(3),
        Publisher = reader.GetString(4),
        Isbn = reader.GetString(5),
        PageCount = reader.IsDBNull(6) ? null : reader.GetInt32(6),
        ShelfLocation = reader.GetString(7),
        Notes = reader.GetString(8),
        TopicId = reader.GetInt32(9),
        TopicName = reader.GetString(10),
        TopicColor = reader.GetString(11),
        Ownership = (BookOwnership)reader.GetInt32(12),
        CreatedAt = DateTime.TryParse(reader.GetString(13), out DateTime dt) ? dt : DateTime.Now,
        ActiveLoanDirection = reader.IsDBNull(14) ? null : (LoanDirection)reader.GetInt32(14),
        ActiveLoanPerson = reader.IsDBNull(15) ? null : reader.GetString(15),
        ActiveLoanDueDate = reader.IsDBNull(16) ? null : ParseDate(reader.GetString(16))
    };

    private static BookLoan ReadLoan(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0),
        BookId = reader.GetInt32(1),
        BookTitle = reader.GetString(2),
        BookAuthor = reader.GetString(3),
        TopicName = reader.GetString(4),
        Direction = (LoanDirection)reader.GetInt32(5),
        PersonName = reader.GetString(6),
        PhoneNumber = reader.GetString(7),
        LoanDate = ParseDate(reader.GetString(8)),
        DueDate = reader.IsDBNull(9) ? null : ParseDate(reader.GetString(9)),
        ReturnDate = reader.IsDBNull(10) ? null : ParseDate(reader.GetString(10)),
        Notes = reader.GetString(11)
    };

    private static DateTime ParseDate(string text)
    {
        return DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    #endregion
}
