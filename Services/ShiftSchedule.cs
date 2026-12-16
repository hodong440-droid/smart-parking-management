namespace SmartParking.Services;

public record ShiftWindow(string Code, string Label, DateTime OperationalDate, DateTime Start, DateTime End)
{
    public bool Contains(DateTime localTime) => localTime >= Start && localTime < End;
}

public record HandoverCar(long Id, string Plate, DateTime Entry, DateTime? Exit);
public record Handover(DateTime At, List<HandoverCar> Cars);

public static class ShiftSchedule
{
    public const string Morning = "MORNING";
    public const string Afternoon = "AFTERNOON";
    public const string Night = "NIGHT";

    public const string MorningLabel = "Sáng (06:00 - 14:00)";
    public const string AfternoonLabel = "Chiều (14:00 - 22:00)";
    public const string NightLabel = "Tối (22:00 - 06:00)";

    public static readonly string[] AllowedLabels = [MorningLabel, AfternoonLabel, NightLabel];

    public static string NormalizeLabel(string? shift) =>
        AllowedLabels.FirstOrDefault(s => string.Equals(s, shift?.Trim(), StringComparison.Ordinal)) ?? MorningLabel;

    public static List<Handover> Handovers(ShiftWindow current, IEnumerable<HandoverCar> cars) =>
        Enumerable.Range(0,3).Select(i => current.Start.AddHours(-8*i))
            .Select(at => new Handover(at, cars.Where(c => c.Entry < at && (c.Exit == null || c.Exit > at)).ToList()))
            .ToList();

    public static ShiftWindow At(DateTime localTime)
    {
        var d = localTime.Date;
        if (localTime.Hour is >= 6 and < 14)
            return new ShiftWindow(Morning, MorningLabel, d, d.AddHours(6), d.AddHours(14));
        if (localTime.Hour is >= 14 and < 22)
            return new ShiftWindow(Afternoon, AfternoonLabel, d, d.AddHours(14), d.AddHours(22));
        var opDate = localTime.Hour >= 22 ? d : d.AddDays(-1);
        return new ShiftWindow(Night, NightLabel, opDate, opDate.AddHours(22), opDate.AddDays(1).AddHours(6));
    }

    public static (ShiftWindow Morning, ShiftWindow Afternoon, ShiftWindow Night) OperationalDay(DateTime referenceLocal)
    {
        var opDate = referenceLocal.Hour < 6 ? referenceLocal.Date.AddDays(-1) : referenceLocal.Date;
        return (
            new ShiftWindow(Morning, MorningLabel, opDate, opDate.AddHours(6), opDate.AddHours(14)),
            new ShiftWindow(Afternoon, AfternoonLabel, opDate, opDate.AddHours(14), opDate.AddHours(22)),
            new ShiftWindow(Night, NightLabel, opDate, opDate.AddHours(22), opDate.AddDays(1).AddHours(6))
        );
    }
}
