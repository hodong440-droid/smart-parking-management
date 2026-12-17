using SmartParking.Services;
using SmartParking.Models;

var count = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception(description);
    Console.WriteLine($"PASS {++count} · {description}");
}

var now = new DateTime(2026,12,15,9,0,0,DateTimeKind.Utc);
var lot = new ParkingLot { UsesMap=false, Capacity=20 };
for(int i=0;i<14;i++)
    lot.Sessions.Add(new ParkingSession {Status=i<12 ? SessionStatuses.Parking : SessionStatuses.Paid});
for(int i=0;i<3;i++) lot.Reservations.Add(new Reservation {ExpiresUtc=now.AddMinutes(12)});
Availability State() => Availability.For(lot,now);
var planUsage = new PlanUsage(2, 10, 2, 3);
Check(planUsage.Warning(null) == null && planUsage.Warning(new ServicePackage {
    MaxParkingLots = 2, MaxSlotsPerLot = 10, MaxStaff = 3, MaxLanes = 2 }) == null,
    "Không cảnh báo khi vừa đủ hạn mức hoặc chưa gán gói");
Check(planUsage.Warning(new ServicePackage { MaxLanes = 1, MaxStaff = 2 }) is string excess &&
    excess.Contains("2/1 làn") && excess.Contains("3/2 tài khoản") && !excess.Contains("dự kiến"),
    "Chỉ cảnh báo các tài nguyên vượt giới hạn");

Check(State() is {Free:3,Inside:14,Held:3,Verified:true}, "Ô tô đã trả phí vẫn chiếm chỗ");
var hold = lot.Reservations.First();
Check(hold.Active(now.AddMinutes(12).AddTicks(-1)) && !hold.Active(now.AddMinutes(12)), "Loại đúng tại hạn giữ");
var deadline = now.AddMinutes(12);
var late = new Reservation {ExpiresUtc=deadline};
Check(!late.TryArrive(deadline) && late.Status==Reservation.Held, "Đúng hạn không nhận xe");
Check(hold.TryArrive(deadline.AddSeconds(-1)) && hold.ExpiresUtc==deadline.AddSeconds(179), "Trước hạn 1 giây còn 3 phút đối chiếu");
Check(hold.TryArrive(deadline) && hold.ExpiresUtc==deadline.AddSeconds(179), "Gửi lại không gia hạn");
Check(new Journey(10000,400,false,0,0).Minutes==0 && !Availability.Open("08:00-09:05",now,10), "Xa 10 km hoặc gần giờ đóng không giữ chỗ");
Check(hold.Active(now.AddHours(1)), "Đã đến thì phải đối chiếu tại cổng");
hold.Status=Reservation.Used;
lot.Sessions.Add(new ParkingSession());
Check(State().Free==3, "Chuyển suất sang lượt đúng một lần");
lot.Sessions.First().Status=SessionStatuses.Completed;
Check(State().Free==4, "Xe ra trả một suất");
lot.Capacity=15;
Check(State() is {Free:0,Verified:false}, "Giảm sức chứa gây thiếu chỗ");
lot = new ParkingLot { UsesMap=true, MapRows=3, MapCols=10 };
for(int i=0;i<10;i++)
{
    lot.MapCells.Add(new ParkingMapCell {Id=100+i,Floor=1,Row=0,Col=i,
        CellType=i==0 ? MapCellTypes.Entrance : MapCellTypes.Road});
    lot.MapCells.Add(new ParkingMapCell {Id=1+i,Floor=1,Row=i==9?2:1,Col=i,CellType=MapCellTypes.Slot,
        Status=i<3 ? SlotStatuses.Occupied : i==3 ? SlotStatuses.Maintenance : SlotStatuses.Available});
}
for(int i=0;i<2;i++) lot.Reservations.Add(new Reservation {ExpiresUtc=now.AddMinutes(12)});
Check(State() is {Free:3,Unreachable:1,Verified:true}, "Loại ô bận, bảo trì, cô lập và suất giữ");
var car = new ParkingSession();
lot.Sessions.Add(car);
Check(!State().Verified, "Lượt chưa gán và ô bận không xác định cần đối chiếu");
foreach(var cell in lot.MapCells.Where(c=>c.Status==SlotStatuses.Occupied))
    lot.Sessions.Add(new ParkingSession {SlotId=cell.Id});
Check(State() is {Free:2,Verified:true}, "Xe đang tìm ô trừ một suất");
car.SlotId = State().Candidates.First().Id;
Check(State().Free==2, "Gán ô không trừ hai lần");
foreach(var (m,s,expected) in new[]{(5000,900,20),(5001,900,0),(5000,901,0),(400,120,10),(2000,301,11),(1200,720,17)})
    Check(new Journey(m,s,true,0,0).Minutes==expected,$"{m} m, {s} giây → {expected} phút");
Check(Availability.Open("22:00 - 06:00",now.Date.AddHours(1),20), "Giờ mở qua đêm");
Check(!Availability.Open("06:00 - 09:10",now,11), "Không đủ thời gian giữ trước giờ đóng");
Check(ParkingOperations.Plate("37a-123.45")=="37A12345","Chuẩn hóa biển ô tô");
Check(GuestAccess.Phone("+84 912 345 678")=="0912345678", "Chuẩn hóa điện thoại");
var price = new PricingService();
lot.UnitMinutes=60;
lot.PricePerUnit=10000;
lot.MaxDailyPrice=300000;
Check(price.CalculateTotalFee(now,now.AddDays(1),lot)==240000, "Tiền 24h thấp hơn trần");
lot.MaxDailyPrice=100000;
Check(price.CalculateTotalFee(now,now.AddMinutes(1441),lot)==110000, "Trần từng ngày cộng phần lẻ");

Check(ParkingOperations.Plate("37 a 123 45")=="37A12345", "Biển có khoảng trắng");
foreach (var invalid in new[] { "", "37A1234", "37A123456", "37AB12345", "3712345", "37A12O45", "37A@12345", "37A12.345", "37A--12345" })
{
    try { ParkingOperations.Plate(invalid); throw new Exception("Nhận biển sai " + invalid); }
    catch (ParkingRule) { Check(true, "Chặn biển sai " + invalid); }
}

// Phase 2 · ShiftSchedule 06:00 / 14:00 / 22:00 boundary tests (TC-005-3, TC-005-4)
var day = new DateTime(2026, 12, 15);
Check(ShiftSchedule.At(day.AddHours(5).AddMinutes(59).AddSeconds(59)) is { Code: ShiftSchedule.Night, OperationalDate: var od1 } && od1 == day.AddDays(-1), "05:59:59 thuộc ca đêm của ngày vận hành hôm trước");
Check(ShiftSchedule.At(day.AddHours(6)) is { Code: ShiftSchedule.Morning, OperationalDate: var od2 } && od2 == day, "Đúng 06:00 chuyển sang ca sáng, không trùng ca đêm");
Check(ShiftSchedule.At(day.AddHours(13).AddMinutes(59).AddSeconds(59)).Code == ShiftSchedule.Morning, "13:59:59 vẫn thuộc ca sáng");
Check(ShiftSchedule.At(day.AddHours(14)).Code == ShiftSchedule.Afternoon, "14:00 chuyển sang ca chiều");
Check(ShiftSchedule.At(day.AddHours(21).AddMinutes(59).AddSeconds(59)).Code == ShiftSchedule.Afternoon, "21:59:59 thuộc ca chiều");
Check(ShiftSchedule.At(day.AddHours(22)) is { Code: ShiftSchedule.Night, OperationalDate: var od3 } && od3 == day, "22:00 thuộc ca đêm cùng ngày vận hành");
var (mWin, aWin, nWin) = ShiftSchedule.OperationalDay(day.AddHours(23));
var t0559 = day.AddDays(1).AddHours(5).AddMinutes(59);
var t0600 = day.AddDays(1).AddHours(6);
Check(nWin.Contains(t0559) && !mWin.Contains(t0559) && !aWin.Contains(t0559), "05:59 sáng hôm sau nằm gọn trong ca đêm ngày vận hành trước");
Check(!nWin.Contains(t0600) && ShiftSchedule.OperationalDay(t0600).Morning.Contains(t0600), "06:00 sáng hôm sau tách sang ca sáng ngày mới, không cộng hai lần");

// Phase 3 · D01 Pricing examples (7/7), snapshot immutability, legacy policy, and 010 renewal periods
var d01Lot = new ParkingLot { GraceMinutes = 15, UnitMinutes = 60, PricePerUnit = 25000m, MaxDailyPrice = 150000m, ExitWindowMinutes = 15 };
foreach (var (delta, expectedFee, label) in new (TimeSpan, decimal, string)[]
{
    (TimeSpan.FromMinutes(15), 0m, "D01 · 15 phút → 0đ"),
    (TimeSpan.FromMinutes(15).Add(TimeSpan.FromSeconds(1)), 25000m, "D01 · 15 phút 1 giây → 25.000đ"),
    (TimeSpan.FromMinutes(65), 25000m, "D01 · 65 phút → 25.000đ"),
    (TimeSpan.FromMinutes(75), 25000m, "D01 · 75 phút → 25.000đ"),
    (TimeSpan.FromMinutes(75).Add(TimeSpan.FromSeconds(1)), 50000m, "D01 · 75 phút 1 giây → 50.000đ"),
    (TimeSpan.FromHours(24), 150000m, "D01 · 24 giờ → 150.000đ"),
    (TimeSpan.FromHours(24).Add(TimeSpan.FromMinutes(1)), 175000m, "D01 · 24 giờ 1 phút → 175.000đ")
})
{
    Check(price.CalculateTotalFee(now, now.Add(delta), d01Lot, PricingService.CurrentVersion) == expectedFee, label);
}
Check(price.CalculateTotalFee(now, now.AddMinutes(65), d01Lot, PricingService.LegacyVersion) == 50000m, "Lượt cũ trước chuyển đổi giữ cách tính cũ (65 phút → 50.000đ)");

var lockedSession = new ParkingSession
{
    CheckInAt = now,
    PricingVersion = PricingService.CurrentVersion,
    AppliedPricePerUnit = 25000m,
    AppliedUnitMinutes = 60,
    AppliedGraceMinutes = 15,
    AppliedMaxDailyPrice = 150000m,
    AppliedExitWindowMinutes = 15
};
d01Lot.PricePerUnit = 40000m;
Check(price.CalculateRemainingDue(lockedSession, d01Lot, now.AddMinutes(50)) == 25000m, "TC-008-2 · Đổi giá bãi lên 40.000đ không đổi phí lượt mới đã chốt 25.000đ");

var legacySession = new ParkingSession { CheckInAt = now, PricingVersion = PricingService.LegacyVersion, AppliedPricePerUnit = 25000m, AppliedUnitMinutes = 60, AppliedGraceMinutes = 15, AppliedMaxDailyPrice = 150000m };
Check(price.CalculateRemainingDue(legacySession, d01Lot, now.AddMinutes(65)) == 50000m, "Lượt mở trước chuyển đổi (version 0) giữ nguyên quy tắc cũ");

var expiry2027 = new DateTime(2027, 3, 15, 12, 0, 0);
Check(PricingService.CalculateRenewedExpiry(expiry2027, now, 30, 2) == new DateTime(2027, 5, 15, 12, 0, 0), "TC-010-1 · Gói còn hạn 15/03/2027 gia hạn 2 kỳ tháng → 15/05/2027");

// Giai đoạn A · giờ tại máy chủ và hạn lưu UTC.
bool Rejected(Action run)
{
    try { run(); return false; }
    catch (ParkingRule) { return true; }
}
Check(Availability.NormalizeHours("22:00-06:00")=="22:00 - 06:00","Chuẩn hóa ca qua đêm");
foreach (var invalid in new[]{"","8:00-18:00","00:00-00:00","25:00-06:00","24:00-08:00","8h tới 17h"})
    Check(Rejected(()=>Availability.NormalizeHours(invalid)), "Chặn giờ sai "+invalid);
var change = new LotTerms {Name="A",Address="B",OpenHours="24/7",UnitMinutes=60,GraceMinutes=0,ExitWindowMinutes=10,PricePerUnit=0};
var revised = new ParkingLot {Status=ParkingLotStatuses.Approved};
Check(Rejected(()=>change.Apply(revised,now)), "Giá 0 cần xác nhận");
change.ConfirmFree=true;
change.Apply(revised,now);
Check(revised.PricePerUnit==0 && revised.MaxDailyPrice==null,"Miễn phí đã xác nhận và không áp trần");
Check(Rejected(()=>LotTerms.ValidatePrice(-10,0,60,null,15)) && Rejected(()=>LotTerms.ValidatePrice(10,0,0,null,15)) &&
    Rejected(()=>LotTerms.ValidatePrice(10,0,10,-1,15)) && Rejected(()=>LotTerms.ValidatePrice(10,0,60,null,0)), "Không tự sửa giá, trần hoặc phút sai");
var closeAt=new DateTime(2026,12,16,22,0,0,DateTimeKind.Local).ToUniversalTime();
var booked=new Reservation {ExpiresUtc=closeAt.AddMinutes(2)};
revised.Reservations.Add(booked);
Check(Rejected(()=>Availability.ProtectReservations(revised,"06:00 - 22:00",closeAt.AddMinutes(-10))),"Giữ đến 22:02, chặn đóng 22:00");
Availability.ProtectReservations(revised,"06:00 - 22:02",closeAt.AddMinutes(-10));
Check(Availability.Covers("06:00 - 22:02",closeAt.ToLocalTime(),booked.ExpiresUtc.ToLocalTime()),"Được đóng đúng hạn giữ");
revised.OpenHours="06:00 - 22:00";
booked.ExpiresUtc=closeAt;
booked.TryArrive(closeAt.AddMinutes(-1));
Check(Availability.CanAdmit(revised,booked,closeAt.AddMinutes(1)) && !Availability.CanAdmit(revised,null,closeAt),"Đã đến 21:59 được xử lý 22:01, chặn vãng lai");
Check(!Availability.CanAdmit(revised,booked,closeAt.AddMinutes(2)) && booked.Active(closeAt.AddMinutes(2)),"Đúng hạn đối chiếu sau đóng cửa, vẫn giữ suất để xử lý");
revised.Status=ParkingLotStatuses.Suspended;
Check(!Availability.CanAdmit(revised,booked,closeAt.AddMinutes(1)),"Tạm khóa ưu tiên hơn thời gian đối chiếu");

var at22 = now.Date.AddHours(22);
var handover = ShiftSchedule.Handovers(ShiftSchedule.At(at22), [
    new HandoverCar(1,"37A11111",at22.AddMinutes(-1),null),
    new HandoverCar(2,"37A22222",at22,null),
    new HandoverCar(3,"37A33333",at22.AddMinutes(-1),at22),
    new HandoverCar(4,"37A44444",at22.AddMinutes(-1),at22.AddMinutes(1))
]);
Check(handover[0].Cars.Select(c=>c.Id).SequenceEqual(new long[]{1,4}), "22 giờ chỉ bàn giao xe vào trước mốc, chưa ra tại mốc");
Check(handover.Count==3 && handover[1].At.Hour==14 && handover[2].At.Hour==6, "Đúng ba mốc bàn giao liên tiếp");

revised.Status = ParkingLotStatuses.Approved;
revised.OpenHours = "24/7";
Check(Availability.CanAdmit(revised, booked, booked.ExpiresUtc.AddSeconds(-1)), "24/7 nhận trước hạn một giây");
Check(!Availability.CanAdmit(revised, booked, booked.ExpiresUtc), "24/7 chặn đúng hạn");
Check(!Availability.CanAdmit(revised, booked, booked.ExpiresUtc.AddSeconds(1)), "24/7 chặn sau hạn");
revised.OpenHours = "06:00 - 22:00";
Check(!Availability.CanAdmit(revised, booked, closeAt.AddHours(9)), "Mở lại vẫn cần đối chiếu");
var instant = new DateTimeOffset(2026,12,16,18,0,0,TimeSpan.Zero);
var vn = PlanExpiry.VietnamTime(instant);
Check(vn == new DateTime(2026,12,17,1,0,0) && vn == PlanExpiry.VietnamTime(instant.ToOffset(TimeSpan.FromHours(7))), "Cùng giờ Việt Nam từ UTC và UTC+7");
Check(PlanExpiry.At(vn.AddDays(1),vn).Label == "Còn 1 ngày", "Còn 24 giờ");
Check(PlanExpiry.At(vn.AddHours(12),vn).Label == "Còn 12 giờ 0 phút", "Còn nửa ngày");
Check(PlanExpiry.At(vn.AddMinutes(1),vn).Label == "Còn 1 phút", "Còn một phút");
Check(!PlanExpiry.At(vn.AddSeconds(1),vn).Expired, "Chưa hết hạn khi còn một giây");
Check(PlanExpiry.At(vn,vn).Expired && PlanExpiry.At(vn.AddSeconds(-1),vn).Expired, "Đúng và sau hạn");

Journey Parse(string json) => RouteService.ParseRoute(json,18.67,105.69,true);
Check(Parse("""{"code":"Ok","routes":[{"distance":5000,"duration":900}]}""").Minutes == 20, "OSRM đúng hai ngưỡng");
Check(Parse("""{"code":"Ok","routes":[{"distance":5000.1,"duration":900}]}""").Minutes == 0, "Không làm tròn xuống để giữ suất");
Check(Parse("""{"code":"Ok","routes":[{"distance":400,"duration":900.1}]}""").Minutes == 0, "Quá 900 giây");
foreach (var invalid in new[] { "<html>", "{}", """{"code":"NoRoute"}""", """{"code":"Ok","routes":[]}""",
    """{"code":"Ok","routes":[{"distance":-0.1,"duration":100}]}""", """{"code":"Ok","routes":[{"distance":100}]}""" })
    Check(Rejected(()=>Parse(invalid)), "Không cấp thời gian giữ từ dữ liệu đường đi lỗi");

var endOfMonth = new DateTime(2028,1,31,12,0,0);
Check(PricingService.CalculateRenewedExpiry(endOfMonth, now, 30, 1) == new DateTime(2028,2,29,12,0,0), "Tháng lịch năm nhuận");
Check(PricingService.CalculateRenewedExpiry(endOfMonth, now, 30, 2) == endOfMonth.AddMonths(2), "Cộng hai tháng một lần từ cuối tháng");
Check(PricingService.CalculateRenewedExpiry(now.AddDays(-1), now, 7, 2) == now.AddDays(14), "Gói đã hết hạn, hai kỳ bảy ngày");
Check(PricingService.CalculateRenewedExpiry(endOfMonth, now, 90, 1) == endOfMonth.AddDays(90), "Kỳ 90 ngày");
Check(Rejected(()=>PricingService.CalculateRenewedExpiry(now, now, 30, 0)), "Không tự đổi số kỳ sai thành một kỳ");
var quotedLot = new ParkingLot { Id=7, OwnerId=42, ServicePlanExpiresAt=now.AddDays(-1) };
var quotedPackage = new ServicePackage { PackageId=3, DurationDays=7, Price=1000 };
var planQuote = RenewalQuote.Create(quotedLot,42,quotedPackage,2,now);
planQuote.ValidateCurrent(quotedLot,quotedPackage,now.AddMinutes(4));
Check(Rejected(()=>planQuote.ValidateCurrent(quotedLot,quotedPackage,now.AddMinutes(5))), "Báo giá mới hết hiệu lực sau năm phút");
quotedLot.ServicePlanExpiresAt = now.AddMinutes(1);
var nearExpiry = RenewalQuote.Create(quotedLot,42,quotedPackage,1,now);
Check(nearExpiry.ValidUntil == now.AddMinutes(1) &&
    Rejected(()=>nearExpiry.ValidateCurrent(quotedLot,quotedPackage,now.AddMinutes(1))), "Hạn cũ đi qua trong lúc mở báo giá");
Check(Rejected(()=>RenewalQuote.Create(quotedLot,42,quotedPackage,25,now)), "Từ chối báo giá vượt 24 kỳ");
