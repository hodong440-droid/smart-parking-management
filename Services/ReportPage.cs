using Microsoft.EntityFrameworkCore;
using SmartParking.Models;

namespace SmartParking.Services;

public sealed record ReportPage(string Key, string Anchor, string Label, int Total, int Size, int Requested)
{
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)Size));
    public int Number => Math.Clamp(Requested, 1, Pages);
    public int Offset => (Number - 1) * Size;
    public string Range => Total == 0 ? "0 / 0" : $"{Offset + 1}–{Offset + Math.Min(Size, Total - Offset)} / {Total}";

    public static async Task<(List<ParkingSession> Rows, ReportPage Page)> Sessions(
        IQueryable<ParkingSession> query, int requested, string anchor)
    {
        var page = new ReportPage("sessionPage", anchor, "Lịch sử xe", await query.CountAsync(), 20, requested);
        var rows = await query.AsNoTracking().OrderByDescending(s => s.CheckInAt).ThenByDescending(s => s.Id)
            .Skip(page.Offset).Take(page.Size).ToListAsync();
        return (rows, page);
    }
}
