using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Tests;

public class BookingServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    private readonly BookingService _svc;
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero));
    private readonly User _elder, _caregiver, _unverified, _otherElder;
    private readonly ServiceOffering _bath;

    public BookingServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate(); // CR-010: tests run on the real migrations
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 500, PriceAed = 129 };
        _elder = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder, AddressLine = "Home", Locality = "Kothrud", City = "Pune", Pincode = "411038", Phone = "9000000002" };
        _otherElder = new User { FullName = "E2", Email = "e2@x.com", Role = UserRole.Elder, AddressLine = "Home2", Locality = "Baner", City = "Pune", Pincode = "411045" };
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _unverified = new User { FullName = "U", Email = "u@x.com", Role = UserRole.Caregiver, Skills = "Bathing" };
        _db.AddRange(_bath, _elder, _otherElder, _caregiver, _unverified);
        _db.SaveChanges();
        _svc = new BookingService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private Task<Booking> Book() =>
        _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, null, null, null, null, "Needs help"));

    private DateTime Tomorrow => _clock.Now.UtcDateTime.AddDays(1);

    /// <summary>Moves the clock to the scheduled time so the visit can be started (CR-005).</summary>
    private void ArriveFor(Booking b) => _clock.Now = new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero);

    [Fact]
    public async Task Create_UsesElderAddress_WhenNoneGiven()
    {
        var b = await Book();
        Assert.Equal(BookingStatus.Requested, b.Status);
        Assert.Equal(("Home", "Kothrud", "Pune", "411038"), (b.AddressLine, b.Locality, b.City, b.Pincode));
    }

    [Fact]
    public async Task Create_RejectsPastTimes()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddMinutes(-5), null, null, null, null, null)));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task FullLifecycle_RequestedToCompletedAndRated()
    {
        var b = await Book();
        Assert.Single(await _svc.OpenForCaregiverAsync(_caregiver.Id));
        b = await _svc.AcceptAsync(b.Id, _caregiver.Id);
        Assert.Equal(BookingStatus.Accepted, b.Status);
        Assert.Empty(await _svc.OpenForCaregiverAsync(_caregiver.Id));
        ArriveFor(b);
        b = await _svc.StartAsync(b.Id, _caregiver.Id);
        b = await _svc.CompleteAsync(b.Id, _caregiver.Id);
        Assert.Equal(BookingStatus.Completed, b.Status);
        Assert.NotNull(b.CompletedAt);
        b = await _svc.RateAsync(b.Id, _elder.Id, new RateBookingRequest(5, "Very kind"));
        Assert.Equal(5, b.Rating);
        await Assert.ThrowsAsync<BookingException>(() => _svc.RateAsync(b.Id, _elder.Id, new RateBookingRequest(4, null)));
    }

    [Fact]
    public async Task UnverifiedCaregiver_CannotAccept()
    {
        var b = await Book();
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _unverified.Id));
        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task CannotCompleteWithoutStarting()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        await Assert.ThrowsAsync<BookingException>(() => _svc.CompleteAsync(b.Id, _caregiver.Id));
    }

    [Fact]
    public async Task OtherElder_CannotCancel_ButOwnerCan()
    {
        var b = await Book();
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.CancelAsync(b.Id, _otherElder.Id, UserRole.Elder));
        Assert.Equal(403, ex.StatusCode);
        b = await _svc.CancelAsync(b.Id, _elder.Id, UserRole.Elder);
        Assert.Equal(BookingStatus.Cancelled, b.Status);
    }

    [Fact]
    public async Task Release_ReturnsBookingToOpenPool()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        b = await _svc.ReleaseAsync(b.Id, _caregiver.Id);
        Assert.Equal(BookingStatus.Requested, b.Status);
        Assert.Null(b.CaregiverId);
    }

    // ---------- CR-001 ----------

    [Fact]
    public async Task ForUser_UndefinedRole_Throws403()
    {
        await Book();
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.ForUserAsync(_elder.Id, (UserRole)99));
        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task ForUser_AdminSeesAll_ElderSeesOwn()
    {
        await Book();
        Assert.Single(await _svc.ForUserAsync(0, UserRole.Admin));
        Assert.Single(await _svc.ForUserAsync(_elder.Id, UserRole.Elder));
        Assert.Empty(await _svc.ForUserAsync(_otherElder.Id, UserRole.Elder));
    }

    // ---------- CR-002 ----------

    private Task<Booking> BookAt(string line, string locality = "Camp", string city = "Pune", string pincode = "411001") =>
        _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, line, locality, city, pincode, "Diabetic, knee pain"));

    [Fact]
    public async Task UnverifiedCaregiver_CannotListOpenJobs()
    {
        await Book();
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.OpenForCaregiverAsync(_unverified.Id));
        Assert.Equal(403, ex.StatusCode);
        Assert.Contains("awaiting verification", ex.Message);
    }

    [Fact]
    public async Task Elder_CannotListOpenJobs()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.OpenForCaregiverAsync(_elder.Id));
        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task OpenJobDto_HasOnlyServiceTimeAndArea()
    {
        _elder.FullName = "Kamala Devi";
        await _db.SaveChangesAsync();
        await BookAt("Flat 4B, 12 MG Road", "Kothrud", "Pune", "411038");
        var dto = Assert.Single(await _svc.OpenForCaregiverAsync(_caregiver.Id)).ToOpenJobDto();

        Assert.Equal("Kothrud, Pune", dto.Area); // CR-013: from Locality + City only
        // The type has exactly these fields: no elder name, phone, address or notes.
        var props = typeof(OpenJobDto).GetProperties().Select(p => p.Name).OrderBy(p => p).ToArray();
        Assert.Equal(new[] { "Area", "AskedForYouBy", "Id", "Price", "ScheduledAt", "Service", "Status" }, props); // CR-032: + AskedForYouBy (null unless asked for)
        Assert.Null(dto.AskedForYouBy);
        // And no value leaks the elder's name, street, phone or notes.
        var json = System.Text.Json.JsonSerializer.Serialize(dto);
        Assert.DoesNotContain("Kamala", json);
        Assert.DoesNotContain("Devi", json);
        Assert.DoesNotContain("MG Road", json);
        Assert.DoesNotContain("Flat 4B", json);
        Assert.DoesNotContain("411038", json); // PIN code
        Assert.DoesNotContain("9000000002", json);
        Assert.DoesNotContain("Diabetic", json);
    }

    [Theory]
    [InlineData("Kothrud", "Pune", "Kothrud, Pune")]
    [InlineData("", "Pune", "Pune")]
    [InlineData(" Baner ", " Pune ", "Baner, Pune")]
    public void Area_IsLocalityAndCityOnly(string locality, string city, string expected) =>
        Assert.Equal(expected, AddressRules.Area(locality, city));

    [Fact]
    public async Task AssignedCaregiver_SeesContact_WhileActive_LosesItWhenCompleted()
    {
        var b = await BookAt("12 MG Road");
        b = await _svc.AcceptAsync(b.Id, _caregiver.Id);
        var dto = b.ToDto(_caregiver.Id, UserRole.Caregiver);
        Assert.Equal("9000000002", dto.ElderPhone);
        Assert.Equal("12 MG Road, Camp, Pune 411001", dto.Address);
        Assert.Equal("Diabetic, knee pain", dto.Notes);

        ArriveFor(b);
        b = await _svc.StartAsync(b.Id, _caregiver.Id);
        Assert.Equal("9000000002", b.ToDto(_caregiver.Id, UserRole.Caregiver).ElderPhone);

        // Another caregiver never sees it, even with the booking in hand.
        var other = b.ToDto(_unverified.Id, UserRole.Caregiver);
        Assert.Equal("", other.ElderPhone);
        Assert.Equal("", other.Address);
        Assert.Equal("", other.Notes);

        b = await _svc.CompleteAsync(b.Id, _caregiver.Id);
        b = await _svc.RateAsync(b.Id, _elder.Id, new RateBookingRequest(5, "Kind"));
        dto = (await _svc.ForUserAsync(_caregiver.Id, UserRole.Caregiver)).Single().ToDto(_caregiver.Id, UserRole.Caregiver);
        Assert.Equal("", dto.ElderPhone);
        Assert.Equal("", dto.Address);
        Assert.Equal("", dto.Notes);
        Assert.Equal("E", dto.ElderName);
        Assert.Equal("Bath", dto.Service.Name);
        Assert.Equal(5, dto.Rating);

        // Elder and admin keep full details.
        Assert.Equal("9000000002", b.ToDto(_elder.Id, UserRole.Elder).ElderPhone);
        Assert.Equal("12 MG Road, Camp, Pune 411001", b.ToDto(1, UserRole.Admin).Address);
        // A different elder does not.
        Assert.Equal("", b.ToDto(_otherElder.Id, UserRole.Elder).ElderPhone);
    }

    [Theory]
    [InlineData(UserRole.Elder)]
    [InlineData(UserRole.Admin)]
    public async Task Cancel_ClearsCaregiver_SoTheyLoseAccess(UserRole canceller)
    {
        var b = await BookAt("12 MG Road");
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        Assert.Single(await _svc.ForUserAsync(_caregiver.Id, UserRole.Caregiver));

        b = await _svc.CancelAsync(b.Id, canceller == UserRole.Elder ? _elder.Id : 0, canceller);
        Assert.Equal(BookingStatus.Cancelled, b.Status);
        Assert.Null(b.CaregiverId);
        Assert.Empty(await _svc.ForUserAsync(_caregiver.Id, UserRole.Caregiver));
        var forCaregiver = (await _svc.GetAsync(b.Id)).ToDto(_caregiver.Id, UserRole.Caregiver);
        Assert.Equal("", forCaregiver.ElderPhone);
        Assert.Equal("", forCaregiver.Address);
        // The elder still sees it as cancelled.
        var forElder = Assert.Single(await _svc.ForUserAsync(_elder.Id, UserRole.Elder)).ToDto(_elder.Id, UserRole.Elder);
        Assert.Equal("Cancelled", forElder.Status);
    }

    // ---------- CR-003 ----------

    [Fact]
    public async Task Accept_WhenAlreadyAccepted_Returns409()
    {
        var other = new User { FullName = "C2", Email = "c2@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _db.Add(other); await _db.SaveChangesAsync();
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, other.Id));
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(BookingService.AlreadyAccepted, ex.Message);
        Assert.Equal(_caregiver.Id, (await _svc.GetAsync(b.Id)).CaregiverId);
    }

    [Fact]
    public async Task Cancel_AfterCaregiverStarted_IsRejected_NotOverwritten()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        ArriveFor(b);
        await _svc.StartAsync(b.Id, _caregiver.Id);
        await Assert.ThrowsAsync<BookingException>(() => _svc.CancelAsync(b.Id, _elder.Id, UserRole.Elder));
        Assert.Equal(BookingStatus.InProgress, (await _svc.GetAsync(b.Id)).Status);
    }

    // ---------- CR-004 ----------

    [Fact]
    public async Task Revoke_ReturnsAcceptedJobsToOpen_AndCountsInProgress()
    {
        var accepted = await Book();
        await _svc.AcceptAsync(accepted.Id, _caregiver.Id);
        var started = await Book();
        await _svc.AcceptAsync(started.Id, _caregiver.Id);
        ArriveFor(started);
        await _svc.StartAsync(started.Id, _caregiver.Id);

        var r = await _svc.SetCaregiverVerifiedAsync(_caregiver.Id, false);
        Assert.False(r.Caregiver.IsVerified);
        Assert.Equal(1, r.ReturnedToOpen);
        Assert.Equal(1, r.InProgress);

        var back = await _svc.GetAsync(accepted.Id);
        Assert.Equal(BookingStatus.Requested, back.Status);
        Assert.Null(back.CaregiverId);
        Assert.Equal(BookingStatus.InProgress, (await _svc.GetAsync(started.Id)).Status);
    }

    [Fact]
    public async Task RevokedCaregiver_CannotStartCompleteOrRelease()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        ArriveFor(b);
        await _svc.StartAsync(b.Id, _caregiver.Id);
        await _svc.SetCaregiverVerifiedAsync(_caregiver.Id, false);

        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.CompleteAsync(b.Id, _caregiver.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.StartAsync(b.Id, _caregiver.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.ReleaseAsync(b.Id, _caregiver.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.OpenForCaregiverAsync(_caregiver.Id))).StatusCode);
    }

    [Fact]
    public async Task VerifyUnknownCaregiver_Returns404()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.SetCaregiverVerifiedAsync(_elder.Id, true));
        Assert.Equal(404, ex.StatusCode);
    }

    // ---------- CR-005 ----------

    [Fact]
    public async Task Start_TooEarly_Rejected_OpensThirtyMinutesBefore()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        _clock.Now = new DateTimeOffset(b.ScheduledAt.AddMinutes(-31), TimeSpan.Zero);
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.StartAsync(b.Id, _caregiver.Id));
        Assert.Equal(400, ex.StatusCode);
        Assert.StartsWith("You can start this visit from", ex.Message);

        _clock.Now = new DateTimeOffset(b.ScheduledAt.AddMinutes(-30), TimeSpan.Zero);
        Assert.Equal(BookingStatus.InProgress, (await _svc.StartAsync(b.Id, _caregiver.Id)).Status);
    }

    /// <summary>CR-016: after cancelling, elder and admin still see who was assigned (name only); the caregiver loses the booking.</summary>
    [Fact]
    public async Task CancelledBooking_KeepsCaregiverName_ForElderAndAdmin_NotForTheCaregiver()
    {
        _caregiver.Phone = "9000000777";
        await _db.SaveChangesAsync();
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        var cancelled = await _svc.CancelAsync(b.Id, _elder.Id, UserRole.Elder);

        var elderView = cancelled.ToDto(_elder.Id, UserRole.Elder);
        Assert.Equal(("C", (int?)null, (string?)null, (string?)null), (elderView.CancelledCaregiverName, elderView.CaregiverId, elderView.CaregiverName, elderView.CaregiverPhone));
        Assert.DoesNotContain("9000000777", System.Text.Json.JsonSerializer.Serialize(elderView));
        Assert.Equal("C", cancelled.ToDto(1, UserRole.Admin).CancelledCaregiverName);
        Assert.Null(cancelled.ToDto(_caregiver.Id, UserRole.Caregiver).CancelledCaregiverName);
        Assert.Null(cancelled.ToDto(_otherElder.Id, UserRole.Elder).CancelledCaregiverName);
        Assert.Empty(await _svc.ForUserAsync(_caregiver.Id, UserRole.Caregiver));

        // Cancelled before anyone accepted: no name.
        var early = await _svc.CancelAsync((await Book()).Id, _elder.Id, UserRole.Elder);
        Assert.Null(early.ToDto(_elder.Id, UserRole.Elder).CancelledCaregiverName);
    }

    /// <summary>CR-014: the start time in the message is the visit's local time, with the zone label.</summary>
    [Fact]
    public async Task StartTooEarly_Message_ShowsLocalTime_IndiaAndUae()
    {
        var india = await Book(); // 11 Dec 06:00 UTC -> opens 05:30 UTC = 11:00 IST
        await _svc.AcceptAsync(india.Id, _caregiver.Id);
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.StartAsync(india.Id, _caregiver.Id));
        Assert.Equal("You can start this visit from 11 Dec, 11:00 IST (30 minutes before the scheduled time)", ex.Message);

        var uaeElder = AddUser("m@x.com", UserRole.Elder, Country.UAE);
        var uaeCaregiver = AddUser("j@x.com", UserRole.Caregiver, Country.UAE);
        var uae = await _svc.CreateAsync(uaeElder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, null, null, null, null, null));
        await _svc.AcceptAsync(uae.Id, uaeCaregiver.Id);
        ex = await Assert.ThrowsAsync<BookingException>(() => _svc.StartAsync(uae.Id, uaeCaregiver.Id));
        Assert.Equal("You can start this visit from 11 Dec, 09:30 GST (30 minutes before the scheduled time)", ex.Message);
    }

    [Theory]
    [InlineData(Country.India, "2026-12-31T18:29:00Z", "31 Dec, 23:59 IST")]
    [InlineData(Country.India, "2026-12-31T18:30:00Z", "1 Jan, 00:00 IST")]
    [InlineData(Country.UAE, "2026-12-31T20:00:00Z", "1 Jan, 00:00 GST")]
    [InlineData(Country.UAE, "2026-12-11T11:30:00Z", "11 Dec, 15:30 GST")]
    public void CareCalendar_FormatsLocalTimeWithZone(Country country, string utc, string expected) =>
        Assert.Equal(expected, CareCalendar.FormatLocal(country, DateTime.Parse(utc, null, System.Globalization.DateTimeStyles.AdjustToUniversal)));

    [Fact]
    public async Task Start_LateIsStillAllowed()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        _clock.Now = new DateTimeOffset(b.ScheduledAt.AddHours(3), TimeSpan.Zero);
        Assert.Equal(BookingStatus.InProgress, (await _svc.StartAsync(b.Id, _caregiver.Id)).Status);
    }

    // ---------- CR-006 ----------

    [Fact]
    public async Task Create_WithOffsetTime_IsConvertedToUtc()
    {
        // 10:00 in India (+05:30) == 04:30 UTC. System.Text.Json gives a Local-kind DateTime for offset input.
        var ist = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(5.5));
        var b = await _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, ist.LocalDateTime, null, null, null, null, null));
        Assert.Equal(new DateTime(2026, 12, 12, 4, 30, 0, DateTimeKind.Utc), b.ScheduledAt);
        Assert.Equal(DateTimeKind.Utc, b.ScheduledAt.Kind);
    }

    [Fact]
    public async Task Create_WithoutTimeZone_Rejected()
    {
        var unspecified = DateTime.SpecifyKind(Tomorrow, DateTimeKind.Unspecified);
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, unspecified, null, null, null, null, null)));
        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("time zone", ex.Message);
    }

    [Fact]
    public async Task Create_MoreThan90DaysAhead_Rejected()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddDays(91), null, null, null, null, null)));
        Assert.Equal(400, ex.StatusCode);
        Assert.NotNull(await _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddDays(89), null, null, null, null, null)));
    }

    [Fact]
    public async Task DatesReadBackFromDatabase_AreUtc()
    {
        var b = await Book();
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        ArriveFor(b);
        await _svc.StartAsync(b.Id, _caregiver.Id);
        await _svc.CompleteAsync(b.Id, _caregiver.Id);

        // Fresh context: nothing cached, everything comes from SQLite.
        using var fresh = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        var row = await fresh.Bookings.AsNoTracking().SingleAsync(x => x.Id == b.Id);
        Assert.Equal(DateTimeKind.Utc, row.ScheduledAt.Kind);
        Assert.Equal(DateTimeKind.Utc, row.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, row.CompletedAt!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, (await fresh.Users.AsNoTracking().FirstAsync()).CreatedAt.Kind);
        Assert.EndsWith("Z\"", System.Text.Json.JsonSerializer.Serialize(row.ScheduledAt));
    }

    // ---------- CR-013 ----------

    [Fact]
    public async Task Create_WithOwnAddress_UsesAllGivenParts_Trimmed()
    {
        var b = await _svc.CreateAsync(_elder.Id,
            new CreateBookingRequest(_bath.Id, Tomorrow, "  7 Lake View ", " Aundh ", " Pune ", " 411007 ", null));
        Assert.Equal(("7 Lake View", "Aundh", "Pune", "411007"), (b.AddressLine, b.Locality, b.City, b.Pincode));
    }

    [Theory]
    [InlineData("7 Lake View", "Aundh", "Pune", "41100")]     // 5 digits
    [InlineData("7 Lake View", "Aundh", "Pune", "4110077")]   // 7 digits
    [InlineData("7 Lake View", "Aundh", "Pune", "41100A")]
    [InlineData("7 Lake View", "", "Pune", "411007")]         // partial address: no silent mix with the profile
    [InlineData("", "Aundh", "Pune", "411007")]
    public async Task Create_WithBadOrPartialAddress_Rejected(string line, string locality, string city, string pincode)
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, line, locality, city, pincode, null)));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task AssignedCaregiver_GetsStructuredAddressParts_OthersGetNone()
    {
        var b = await BookAt("Flat 4B, 12 MG Road", "Kothrud", "Pune", "411038");
        b = await _svc.AcceptAsync(b.Id, _caregiver.Id);
        var mine = b.ToDto(_caregiver.Id, UserRole.Caregiver);
        Assert.Equal(("Flat 4B, 12 MG Road", "Kothrud", "Pune", "411038"), (mine.AddressLine, mine.Locality, mine.City, mine.Pincode));
        Assert.Equal("Flat 4B, 12 MG Road, Kothrud, Pune 411038", mine.Address);
        var other = b.ToDto(_unverified.Id, UserRole.Caregiver);
        Assert.Equal(("", "", "", "", ""), (other.AddressLine, other.Locality, other.City, other.Pincode, other.Address));
    }

    // ---------- CR-018 ----------

    private User AddUser(string email, UserRole role, Country country, bool verified = true) =>
        AddUserAsync(email, role, country, verified).GetAwaiter().GetResult();

    private async Task<User> AddUserAsync(string email, UserRole role, Country country, bool verified)
    {
        var u = role == UserRole.Elder
            ? new User { FullName = "Mariam Ahmed", Email = email, Role = role, Country = country, AddressLine = "Villa 14", Locality = "Al Barsha 2", City = "Dubai" }
            : new User { FullName = "Joseph", Email = email, Role = role, Country = country, Skills = "Bathing", IsVerified = verified };
        _db.Add(u);
        await _db.SaveChangesAsync();
        return u;
    }

    [Fact]
    public async Task Booking_SnapshotsPriceAndCurrency_LaterPriceChangeDoesNotAlterIt()
    {
        var b = await Book();
        Assert.Equal((500m, "INR", Country.India), (b.Price, b.Currency, b.Country));

        _bath.PriceInr = 999;
        await _db.SaveChangesAsync();
        var again = await _svc.GetAsync(b.Id);
        Assert.Equal((500m, "INR"), (again.Price, again.Currency));
        var dto = again.ToDto(_elder.Id, UserRole.Elder);
        Assert.Equal(new MoneyDto(500m, "INR"), dto.Price);
    }

    [Fact]
    public async Task UaeElder_IsChargedInAed()
    {
        var uaeElder = AddUser("m@x.com", UserRole.Elder, Country.UAE);
        var b = await _svc.CreateAsync(uaeElder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, null, null, null, null, null));
        Assert.Equal((129m, "AED", Country.UAE), (b.Price, b.Currency, b.Country));
        Assert.Equal(new MoneyDto(129m, "AED"), b.ToOpenJobDto().Price);
        Assert.Equal("", b.Pincode); // UAE: no postal code
    }

    [Fact]
    public async Task Caregivers_OnlySeeAndAcceptJobsInTheirOwnCountry()
    {
        var uaeElder = AddUser("m@x.com", UserRole.Elder, Country.UAE);
        var uaeCaregiver = AddUser("j@x.com", UserRole.Caregiver, Country.UAE);
        var indiaJob = await Book();
        var uaeJob = await _svc.CreateAsync(uaeElder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, null, null, null, null, null));

        Assert.Equal(new[] { indiaJob.Id }, (await _svc.OpenForCaregiverAsync(_caregiver.Id)).Select(b => b.Id));
        Assert.Equal(new[] { uaeJob.Id }, (await _svc.OpenForCaregiverAsync(uaeCaregiver.Id)).Select(b => b.Id));

        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(indiaJob.Id, uaeCaregiver.Id));
        Assert.Equal(403, ex.StatusCode);
        Assert.Equal(BookingStatus.Requested, (await _svc.GetAsync(indiaJob.Id)).Status);
        Assert.Equal(BookingStatus.Accepted, (await _svc.AcceptAsync(uaeJob.Id, uaeCaregiver.Id)).Status);
    }

    [Fact]
    public async Task UaeBooking_WithoutPin_Accepted_IndiaBookingWithoutPin_Rejected()
    {
        var uaeElder = AddUser("m@x.com", UserRole.Elder, Country.UAE);
        var b = await _svc.CreateAsync(uaeElder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, "Flat 1203, Marina Tower", "Dubai Marina", "Dubai", null, null));
        Assert.Equal(("Dubai Marina", "Dubai", ""), (b.Locality, b.City, b.Pincode));
        Assert.Equal("Flat 1203, Marina Tower, Dubai Marina, Dubai", b.ToDto(uaeElder.Id, UserRole.Elder).Address);

        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, "7 Lake View", "Aundh", "Pune", null, null)));
        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("PIN code", ex.Message);
    }

    [Fact]
    public async Task AdminStats_ReportRevenuePerCurrency()
    {
        var uaeElder = AddUser("m@x.com", UserRole.Elder, Country.UAE);
        var uaeCaregiver = AddUser("j@x.com", UserRole.Caregiver, Country.UAE);
        async Task Complete(Booking b, int cg)
        {
            await _svc.AcceptAsync(b.Id, cg);
            ArriveFor(b);
            await _svc.StartAsync(b.Id, cg);
            await _svc.CompleteAsync(b.Id, cg);
            _clock.Now = new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);
        }
        await Complete(await Book(), _caregiver.Id);
        await Complete(await Book(), _caregiver.Id);
        await Complete(await _svc.CreateAsync(uaeElder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, null, null, null, null, null)), uaeCaregiver.Id);

        var stats = await new ElderCare.Api.Controllers.AdminController(_db, _svc, new CarePlanService(_db, _clock), _clock).Stats();
        Assert.Equal(3, stats.CompletedBookings);
        Assert.Equal(new[] { new MoneyDto(1000m, "INR"), new MoneyDto(129m, "AED") }, stats.Revenue);
    }
}
