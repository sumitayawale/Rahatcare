using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace ElderCare.Tests;

/// <summary>CR-027 check-in and CR-028 call-back rules at service level (fixed clock).</summary>
public class SafetyServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    // 10 Dec 2026 04:00 UTC = 09:30 IST = 08:00 GST
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 10, 4, 0, 0, TimeSpan.Zero));
    private readonly CheckInService _checkIns;
    private readonly CallbackService _callbacks;
    private readonly BookingService _bookings;
    private readonly User _pune, _dubai, _family, _otherFamily, _parent, _caregiver, _otherCaregiver, _admin;
    private readonly ServiceOffering _bath;

    /// <summary>Check-in switched on at 10 Dec 00:00 UTC, so 9 Dec and earlier never count.</summary>
    private static readonly DateTime Enabled = new(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);

    public SafetyServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 500, PriceAed = 129 };
        _pune = new User { FullName = "Kamala Devi", Email = "k@x.com", Phone = "9000000002", Role = UserRole.Elder, Country = Country.India,
            AddressLine = "12 MG Road", Locality = "Camp", City = "Pune", Pincode = "411001", EmergencyContact = "Ravi", CheckInEnabled = true, CheckInEnabledAt = Enabled };
        _dubai = new User { FullName = "Mariam", Email = "m@x.com", Role = UserRole.Elder, Country = Country.UAE,
            AddressLine = "Villa 14", Locality = "Al Barsha", City = "Dubai", CheckInEnabled = true, CheckInEnabledAt = Enabled };
        _family = new User { FullName = "Omar", Email = "f@x.com", Phone = "+971 50 000 0004", Role = UserRole.Family, Country = Country.UAE };
        _otherFamily = new User { FullName = "Other", Email = "o@x.com", Role = UserRole.Family, Country = Country.UAE };
        _caregiver = new User { FullName = "Anita", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _otherCaregiver = new User { FullName = "Bina", Email = "c2@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _admin = new User { FullName = "Admin", Email = "a@x.com", Role = UserRole.Admin };
        _db.AddRange(_bath, _pune, _dubai, _family, _otherFamily, _caregiver, _otherCaregiver, _admin);
        _db.SaveChanges();
        _parent = new User { FullName = "Shabana", Email = "", Phone = "9000000005", Role = UserRole.Elder, Country = Country.India,
            ManagedByUserId = _family.Id, AddressLine = "Flat 3B", Locality = "Kothrud", City = "Pune", Pincode = "411038", CheckInEnabled = true, CheckInEnabledAt = Enabled };
        _db.Add(_parent);
        _db.SaveChanges();
        _checkIns = new CheckInService(_db, _clock);
        _callbacks = new CallbackService(_db, _clock);
        _bookings = new BookingService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private void At(int year, int month, int day, int hour, int minute) =>
        _clock.Now = new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);

    private async Task<HashSet<int>> MissedIds() => (await _checkIns.MissedAsync()).Select(m => m.ElderId).ToHashSet();

    // ---------- CR-027 ----------

    [Fact]
    public async Task CheckIn_OncePerLocalDay()
    {
        var first = await _checkIns.ConfirmAsync(_pune.Id, _pune.Id, UserRole.Elder);
        var again = await _checkIns.ConfirmAsync(_pune.Id, _pune.Id, UserRole.Elder);
        Assert.True(first.DoneToday);
        Assert.True(again.DoneToday);
        Assert.Equal(("2026-12-10", "Kamala Devi", "Elder"), (again.LocalDate, again.ConfirmedByName, again.ConfirmedByRole));
        Assert.Equal(1, await _db.CheckIns.CountAsync(c => c.ElderId == _pune.Id));

        At(2026, 12, 10, 18, 29); // 23:59 IST: still the same day
        Assert.True((await _checkIns.StatusAsync(_pune.Id)).DoneToday);
        At(2026, 12, 10, 18, 30); // 00:00 IST on 11 Dec: a new day
        var next = await _checkIns.StatusAsync(_pune.Id);
        Assert.Equal(("2026-12-11", false), (next.LocalDate, next.DoneToday));
        await _checkIns.ConfirmAsync(_pune.Id, _pune.Id, UserRole.Elder);
        Assert.Equal(2, await _db.CheckIns.CountAsync(c => c.ElderId == _pune.Id));
    }

    [Fact]
    public async Task Missed_AtTheDeadline_InIst()
    {
        At(2026, 12, 10, 5, 29); // 10:59 IST
        Assert.DoesNotContain(_pune.Id, await MissedIds());
        Assert.False((await _checkIns.StatusAsync(_pune.Id)).Missed);
        At(2026, 12, 10, 5, 30); // 11:00 IST
        var missed = (await _checkIns.MissedAsync()).Single(m => m.ElderId == _pune.Id);
        Assert.Equal(("9000000002", "12 MG Road, Camp, Pune 411001", "Ravi", "11:00", "2026-12-10"),
            (missed.ElderPhone, missed.Address, missed.EmergencyContact, missed.Deadline, missed.LocalDate));
        Assert.True((await _checkIns.StatusAsync(_pune.Id)).Missed);
        Assert.DoesNotContain(_dubai.Id, await MissedIds()); // 09:30 GST: not yet

        await _checkIns.ConfirmAsync(_pune.Id, _pune.Id, UserRole.Elder); // late, but OK now
        Assert.DoesNotContain(_pune.Id, await MissedIds());
    }

    [Fact]
    public async Task Missed_AtTheDeadline_InGst_WithACustomDeadline()
    {
        await _checkIns.UpdateSettingsAsync(_dubai.Id, new CheckInSettingsRequest(true, "09:15"));
        At(2026, 12, 10, 5, 14); // 09:14 GST
        Assert.DoesNotContain(_dubai.Id, await MissedIds());
        At(2026, 12, 10, 5, 15); // 09:15 GST
        Assert.Contains(_dubai.Id, await MissedIds());
        Assert.Equal(("09:15", "GST"), ((await _checkIns.StatusAsync(_dubai.Id)).Deadline, (await _checkIns.StatusAsync(_dubai.Id)).Zone));

        await _checkIns.UpdateSettingsAsync(_dubai.Id, new CheckInSettingsRequest(false, null)); // switched off: no alert
        Assert.DoesNotContain(_dubai.Id, await MissedIds());
    }

    [Fact]
    public async Task Admin_CalledAllFine_Or_EscalateToSos_ClosesTheAlert()
    {
        At(2026, 12, 10, 8, 0); // 13:30 IST, 12:00 GST: both missed
        Assert.Superset(new HashSet<int> { _pune.Id, _dubai.Id, _parent.Id }, await MissedIds());

        await _checkIns.ResolveAsync(_pune.Id, null, MissedCheckInAction.CalledAllFine, _admin.Id);
        await _checkIns.ResolveAsync(_dubai.Id, null, MissedCheckInAction.EscalatedToSos, _admin.Id);
        var missed = await MissedIds();
        Assert.DoesNotContain(_pune.Id, missed);
        Assert.DoesNotContain(_dubai.Id, missed);
        Assert.Contains(_parent.Id, missed);
        var sos = await _db.SosAlerts.SingleAsync();
        Assert.Equal(_dubai.Id, sos.ElderId);
        Assert.Contains("Missed the daily check-in", sos.Message);
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() =>
            _checkIns.ResolveAsync(_pune.Id, null, MissedCheckInAction.CalledAllFine, _admin.Id))).StatusCode);

        // Next day the check-in is due again.
        At(2026, 12, 11, 8, 0);
        Assert.Contains(_pune.Id, await MissedIds());
    }

    [Fact]
    public async Task Caregiver_CanConfirm_OnlyWhileTheirVisitTodayIsInProgress()
    {
        var today = await _bookings.CreateAsync(_parent.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddHours(2), null, null, null, null, null), _family.Id);
        var tomorrow = await _bookings.CreateAsync(_pune.Id, new CreateBookingRequest(_bath.Id, _clock.Now.UtcDateTime.AddDays(1), null, null, null, null, null));

        // Not accepted yet, and Accepted but not started: refused (batch A review — only while InProgress).
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _checkIns.ConfirmByCaregiverAsync(today.Id, _caregiver.Id))).StatusCode);
        await _bookings.AcceptAsync(today.Id, _caregiver.Id);
        await _bookings.AcceptAsync(tomorrow.Id, _caregiver.Id);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _checkIns.ConfirmByCaregiverAsync(today.Id, _caregiver.Id))).StatusCode);

        _clock.Now = new DateTimeOffset(today.ScheduledAt, TimeSpan.Zero);
        await _bookings.StartAsync(today.Id, _caregiver.Id);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _checkIns.ConfirmByCaregiverAsync(today.Id, _otherCaregiver.Id))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _checkIns.ConfirmByCaregiverAsync(tomorrow.Id, _caregiver.Id))).StatusCode);
        var status = await _checkIns.ConfirmByCaregiverAsync(today.Id, _caregiver.Id);
        Assert.Equal((_parent.Id, true, "Anita", "Caregiver"), (status.ElderId, status.DoneToday, status.ConfirmedByName, status.ConfirmedByRole));

        await _bookings.CompleteAsync(today.Id, _caregiver.Id); // finished: no longer
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _checkIns.ConfirmByCaregiverAsync(today.Id, _caregiver.Id))).StatusCode);
    }

    // ---------- batch A review: misses stay open until the team handles them ----------

    [Fact]
    public async Task MissOnMonday_IsStillListedOnTuesday_UntilTheTeamResolvesIt_Ist()
    {
        At(2026, 12, 14, 6, 0); // Monday 14 Dec, 11:30 IST: missed
        Assert.Contains(await _checkIns.MissedAsync(), m => m.ElderId == _pune.Id && m.LocalDate == "2026-12-14");
        At(2026, 12, 14, 19, 0); // Tuesday 15 Dec, 00:30 IST: a new local day, Monday's miss is still open
        var open = (await _checkIns.MissedAsync()).Where(m => m.ElderId == _pune.Id).ToList();
        Assert.Contains(open, m => m.LocalDate == "2026-12-14");
        Assert.DoesNotContain(open, m => m.LocalDate == "2026-12-15"); // today's deadline hasn't come yet
        var status = await _checkIns.StatusAsync(_pune.Id);
        Assert.Equal(("2026-12-15", false), (status.LocalDate, status.Missed));
        Assert.Contains("2026-12-14", status.OpenMissedDays);

        // Checking in on Tuesday doesn't close Monday's miss: the team still decides.
        await _checkIns.ConfirmAsync(_pune.Id, _pune.Id, UserRole.Elder);
        Assert.Contains(await _checkIns.MissedAsync(), m => m.ElderId == _pune.Id && m.LocalDate == "2026-12-14");
        await _checkIns.ResolveAsync(_pune.Id, "2026-12-14", MissedCheckInAction.CalledAllFine, _admin.Id);
        Assert.DoesNotContain(await _checkIns.MissedAsync(), m => m.ElderId == _pune.Id && m.LocalDate == "2026-12-14");
        Assert.DoesNotContain("2026-12-14", (await _checkIns.StatusAsync(_pune.Id)).OpenMissedDays);
    }

    [Fact]
    public async Task MissStaysOpenOverMidnight_Gst_AndOnlyWithinTheLookback()
    {
        await _db.Users.Where(u => u.Id != _dubai.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.CheckInEnabled, false));
        At(2026, 12, 10, 20, 30); // 11 Dec 00:30 GST
        var missed = (await _checkIns.MissedAsync()).Select(m => m.LocalDate).ToList();
        Assert.Equal(new[] { "2026-12-10" }, missed); // 9 Dec is before check-in was switched on
        Assert.Contains("Dubai", (await _checkIns.MissedAsync())[0].Address);

        // A week later only the last 7 local days are listed (10..16 Dec -> 7 open days, 10 Dec drops off on 17 Dec).
        At(2026, 12, 16, 8, 0); // 16 Dec 12:00 GST
        Assert.Equal(7, (await _checkIns.MissedAsync()).Count);
        At(2026, 12, 17, 8, 0);
        var week = (await _checkIns.MissedAsync()).Select(m => m.LocalDate).ToList();
        Assert.Equal(7, week.Count);
        Assert.DoesNotContain("2026-12-10", week);
    }

    [Fact]
    public async Task TeamActionToday_IsReportedForTheFamilyCard()
    {
        At(2026, 12, 10, 8, 0); // 13:30 IST: Shabana missed
        Assert.True((await _checkIns.StatusAsync(_parent.Id)).Missed);
        await _checkIns.ResolveAsync(_parent.Id, null, MissedCheckInAction.CalledAllFine, _admin.Id);
        var s = await _checkIns.StatusAsync(_parent.Id);
        Assert.Equal((false, false, "CalledAllFine"), (s.Missed, s.DoneToday, s.TeamActionToday));
        Assert.Empty(s.OpenMissedDays);
    }

    // ---------- CR-028 ----------

    [Fact]
    public async Task Callback_Create_Dedupe_Done()
    {
        var first = await _callbacks.CreateAsync(_pune.Id, UserRole.Elder, new CreateCallbackRequest(CallbackReason.BookVisit, null));
        Assert.False(first.AlreadyOpen);
        Assert.Equal(("BookVisit", "Kamala Devi", "9000000002", "India", (string?)null), (first.Reason, first.RequestedByName, first.RequestedByPhone, first.Country, first.ElderName));
        var again = await _callbacks.CreateAsync(_pune.Id, UserRole.Elder, new CreateCallbackRequest(CallbackReason.Question, null));
        Assert.True(again.AlreadyOpen);
        Assert.Equal(first.Id, again.Id);
        Assert.Single(await _callbacks.ListAsync(openOnly: true));

        _clock.Advance(TimeSpan.FromMinutes(5));
        var done = await _callbacks.DoneAsync(first.Id, _admin.Id);
        Assert.NotNull(done.DoneAt);
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _callbacks.DoneAsync(first.Id, _admin.Id))).StatusCode);
        Assert.Empty(await _callbacks.ListAsync(openOnly: true));
        Assert.Single(await _callbacks.ListAsync(openOnly: false));
        Assert.Null(await _callbacks.OpenForAsync(_pune.Id));

        var newOne = await _callbacks.CreateAsync(_pune.Id, UserRole.Elder, new CreateCallbackRequest(null, null)); // allowed again
        Assert.NotEqual(first.Id, newOne.Id);
        Assert.Equal("Other", newOne.Reason);
    }

    [Fact]
    public async Task Callback_FamilyOnBehalfOfAParent_ShowsBothNames_AndOnlyTheirOwnParent()
    {
        var c = await _callbacks.CreateAsync(_family.Id, UserRole.Family, new CreateCallbackRequest(CallbackReason.Question, _parent.Id));
        Assert.Equal(("Omar", "+971 50 000 0004", "Shabana", "India"), (c.RequestedByName, c.RequestedByPhone, c.ElderName, c.Country));
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() =>
            _callbacks.CreateAsync(_otherFamily.Id, UserRole.Family, new CreateCallbackRequest(null, _parent.Id)))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() =>
            _callbacks.CreateAsync(_pune.Id, UserRole.Elder, new CreateCallbackRequest(null, _parent.Id)))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() =>
            _callbacks.CreateAsync(_caregiver.Id, UserRole.Caregiver, new CreateCallbackRequest(null, null)))).StatusCode);
    }

    [Fact]
    public void SupportSettings_WhatsAppNumbers_AreE164_AndOptional()
    {
        static IConfiguration Config(params (string, string)[] v) =>
            new ConfigurationBuilder().AddInMemoryCollection(v.ToDictionary(x => x.Item1, x => (string?)x.Item2)).Build();
        var none = SupportSettings.From(Config());
        Assert.Empty(none.WhatsApp);
        Assert.Equal(SupportSettings.DefaultPromise, none.CallbackPromise);
        var india = SupportSettings.From(Config(("Support:WhatsAppNumber:India", "+919800000000"), ("Support:CallbackPromise", "We will call you soon.")));
        Assert.Equal("919800000000", india.WhatsApp["India"]);
        Assert.False(india.WhatsApp.ContainsKey("UAE"));
        Assert.Equal("We will call you soon.", india.CallbackPromise);
        Assert.Throws<InvalidOperationException>(() => SupportSettings.From(Config(("Support:WhatsAppNumber:UAE", "050 123 4567"))));
    }
}
