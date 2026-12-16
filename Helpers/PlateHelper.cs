using System.Text.RegularExpressions;

namespace SmartParking.Helpers;

public static class PlateHelper
{
    /// <summary>
    /// Chuẩn hóa biển số xe: xóa khoảng trắng, dấu gạch ngang, dấu chấm và viết hoa toàn bộ.
    /// VD: "30a-123.45" -> "30A12345"
    /// </summary>
    public static string Normalize(string? rawPlate)
    {
        if (string.IsNullOrWhiteSpace(rawPlate))
            return string.Empty;

        var cleaned = Regex.Replace(rawPlate.Trim().ToUpperInvariant(), @"[\s\-\._]+", "");
        return Regex.Replace(cleaned, @"[^A-Z0-9]", "");
    }
}
