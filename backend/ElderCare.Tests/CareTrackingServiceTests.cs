using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Tests;

/// <summary>CR-030 medicine schedules / doses / adherence and CR-031 arrival rules, at service level (fixed clock).</summary>
public class CareTrackingServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    // 10 Dec 2026 04:00 UTC = 09:30 IST = 08:00 GST
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 10, 4, 0, 0, TimeSpan.Zero));
    private readonly MedicineService _meds;
    private readonly ArrivalService _arrivals;
    private readonly BookingService _bookings;
    private readonly User _pune, _dubai, _family, _otherFamily, _parent, _caregiver, _otherCaregiver, _admin;
    private readonly ServiceOffering _bath;
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];

    public CareTrackingServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 500, PriceAed = 129 };
        _pune = new User { FullName = "Kamala", Email = "k@x.com", Phone = "9000000002", Role = UserRole.Elder, Country = Country.India,
            AddressLine = "1 Road", Locality = "Camp", City = "Pune", Pincode = "411001" };
        _dubai = new User { FullName = "Mariam", Email = "m@x.com", Role = UserRole.Elder, Country = Country.UAE, AddressLine = "Villa", Locality = "Barsha", City = "Dubai" };
        _family = new User { FullName = "Omar", Email = "f@x.com", Phone = "+971 50 000 0004", Role = UserRole.Family, Country = Country.UAE };
        _otherFamily = new User { FullName = "Other", Email = "o@x.com", Role = UserRole.Family, Country = Country.UAE };
        _caregiver = new User { FullName = "Anita", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _otherCaregiver = new User { FullName = "Bina", Email = "c2@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _admin = new User { FullName = "Admin", Email = "a@x.com", Role = UserRole.Admin };
        _db.AddRange(_bath, _pune, _dubai, _family, _otherFamily, _caregiver, _otherCaregiver, _admin);
        _db.SaveChanges();
        _parent = new User { FullName = "Shabana", Email = "", Role = UserRole.Elder, Country = Country.India, ManagedByUserId = _family.Id,
            AddressLine = "Flat 3B", Locality = "Kothrud", City = "Pune", Pincode = "411038" };
        _db.Add(_parent);
        _db.SaveChanges();
        _meds = new MedicineService(_db, _clock, new MedicineSettings(120));
        _arrivals = new ArrivalService(_db, _clock, new ArrivalPhotoSettings(100_000, 30, 60));
        _bookings = new BookingService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private void At(int month, int day, int hour, int minute) => _clock.Now = new DateTimeOffset(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    /// <summary>A twice-daily medicine that has existed for a while (so all of today's slots count).</summary>
    private async Task<MedicineDto> Metformin(User elder, string start = "2026-12-01")
    {
        var m = await _meds.CreateAsync(elder.Id, new UpsertMedicineRequest("Metformin", "1 tablet 500 mg", ["20:00", "8:00"], WithFood.AfterFood, start, null, null, null));
        await _db.Medicines.Where(x => x.Id == m.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedAt, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)));
        return m;
    }

    private static string StatusAt(TodayDosesDto t, string time) => t.Doses.Single(d => d.Time == time).Status;

    // ---------- CR-030 ----------

    [Fact]
    public async Task TodaysDoses_InIst()
    {
        var m = await Metformin(_pune);
        Assert.Equal(new[] { "08:00", "20:00" }, m.Times); // normalised and sorted
        var today = await _meds.TodayAsync(_pune.Id); // 09:30 IST
        Assert.Equal(("2026-12-10", "IST"), (today.LocalDate, today.Zone));
        Assert.Equal(new DateTime(2026, 12, 10, 2, 30, 0), today.Doses[0].DueAt); // 08:00 IST
        Assert.Equal(("Due", "Upcoming"), (StatusAt(today, "08:00"), StatusAt(today, "20:00")));
        Assert.Equal("08:00", today.Next!.Time);
    }

    [Fact]
    public async Task TodaysDoses_InGst()
    {
        await Metformin(_dubai);
        At(12, 10, 3, 59); // 07:59 GST
        Assert.Equal("Upcoming", StatusAt(await _meds.TodayAsync(_dubai.Id), "08:00"));
        At(12, 10, 4, 0); // 08:00 GST
        var t = await _meds.TodayAsync(_dubai.Id);
        Assert.Equal(("Due", "GST"), (StatusAt(t, "08:00"), t.Zone));
    }

    [Fact]
    public async Task MissedAfterTwoHours_UnlessTaken()
    {
        var m = await Metformin(_pune);
        At(12, 10, 4, 29); // 09:59 IST
        Assert.Equal("Due", StatusAt(await _meds.TodayAsync(_pune.Id), "08:00"));
        At(12, 10, 4, 30); // 10:00 IST: two hours after 08:00
        Assert.Equal("Missed", StatusAt(await _meds.TodayAsync(_pune.Id), "08:00"));
        Assert.Contains(await _meds.MissedTodayAsync(), x => x.ElderId == _pune.Id);

        var taken = await _meds.MarkTakenAsync(_pune.Id, m.Id, "08:00", _pune.Id, UserRole.Elder); // late, but taken
        var dose = taken.Doses.Single(d => d.Time == "08:00");
        Assert.Equal(("Taken", "Kamala", "Elder"), (dose.Status, dose.MarkedByName, dose.MarkedByRole));
        Assert.DoesNotContain(await _meds.MissedTodayAsync(), x => x.ElderId == _pune.Id);
        await _meds.MarkTakenAsync(_pune.Id, m.Id, "08:00", _pune.Id, UserRole.Elder); // idempotent
        Assert.Equal(1, await _db.MedicineDoses.CountAsync());
    }

    [Fact]
    public async Task Marking_OnlyScheduledSlots_AndOnlyTheElderOwnMedicine()
    {
        var m = await Metformin(_pune);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => _meds.MarkTakenAsync(_pune.Id, m.Id, "09:00", _pune.Id, UserRole.Elder))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() => _meds.MarkTakenAsync(_dubai.Id, m.Id, "08:00", _dubai.Id, UserRole.Elder))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() =>
            _meds.UpdateAsync(_dubai.Id, m.Id, new UpsertMedicineRequest("X", null, ["08:00"], null, null, null, null, null)))).StatusCode);
        // Validation
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() =>
            _meds.CreateAsync(_pune.Id, new UpsertMedicineRequest("X", null, ["25:00"], null, null, null, null, null)))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() =>
            _meds.CreateAsync(_pune.Id, new UpsertMedicineRequest("X", null, ["08:00"], null, "2026-12-10", "2026-12-09", null, null)))).StatusCode);
    }

    [Fact]
    public async Task NewMedicine_DoesNotMakeEarlierSlotsMissed_AndEndDatesAreRespected()
    {
        At(12, 10, 9, 30); // 15:00 IST
        var m = await _meds.CreateAsync(_pune.Id, new UpsertMedicineRequest("Vitamin D", null, ["08:00", "20:00"], null, null, "2026-12-11", null, null));
        var today = await _meds.TodayAsync(_pune.Id);
        Assert.Equal(new[] { "20:00" }, today.Doses.Select(d => d.Time)); // 08:00 had passed when it was added
        At(12, 11, 9, 30);
        Assert.Equal(2, (await _meds.TodayAsync(_pune.Id)).Doses.Count);
        At(12, 12, 9, 30); // after the end date
        Assert.Empty((await _meds.TodayAsync(_pune.Id)).Doses);
        Assert.Equal("2026-12-10", m.StartDate);
    }

    [Fact]
    public async Task SevenDayAdherence_CountsTakenOutOfDue()
    {
        var m = await Metformin(_pune);
        At(12, 10, 18, 0); // 23:30 IST: both of today's doses are past their missed limit
        // 7 days (4..10 Dec) x 2 = 14 doses; mark 12 of them, leaving 6 Dec 20:00 and 10 Dec 08:00 missed.
        for (var day = 4; day <= 10; day++)
            foreach (var time in new[] { "08:00", "20:00" })
                if (!(day == 6 && time == "20:00") && !(day == 10 && time == "08:00"))
                    _db.MedicineDoses.Add(new MedicineDose { MedicineId = m.Id, ElderId = _pune.Id, LocalDate = $"2026-12-{day:00}", Time = time,
                        TakenAt = _clock.Now.UtcDateTime, MarkedByUserId = _pune.Id, MarkedByRole = UserRole.Elder });
        await _db.SaveChangesAsync();

        var a = await _meds.AdherenceAsync(_pune.Id);
        Assert.Equal((1, 2, 12, 14), (a.TodayTaken, a.TodayDue, a.WeekTaken, a.WeekDue));
        Assert.Equal(7, a.Days.Count);
        Assert.Equal(("2026-12-06", 1, 2), (a.Days[2].LocalDate, a.Days[2].Taken, a.Days[2].Due));

        // Switching the medicine off today removes today's doses but keeps the earlier days.
        await _meds.UpdateAsync(_pune.Id, m.Id, new UpsertMedicineRequest("Metformin", "1 tablet 500 mg", ["08:00", "20:00"], WithFood.AfterFood, null, null, null, false));
        var after = await _meds.AdherenceAsync(_pune.Id);
        Assert.Equal((0, 0, 11, 12), (after.TodayTaken, after.TodayDue, after.WeekTaken, after.WeekDue));
        Assert.Empty((await _meds.TodayAsync(_pune.Id)).Doses);
    }

    [Fact]
    public async Task Caregiver_MarksOnlyDuringTodaysAcceptedOrInProgressVisit()
    {
        var m = await Metformin(_parent);
        var today = await _bookings.CreateAsync(_parent.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddHours(2), null, null, null, null, null), _family.Id);
        var tomorrow = await _bookings.CreateAsync(_parent.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddDays(1), null, null, null, null, null), _family.Id);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _meds.ElderOfTodaysVisitAsync(today.Id, _caregiver.Id))).StatusCode);
        await _bookings.AcceptAsync(today.Id, _caregiver.Id);
        await _bookings.AcceptAsync(tomorrow.Id, _caregiver.Id);
        Assert.Equal(_parent.Id, await _meds.ElderOfTodaysVisitAsync(today.Id, _caregiver.Id));
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _meds.ElderOfTodaysVisitAsync(today.Id, _otherCaregiver.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _meds.ElderOfTodaysVisitAsync(tomorrow.Id, _caregiver.Id))).StatusCode);

        var given = await _meds.MarkTakenAsync(await _meds.ElderOfTodaysVisitAsync(today.Id, _caregiver.Id), m.Id, "08:00", _caregiver.Id, UserRole.Caregiver);
        Assert.Equal(("Anita", "Caregiver"), (given.Doses[0].MarkedByName, given.Doses[0].MarkedByRole));
    }

    // ---------- CR-031 ----------

    private async Task<Booking> AcceptedVisit(DateTime when)
    {
        var b = await _bookings.CreateAsync(_parent.Id, new CreateBookingRequest(_bath.Id, when, null, null, null, null, null), _family.Id);
        await _bookings.AcceptAsync(b.Id, _caregiver.Id);
        return b;
    }

    /// <summary>A visit 40 minutes ahead, then 15 minutes pass: the caregiver can check in now.</summary>
    private async Task<Booking> SoonVisit()
    {
        var b = await AcceptedVisit(_clock.Now.UtcDateTime.AddMinutes(40));
        _clock.Advance(TimeSpan.FromMinutes(15));
        return b;
    }

    [Fact]
    public async Task Arrival_OnlyAssignedCaregiver_InTheWindow_Once()
    {
        var b = await AcceptedVisit(_clock.Now.UtcDateTime.AddHours(2));
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _otherCaregiver.Id, Jpeg, null, null, null))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(9999, _caregiver.Id, Jpeg, null, null, null))).StatusCode);

        _clock.Now = new DateTimeOffset(b.ScheduledAt.AddMinutes(-31), TimeSpan.Zero);
        var early = await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _caregiver.Id, Jpeg, null, null, null));
        Assert.Equal((400, "You can check in from 10 Dec, 11:00 IST (30 minutes before the visit)"), (early.StatusCode, early.Message));

        _clock.Now = new DateTimeOffset(b.ScheduledAt.AddMinutes(-30), TimeSpan.Zero);
        await _arrivals.ArriveAsync(b.Id, _caregiver.Id, Png, 18.5204, 73.8567, 25);
        var saved = await _bookings.GetAsync(b.Id);
        Assert.Equal((_clock.Now.UtcDateTime, true, 18.5204), (saved.ArrivedAt, saved.HasArrivalPhoto, saved.ArrivalLatitude));
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _caregiver.Id, Jpeg, null, null, null))).StatusCode);

        // Location only for admins; the arrival time for everyone who sees the booking.
        Assert.NotNull(saved.ToDto(_admin.Id, UserRole.Admin).ArrivalLocation);
        Assert.Null(saved.ToDto(_family.Id, UserRole.Family).ArrivalLocation);
        Assert.Null(saved.ToDto(_caregiver.Id, UserRole.Caregiver).ArrivalLocation);
        Assert.Equal(saved.ArrivedAt, saved.ToDto(_family.Id, UserRole.Family).ArrivedAt);

        // Start and complete still work as before; completion records the finish time.
        await _bookings.StartAsync(b.Id, _caregiver.Id);
        await _bookings.CompleteAsync(b.Id, _caregiver.Id);
        Assert.NotNull((await _bookings.GetAsync(b.Id)).CompletedAt);
    }

    [Theory]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 0, 0 })] // GIF
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D })]              // PDF
    [InlineData(new byte[0])]
    public async Task Arrival_RejectsNonJpegPngOrEmpty(byte[] data)
    {
        var b = await SoonVisit();
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _caregiver.Id, data, null, null, null))).StatusCode);
        Assert.Null((await _bookings.GetAsync(b.Id)).ArrivedAt);
    }

    [Fact]
    public async Task Arrival_RejectsTooLargePhoto_AndHalfALocation()
    {
        var b = await SoonVisit();
        var big = new byte[100_001]; Jpeg.CopyTo(big, 0);
        Assert.Contains("too large", (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _caregiver.Id, big, null, null, null))).Message);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _caregiver.Id, Jpeg, 18.5, null, null))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.ArriveAsync(b.Id, _caregiver.Id, Jpeg, 91, 10, null))).StatusCode);
    }

    [Fact]
    public async Task ArrivalPhoto_VisibleToFamilyAdminAndTheCaregiverWhoTookIt_Only()
    {
        var b = await SoonVisit();
        await _arrivals.ArriveAsync(b.Id, _caregiver.Id, Jpeg, null, null, null);
        Assert.Equal("image/jpeg", (await _arrivals.PhotoAsync(b.Id, _family.Id, UserRole.Family)).ContentType);
        Assert.Equal(Jpeg, (await _arrivals.PhotoAsync(b.Id, _admin.Id, UserRole.Admin)).Data);
        Assert.NotNull(await _arrivals.PhotoAsync(b.Id, _caregiver.Id, UserRole.Caregiver));
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.PhotoAsync(b.Id, _otherFamily.Id, UserRole.Family))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.PhotoAsync(b.Id, _otherCaregiver.Id, UserRole.Caregiver))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.PhotoAsync(b.Id, _parent.Id, UserRole.Elder))).StatusCode);
    }

    [Fact]
    public async Task PhotoAndLocation_AreDeletedAfter30Days_ArrivalTimeKept()
    {
        var b = await SoonVisit();
        await _arrivals.ArriveAsync(b.Id, _caregiver.Id, Jpeg, 18.5, 73.8, 10);
        var arrivedAt = (await _bookings.GetAsync(b.Id)).ArrivedAt;

        _clock.Advance(TimeSpan.FromDays(30) - TimeSpan.FromMinutes(1));
        Assert.Equal(0, await _arrivals.PurgeExpiredAsync());
        Assert.NotNull(await _arrivals.PhotoAsync(b.Id, _admin.Id, UserRole.Admin));

        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(1, await _arrivals.PurgeExpiredAsync());
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() => _arrivals.PhotoAsync(b.Id, _admin.Id, UserRole.Admin))).StatusCode);
        var after = await _bookings.GetAsync(b.Id);
        Assert.Equal((false, (double?)null, (double?)null, (double?)null, arrivedAt),
            (after.HasArrivalPhoto, after.ArrivalLatitude, after.ArrivalLongitude, after.ArrivalAccuracyMeters, after.ArrivedAt));
        Assert.Equal(0, await _db.ArrivalPhotos.CountAsync());
    }
}
