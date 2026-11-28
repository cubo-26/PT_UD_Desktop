using Microsoft.Data.Sqlite;
using PT_UD_Desktop_ThuVienSach.Helpers;

namespace PT_UD_Desktop_ThuVienSach.Data;

public sealed class LibraryDatabase
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public LibraryDatabase(string? databasePath = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string folder = Path.Combine(appData, "PT_UD_Desktop_ThuVienSach");
            Directory.CreateDirectory(folder);
            DatabasePath = Path.Combine(folder, "library.db");
        }
        else
        {
            string? dir = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
            DatabasePath = databasePath;
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // Đăng ký collation tiếng Việt và hàm bỏ dấu để SQLite sắp xếp & tìm kiếm chính xác.
        connection.CreateCollation("VI_VN", VietnameseTextHelper.CompareVietnamese);
        connection.CreateFunction<string?, string>("VN_NORM", VietnameseTextHelper.NormalizeForSearch);

        using var pragmaCmd = connection.CreateCommand();
        pragmaCmd.CommandText = "PRAGMA foreign_keys = ON;";
        pragmaCmd.ExecuteNonQuery();

        return connection;
    }

    public void Initialize(bool seedSampleData = true)
    {
        using SqliteConnection connection = OpenConnection();

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS AppMeta (
                    Key TEXT PRIMARY KEY,
                    Value TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS ChuDe (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    TenChuDe TEXT NOT NULL UNIQUE COLLATE VI_VN,
                    MoTa TEXT NOT NULL DEFAULT '',
                    MauSac TEXT NOT NULL DEFAULT '#2563EB',
                    NgayTao TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Sach (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    TuaDe TEXT NOT NULL COLLATE VI_VN,
                    TacGia TEXT NOT NULL COLLATE VI_VN,
                    NamXuatBan INTEGER NULL,
                    NhaXuatBan TEXT NOT NULL DEFAULT '',
                    Isbn TEXT NOT NULL DEFAULT '',
                    SoTrang INTEGER NULL,
                    ViTriKe TEXT NOT NULL DEFAULT '',
                    GhiChu TEXT NOT NULL DEFAULT '',
                    ChuDeId INTEGER NOT NULL,
                    NguonGoc INTEGER NOT NULL DEFAULT 0,
                    NgayTao TEXT NOT NULL,
                    FOREIGN KEY (ChuDeId) REFERENCES ChuDe(Id) ON DELETE RESTRICT
                );

                CREATE TABLE IF NOT EXISTS MuonTraSach (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    SachId INTEGER NOT NULL,
                    LoaiGiaoDich INTEGER NOT NULL,
                    NguoiLienQuan TEXT NOT NULL,
                    SoDienThoai TEXT NOT NULL DEFAULT '',
                    NgayGiaoDich TEXT NOT NULL,
                    HanTra TEXT NULL,
                    NgayTraThucTe TEXT NULL,
                    GhiChu TEXT NOT NULL DEFAULT '',
                    FOREIGN KEY (SachId) REFERENCES Sach(Id) ON DELETE RESTRICT
                );

                CREATE INDEX IF NOT EXISTS IX_Sach_ChuDeId ON Sach(ChuDeId);
                CREATE INDEX IF NOT EXISTS IX_Sach_TuaDe ON Sach(TuaDe);
                CREATE INDEX IF NOT EXISTS IX_Sach_TacGia ON Sach(TacGia);
                CREATE INDEX IF NOT EXISTS IX_Sach_NamXuatBan ON Sach(NamXuatBan);
                CREATE INDEX IF NOT EXISTS IX_MuonTra_SachId ON MuonTraSach(SachId);
                CREATE INDEX IF NOT EXISTS IX_MuonTra_Loai ON MuonTraSach(LoaiGiaoDich);
                """;
            cmd.ExecuteNonQuery();
        }

        if (seedSampleData)
        {
            SeedIfNeeded(connection);
        }
    }

    private static void SeedIfNeeded(SqliteConnection connection)
    {
        using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT Value FROM AppMeta WHERE Key = 'Seeded';";
            object? existing = checkCmd.ExecuteScalar();
            if (existing != null)
                return;
        }

        using (var countCmd = connection.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM ChuDe;";
            long topicCount = Convert.ToInt64(countCmd.ExecuteScalar());
            if (topicCount > 0)
            {
                MarkSeeded(connection);
                return;
            }
        }

        using SqliteTransaction tx = connection.BeginTransaction();
        string now = DateTime.Now.ToString("O");

        var topicIds = new Dictionary<string, long>();
        var sampleTopics = new (string Name, string Desc, string Color)[]
        {
            ("Công nghệ thông tin", "Lập trình, cơ sở dữ liệu, kiến trúc phần mềm và hệ thống", "#2563EB"),
            ("Văn học Việt Nam", "Tiểu thuyết, truyện ngắn, tản văn của tác giả Việt Nam", "#D97706"),
            ("Kỹ năng sống & Tâm lý", "Phát triển bản thân, tư duy và thói quen hiệu quả", "#059669"),
            ("Kinh tế & Quản trị", "Tài chính cá nhân, khởi nghiệp và quản lý", "#7C3AED"),
            ("Khoa học & Lịch sử", "Khoa học thường thức, lịch sử văn minh nhân loại", "#DC2626")
        };

        foreach ((string name, string desc, string color) in sampleTopics)
        {
            using var insertTopic = connection.CreateCommand();
            insertTopic.Transaction = tx;
            insertTopic.CommandText = """
                INSERT INTO ChuDe (TenChuDe, MoTa, MauSac, NgayTao)
                VALUES (@name, @desc, @color, @createdAt);
                SELECT last_insert_rowid();
                """;
            insertTopic.Parameters.AddWithValue("@name", name);
            insertTopic.Parameters.AddWithValue("@desc", desc);
            insertTopic.Parameters.AddWithValue("@color", color);
            insertTopic.Parameters.AddWithValue("@createdAt", now);
            topicIds[name] = Convert.ToInt64(insertTopic.ExecuteScalar());
        }

        var bookIds = new Dictionary<string, long>();
        var sampleBooks = new (string Title, string Author, int Year, string Publisher, string Shelf, string Topic, int Ownership, string Notes)[]
        {
            ("Clean Code - Mã sạch", "Robert C. Martin", 2020, "NXB Dân Trí", "Kệ A1", "Công nghệ thông tin", 0, "Bản dịch tiếng Việt, bìa mềm"),
            ("Thiết kế hệ thống hướng dữ liệu", "Martin Kleppmann", 2022, "NXB Thế Giới", "Kệ A1", "Công nghệ thông tin", 0, "Chuyên sâu về Database & Distributed Systems"),
            ("Nhập môn Cơ sở dữ liệu quan hệ", "Nguyễn Văn An", 2019, "NXB Đại học Quốc gia", "Kệ A2", "Công nghệ thông tin", 0, "Giáo trình tham khảo"),
            ("Tôi thấy hoa vàng trên cỏ xanh", "Nguyễn Nhật Ánh", 2015, "NXB Trẻ", "Kệ B1", "Văn học Việt Nam", 0, "In lần thứ 15"),
            ("Mắt biếc", "Nguyễn Nhật Ánh", 2019, "NXB Trẻ", "Kệ B1", "Văn học Việt Nam", 0, "Bản bìa cứng kỷ niệm"),
            ("Số đỏ", "Vũ Trọng Phụng", 2018, "NXB Văn Học", "Kệ B2", "Văn học Việt Nam", 0, "Tác phẩm kinh điển"),
            ("Đắc nhân tâm", "Dale Carnegie", 2021, "NXB Tổng Hợp TP.HCM", "Kệ C1", "Kỹ năng sống & Tâm lý", 0, "Sách gối đầu giường"),
            ("Thói quen nguyên tử (Atomic Habits)", "James Clear", 2021, "NXB Thế Giới", "Kệ C1", "Kỹ năng sống & Tâm lý", 1, "Mượn để đọc cuối tuần"),
            ("Tư duy nhanh và chậm", "Daniel Kahneman", 2020, "NXB Thế Giới", "Kệ C2", "Kỹ năng sống & Tâm lý", 0, "Bản dịch đầy đủ"),
            ("Nhà đầu tư thông minh", "Benjamin Graham", 2019, "NXB Thế Giới", "Kệ D1", "Kinh tế & Quản trị", 0, "Tài chính giá trị"),
            ("Sapiens: Lược sử loài người", "Yuval Noah Harari", 2020, "NXB Tri Thức", "Kệ E1", "Khoa học & Lịch sử", 1, "Mượn từ thư viện bạn"),
            ("Lược sử thời gian", "Stephen Hawking", 2018, "NXB Trẻ", "Kệ E2", "Khoa học & Lịch sử", 0, "Vật lý thiên văn phổ thông")
        };

        foreach (var b in sampleBooks)
        {
            using var insertBook = connection.CreateCommand();
            insertBook.Transaction = tx;
            insertBook.CommandText = """
                INSERT INTO Sach (TuaDe, TacGia, NamXuatBan, NhaXuatBan, Isbn, SoTrang, ViTriKe, GhiChu, ChuDeId, NguonGoc, NgayTao)
                VALUES (@title, @author, @year, @pub, '', NULL, @shelf, @notes, @topicId, @ownership, @createdAt);
                SELECT last_insert_rowid();
                """;
            insertBook.Parameters.AddWithValue("@title", b.Title);
            insertBook.Parameters.AddWithValue("@author", b.Author);
            insertBook.Parameters.AddWithValue("@year", b.Year);
            insertBook.Parameters.AddWithValue("@pub", b.Publisher);
            insertBook.Parameters.AddWithValue("@shelf", b.Shelf);
            insertBook.Parameters.AddWithValue("@notes", b.Notes);
            insertBook.Parameters.AddWithValue("@topicId", topicIds[b.Topic]);
            insertBook.Parameters.AddWithValue("@ownership", b.Ownership);
            insertBook.Parameters.AddWithValue("@createdAt", now);
            bookIds[b.Title] = Convert.ToInt64(insertBook.ExecuteScalar());
        }

        DateTime today = DateTime.Today;
        var sampleLoans = new (string BookTitle, int Direction, string Person, string Phone, DateTime LoanDate, DateTime? DueDate, DateTime? ReturnDate, string Notes)[]
        {
            ("Clean Code - Mã sạch", 0, "Trần Minh Quân", "0912345678", today.AddDays(-10), today.AddDays(10), null, "Mượn ôn thi đồ án"),
            ("Mắt biếc", 0, "Lê Thảo Vy", "0987654321", today.AddDays(-25), today.AddDays(-5), null, "Nhắc bạn trả cuối tuần này"),
            ("Đắc nhân tâm", 0, "Phạm Hoàng Nam", "0905112233", today.AddDays(-40), today.AddDays(-20), today.AddDays(-22), "Đã trả nguyên vẹn"),
            ("Thói quen nguyên tử (Atomic Habits)", 1, "Nguyễn Hải Đăng", "0933445566", today.AddDays(-7), today.AddDays(14), null, "Mượn đọc tham khảo"),
            ("Sapiens: Lược sử loài người", 1, "CLB Sách Đà Lạt", "0263382211", today.AddDays(-30), today.AddDays(-2), null, "Cần gia hạn hoặc mang trả")
        };

        foreach (var l in sampleLoans)
        {
            using var insertLoan = connection.CreateCommand();
            insertLoan.Transaction = tx;
            insertLoan.CommandText = """
                INSERT INTO MuonTraSach (SachId, LoaiGiaoDich, NguoiLienQuan, SoDienThoai, NgayGiaoDich, HanTra, NgayTraThucTe, GhiChu)
                VALUES (@bookId, @dir, @person, @phone, @loanDate, @dueDate, @returnDate, @notes);
                """;
            insertLoan.Parameters.AddWithValue("@bookId", bookIds[l.BookTitle]);
            insertLoan.Parameters.AddWithValue("@dir", l.Direction);
            insertLoan.Parameters.AddWithValue("@person", l.Person);
            insertLoan.Parameters.AddWithValue("@phone", l.Phone);
            insertLoan.Parameters.AddWithValue("@loanDate", l.LoanDate.ToString("yyyy-MM-dd"));
            insertLoan.Parameters.AddWithValue("@dueDate", l.DueDate.HasValue ? l.DueDate.Value.ToString("yyyy-MM-dd") : DBNull.Value);
            insertLoan.Parameters.AddWithValue("@returnDate", l.ReturnDate.HasValue ? l.ReturnDate.Value.ToString("yyyy-MM-dd") : DBNull.Value);
            insertLoan.Parameters.AddWithValue("@notes", l.Notes);
            insertLoan.ExecuteNonQuery();
        }

        using (var metaCmd = connection.CreateCommand())
        {
            metaCmd.Transaction = tx;
            metaCmd.CommandText = "INSERT OR REPLACE INTO AppMeta (Key, Value) VALUES ('Seeded', '1');";
            metaCmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private static void MarkSeeded(SqliteConnection connection)
    {
        using var metaCmd = connection.CreateCommand();
        metaCmd.CommandText = "INSERT OR REPLACE INTO AppMeta (Key, Value) VALUES ('Seeded', '1');";
        metaCmd.ExecuteNonQuery();
    }
}
