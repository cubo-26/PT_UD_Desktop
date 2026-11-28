using System.Globalization;
using System.Text;

namespace PT_UD_Desktop_ThuVienSach.Helpers;

public static class VietnameseTextHelper
{
    public static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");

    public static int CompareVietnamese(string? x, string? y)
    {
        return VietnameseCulture.CompareInfo.Compare(
            x ?? string.Empty,
            y ?? string.Empty,
            CompareOptions.IgnoreCase);
    }

    /// <summary>
    /// Chuẩn hóa chuỗi tiếng Việt (bỏ dấu, chuyển đ/Đ -> d, lowercase)
    /// để hỗ trợ tìm kiếm không phân biệt hoa/thường và có/không dấu.
    /// </summary>
    public static string NormalizeForSearch(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        string decomposed = input.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (char c in decomposed)
        {
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
                continue;

            char mapped = c switch
            {
                'đ' => 'd',
                'Đ' => 'd',
                _ => char.ToLower(c, VietnameseCulture)
            };
            builder.Append(mapped);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
