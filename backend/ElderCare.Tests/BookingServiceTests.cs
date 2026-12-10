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
        _db.Database.EnsureCreated();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, Price = 500 };
        _elder = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder, Address = "Home", Phone = "9000000002" };
        _otherElder = new User { FullName = "E2", Email = "e2@x.com", Role = UserRole.Elder, Address = "Home2" };
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _unverified = new User { FullName = "U", Email = "u@x.com", Role = UserRole.Caregiver, Skills = "Bathing" };
        _db.AddRange(_bath, _elder, _otherElder, _caregiver, _unverified);
        _db.SaveChanges();
        _svc = new BookingService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private Task<Booking> Book() =>
        _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, null, "Needs help"));

    private DateTime Tomorrow => _clock.Now.UtcDateTime.AddDays(1);

    /// <summary>Moves the clock to the scheduled time so the visit can be started (CR-005).</summary>
    private void ArriveFor(Booking b) => _clock.Now = new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero);

    [Fact]
    public async Task Create_UsesElderAddress_WhenNoneGiven()
    {
        var b = await Book();
        Assert.Equal(BookingStatus.Requested, b.Status);
        Assert.Equal("Home", b.Address);
    }

    [Fact]
    public async Task Create_RejectsPastTimes()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddMinutes(-5), null, null)));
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

    private Task<Booking> BookAt(string address) =>
        _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, Tomorrow, address, "Diabetic, knee pain"));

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
        await BookAt("12 MG Road, Kothrud, Pune");
        var dto = Assert.Single(await _svc.OpenForCaregiverAsync(_caregiver.Id)).ToOpenJobDto();

        Assert.Equal("Pune", dto.Area);
        // The type has exactly these fields: no elder name, phone, address or notes.
        var props = typeof(OpenJobDto).GetProperties().Select(p => p.Name).OrderBy(p => p).ToArray();
        Assert.Equal(new[] { "Area", "Id", "ScheduledAt", "Service", "Status" }, props);
        // And no value leaks the elder's name, street, phone or notes.
        var json = System.Text.Json.JsonSerializer.Serialize(dto);
        Assert.DoesNotContain("Kamala", json);
        Assert.DoesNotContain("Devi", json);
        Assert.DoesNotContain("MG Road", json);
        Assert.DoesNotContain("9000000002", json);
        Assert.DoesNotContain("Diabetic", json);
    }

    [Theory]
    [InlineData("12 MG Road, Pune", "Pune")]
    [InlineData("Flat 4, Shanti Apts, Baner, Pune 411045", "Pune 411045")]
    [InlineData("12 MG Road", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void AreaOf_ReturnsLastPartOnly(string? address, string expected) =>
        Assert.Equal(expected, Mapping.AreaOf(address));

    [Fact]
    public async Task AssignedCaregiver_SeesContact_WhileActive_LosesItWhenCompleted()
    {
        var b = await BookAt("12 MG Road, Pune");
        b = await _svc.AcceptAsync(b.Id, _caregiver.Id);
        var dto = b.ToDto(_caregiver.Id, UserRole.Caregiver);
        Assert.Equal("9000000002", dto.ElderPhone);
        Assert.Equal("12 MG Road, Pune", dto.Address);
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
        Assert.Equal("12 MG Road, Pune", b.ToDto(1, UserRole.Admin).Address);
        // A different elder does not.
        Assert.Equal("", b.ToDto(_otherElder.Id, UserRole.Elder).ElderPhone);
    }

    [Theory]
    [InlineData(UserRole.Elder)]
    [InlineData(UserRole.Admin)]
    public async Task Cancel_ClearsCaregiver_SoTheyLoseAccess(UserRole canceller)
    {
        var b = await BookAt("12 MG Road, Pune");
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
        var b = await _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, ist.LocalDateTime, null, null));
        Assert.Equal(new DateTime(2026, 12, 12, 4, 30, 0, DateTimeKind.Utc), b.ScheduledAt);
        Assert.Equal(DateTimeKind.Utc, b.ScheduledAt.Kind);
    }

    [Fact]
    public async Task Create_WithoutTimeZone_Rejected()
    {
        var unspecified = DateTime.SpecifyKind(Tomorrow, DateTimeKind.Unspecified);
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, unspecified, null, null)));
        Assert.Equal(400, ex.StatusCode);
        Assert.Contains("time zone", ex.Message);
    }

    [Fact]
    public async Task Create_MoreThan90DaysAhead_Rejected()
    {
        var ex = await Assert.ThrowsAsync<BookingException>(() =>
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddDays(91), null, null)));
        Assert.Equal(400, ex.StatusCode);
        Assert.NotNull(await _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddDays(89), null, null)));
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
}
