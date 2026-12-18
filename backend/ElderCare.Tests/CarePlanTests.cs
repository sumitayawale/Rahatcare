using ElderCare.Api.Controllers;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Tests;

/// <summary>CR-019: managed elders, care plan coverage, monthly allowance and plan administration (service level).</summary>
public class CarePlanTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero));
    private readonly BookingService _bookings;
    private readonly CarePlanService _plans;
    private readonly FamilyService _family;
    private readonly User _familyUser, _otherFamily, _caregiver;
    private readonly ServiceOffering _nurse, _companion, _other;
    private readonly CarePlan _plan;

    public CarePlanTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate(); // the plan and the services come from the migrations
        _plan = _db.CarePlans.Include(p => p.Items).Single();
        _nurse = _db.Services.Single(s => s.Name == "Nurse Home Visit (vitals & medicines)");
        _companion = _db.Services.Single(s => s.Name == "Companion Walk & Chat");
        _other = _db.Services.First(s => s.Id != _nurse.Id && s.Id != _companion.Id);
        _familyUser = new User { FullName = "Omar", Email = "f@x.com", Phone = "+971500000004", Role = UserRole.Family, Country = Country.UAE };
        _otherFamily = new User { FullName = "Other", Email = "f2@x.com", Phone = "+971 50 000 0005", Role = UserRole.Family, Country = Country.UAE };
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing,Nursing,HelpingHand", IsVerified = true };
        _db.AddRange(_familyUser, _otherFamily, _caregiver);
        _db.SaveChanges();
        _bookings = new BookingService(_db, _clock);
        _plans = new CarePlanService(_db, _clock);
        _family = new FamilyService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private static UpsertManagedElderRequest PuneMother(EmergencyContactRequest? emergency = null) =>
        new("Shabana", "9000000005", Country.India, "Flat 3B, Rose Apts", "Kothrud", "Pune", "411038", null, "Uses a walking stick", emergency);

    private DateTime Day(int n) => _clock.Now.UtcDateTime.AddDays(n);

    private Task<Booking> BookFor(User elder, ServiceOffering s, DateTime when) =>
        _bookings.CreateAsync(elder.Id, new CreateBookingRequest(s.Id, when, null, null, null, null, null), _familyUser.Id);

    private async Task<(User Elder, PlanSubscription Sub)> ElderWithActivePlan()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        var sub = await _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id);
        return (elder, await _plans.ActivateAsync(sub.Id));
    }

    [Fact]
    public void Migration_SeedsTheApprovedPlan()
    {
        Assert.Equal(("Parents in India — Care Plan", Country.India, 499m, "AED", true),
            (_plan.Name, _plan.ElderCountry, _plan.Price, _plan.Currency, _plan.IsActive));
        Assert.Equal(new[] { (_nurse.Id, 4), (_companion.Id, 8) },
            _plan.Items.OrderBy(i => i.VisitsPerMonth).Select(i => (i.ServiceOfferingId, i.VisitsPerMonth)));
        Assert.Contains("SOS", _plan.Description);
        Assert.Contains("monthly", _plan.Description);
    }

    [Fact]
    public async Task ManagedElder_HasNoLogin_DefaultsEmergencyContactToFamily_AndIsOnlyVisibleToItsFamily()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        Assert.Equal((UserRole.Elder, _familyUser.Id, "", ""), (elder.Role, elder.ManagedByUserId, elder.Email, elder.PasswordHash));
        // CR-038: the family member is the default contact (structured), and they agreed (they are the one adding the parent).
        Assert.Equal(("Omar", EmergencyRelation.Family, "+971500000004", _familyUser.Id, ConsentTexts.Version),
            (elder.EmergencyContactName, elder.EmergencyContactRelation, elder.EmergencyContactPhone, elder.EmergencyContactConsentByUserId, elder.EmergencyContactConsentVersion));
        Assert.NotNull(elder.EmergencyContactConsentAt);
        Assert.Equal("Omar (family) +971 50 000 0004", EmergencyContactRules.Display(elder));
        Assert.Equal("+919000000005", elder.Phone);
        Assert.Equal("Uses a walking stick", elder.CareNotes);

        var second = await _family.AddElderAsync(_familyUser.Id, PuneMother(new EmergencyContactRequest("Arun", EmergencyRelation.Son, "90000 00077"))
            with { FullName = "Father" });
        Assert.Equal("Arun (son) +91 90000 00077", EmergencyContactRules.Display(second)); // two managed elders, both with empty email: allowed
        Assert.Null(second.EmergencyContactConsentAt); // not ticked: "not confirmed yet"

        Assert.Equal(2, (await _family.ListEldersAsync(_familyUser.Id)).Count);
        Assert.Empty(await _family.ListEldersAsync(_otherFamily.Id));
        var ex = await Assert.ThrowsAsync<BookingException>(() => _family.GetElderAsync(_otherFamily.Id, elder.Id));
        Assert.Equal(404, ex.StatusCode);
        ex = await Assert.ThrowsAsync<BookingException>(() => _family.UpdateElderAsync(_otherFamily.Id, elder.Id, PuneMother()));
        Assert.Equal(404, ex.StatusCode);
        ex = await Assert.ThrowsAsync<BookingException>(() => _family.RaiseSosAsync(_otherFamily.Id, elder.Id, null));
        Assert.Equal(404, ex.StatusCode);
        ex = await Assert.ThrowsAsync<BookingException>(() => _plans.RequestAsync(_otherFamily.Id, elder.Id, _plan.Id));
        Assert.Equal(404, ex.StatusCode);
    }

    /// <summary>CR-038 review: an edit without a contact keeps it (old free text included); the family default needs a usable phone.</summary>
    [Fact]
    public async Task EditWithoutContact_LeavesItUnchanged_OldFamilyPhoneIsNeverCopied()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        await _db.Users.Where(u => u.Id == elder.Id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.EmergencyContactPhone, "").SetProperty(u => u.EmergencyContactName, "")
            .SetProperty(u => u.EmergencyContact, "ask the neighbour")); // old text the data step could not read
        var edited = await _family.UpdateElderAsync(_familyUser.Id, elder.Id, PuneMother() with { CareNotes = "New notes" });
        Assert.Equal(("ask the neighbour", "", "New notes"), (edited.EmergencyContact, edited.EmergencyContactPhone, edited.CareNotes));

        // a family member whose own phone is still in an old, unreadable form
        var oldFamily = new User { FullName = "Old Format", Email = "old@x.com", Phone = "12", Role = UserRole.Family, Country = Country.UAE };
        _db.Add(oldFamily); await _db.SaveChangesAsync();
        var parent = await _family.AddElderAsync(oldFamily.Id, PuneMother());
        Assert.Equal(("", (EmergencyRelation?)null, (DateTime?)null), (parent.EmergencyContactPhone, parent.EmergencyContactRelation, parent.EmergencyContactConsentAt));
        var ex = await Assert.ThrowsAsync<BookingException>(() => _family.AddElderAsync(oldFamily.Id, PuneMother() with { UseFamilyAsContact = true }));
        Assert.Contains("isn't in a form we can use", ex.Message);

        // an old-format family phone that CAN be read is normalised before it is copied
        var spaced = new User { FullName = "Spaced", Email = "sp@x.com", Phone = "050 000 0004", Role = UserRole.Family, Country = Country.UAE };
        _db.Add(spaced); await _db.SaveChangesAsync();
        Assert.Equal("+971500000004", (await _family.AddElderAsync(spaced.Id, PuneMother())).EmergencyContactPhone);
    }

    [Fact]
    public async Task BookingOnBehalf_WithoutPlan_IsPricedInInr_AndUsesCareNotes()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        var b = await BookFor(elder, _nurse, Day(1));
        Assert.Equal((_nurse.PriceInr, "INR", false, (int?)_familyUser.Id), (b.Price, b.Currency, b.CoveredByPlan, b.BookedByUserId));
        Assert.Equal("Uses a walking stick", b.Notes);
        Assert.Equal("411038", b.Pincode);
    }

    [Fact]
    public async Task PendingPlan_DoesNotCover()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        var sub = await _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id);
        Assert.Equal(SubscriptionStatus.Pending, sub.Status);
        var b = await BookFor(elder, _nurse, Day(1));
        Assert.Equal((_nurse.PriceInr, "INR", false), (b.Price, b.Currency, b.CoveredByPlan));
    }

    [Fact]
    public async Task ActivePlan_CoversIncludedServices_UpToTheMonthlyAllowance_ThenChargesNormally()
    {
        var (elder, sub) = await ElderWithActivePlan();
        var covered = new List<Booking>();
        for (var i = 0; i < 4; i++) covered.Add(await BookFor(elder, _nurse, Day(1 + i)));
        // CR-019 review: plan visits keep their normal INR value; CoveredByPlan marks them "Included in plan" for the family.
        Assert.All(covered, b => Assert.Equal((_nurse.PriceInr, "INR", true, (int?)sub.Id), (b.Price, b.Currency, b.CoveredByPlan, b.PlanSubscriptionId)));
        Assert.True(covered[0].ToDto(_familyUser.Id, UserRole.Family).CoveredByPlan);
        // The caregiver sees the INR value of the plan visit on the open job.
        Assert.Equal(new MoneyDto(_nurse.PriceInr, "INR"), (await _bookings.GetAsync(covered[0].Id)).ToOpenJobDto().Price);

        var fifth = await BookFor(elder, _nurse, Day(5));
        Assert.Equal((_nurse.PriceInr, "INR", false), (fifth.Price, fifth.Currency, fifth.CoveredByPlan));

        // Other included service has its own allowance; services outside the plan are always charged.
        Assert.True((await BookFor(elder, _companion, Day(2))).CoveredByPlan);
        var extra = await BookFor(elder, _other, Day(2));
        Assert.Equal((_other.PriceInr, "INR", false), (extra.Price, extra.Currency, extra.CoveredByPlan));

        var allowance = await _plans.AllowanceAsync(await _plans.GetAsync(sub.Id), _clock.Now.UtcDateTime);
        Assert.Equal(new[] { (4, 4), (1, 8) }, allowance.OrderBy(a => a.Included).Select(a => (a.Used, a.Included)));
    }

    [Fact]
    public async Task CancellingACoveredVisit_FreesTheSlot()
    {
        var (elder, _) = await ElderWithActivePlan();
        var covered = new List<Booking>();
        for (var i = 0; i < 4; i++) covered.Add(await BookFor(elder, _nurse, Day(1 + i)));
        await _bookings.CancelAsync(covered[0].Id, _familyUser.Id, UserRole.Family);
        Assert.True((await BookFor(elder, _nurse, Day(6))).CoveredByPlan);
        Assert.False((await BookFor(elder, _nurse, Day(7))).CoveredByPlan);
    }

    [Fact]
    public async Task Allowance_IsPerCalendarMonthInTheEldersTimeZone_WithinThePaidPeriod()
    {
        var (elder, sub) = await ElderWithActivePlan();
        await _plans.RenewAsync(sub.Id); // January paid too
        for (var i = 0; i < 4; i++) Assert.True((await BookFor(elder, _nurse, Day(1 + i))).CoveredByPlan);
        // 31 Dec 18:00 UTC is still December in India (23:30 IST) -> December allowance is used up.
        Assert.False((await BookFor(elder, _nurse, new DateTime(2026, 12, 31, 18, 0, 0, DateTimeKind.Utc))).CoveredByPlan);
        // 31 Dec 19:00 UTC is 1 January 00:30 IST -> a new month with a fresh allowance.
        Assert.True((await BookFor(elder, _nurse, new DateTime(2026, 12, 31, 19, 0, 0, DateTimeKind.Utc))).CoveredByPlan);
    }

    [Fact]
    public async Task VisitAfterThePaidPeriod_IsChargedNormally_UntilNextMonthsPaymentIsRecorded()
    {
        var (elder, sub) = await ElderWithActivePlan(); // paid for December (IST)
        Assert.Equal((1, _clock.Now.UtcDateTime), (sub.PaidMonths, sub.LastPaymentAt));
        var january = new DateTime(2026, 12, 31, 19, 0, 0, DateTimeKind.Utc); // 1 Jan 00:30 IST
        var unpaid = await BookFor(elder, _nurse, january);
        Assert.Equal((_nurse.PriceInr, "INR", false), (unpaid.Price, unpaid.Currency, unpaid.CoveredByPlan));
        Assert.True((await BookFor(elder, _nurse, january.AddMinutes(-31))).CoveredByPlan); // 31 Dec 23:59 IST: still paid

        _clock.Now = _clock.Now.AddDays(20); // the family pays for January on 30 Dec
        var renewed = await _plans.RenewAsync(sub.Id);
        Assert.Equal((new DateTime(2026, 11, 30, 18, 30, 0), new DateTime(2027, 1, 31, 18, 30, 0), 2, _clock.Now.UtcDateTime),
            (renewed.CurrentPeriodStart, renewed.CurrentPeriodEnd, renewed.PaidMonths, renewed.LastPaymentAt)); // Dec + Jan, IST
        Assert.True((await BookFor(elder, _nurse, january.AddHours(1))).CoveredByPlan);
        Assert.False((await BookFor(elder, _nurse, new DateTime(2027, 1, 31, 18, 30, 0, DateTimeKind.Utc))).CoveredByPlan); // 1 Feb IST
        Assert.Equal(new DateTime(2027, 2, 28, 18, 30, 0), (await _plans.RenewAsync(sub.Id)).CurrentPeriodEnd); // 1 Mar 00:00 IST
    }

    [Fact]
    public async Task Renew_OnlyForActivePlans()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        var sub = await _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id);
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _plans.RenewAsync(sub.Id))).StatusCode); // Pending
        await _plans.ActivateAsync(sub.Id);
        await _plans.CancelAsync(sub.Id);
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _plans.RenewAsync(sub.Id))).StatusCode); // Cancelled
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() => _plans.RenewAsync(9999))).StatusCode);
    }

    [Fact]
    public async Task CancelledPlan_StopsCovering_AndAdminTransitionsAreChecked()
    {
        var (elder, sub) = await ElderWithActivePlan();
        Assert.Equal((SubscriptionStatus.Active, new DateTime(2026, 11, 30, 18, 30, 0), new DateTime(2026, 12, 31, 18, 30, 0)),
            (sub.Status, sub.CurrentPeriodStart, sub.CurrentPeriodEnd)); // December in IST, stored as UTC
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _plans.ActivateAsync(sub.Id))).StatusCode);
        var dup = await Assert.ThrowsAsync<BookingException>(() => _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id));
        Assert.Equal(409, dup.StatusCode);
        // CR-014: the paid-until date is the parent's local last paid day (the stored end is 1 Jan 00:00 IST, exclusive).
        Assert.Equal("This parent already has an active plan, paid until 31 Dec 2026 (IST)", dup.Message);

        var cancelled = await _plans.CancelAsync(sub.Id);
        Assert.Equal(SubscriptionStatus.Cancelled, cancelled.Status);
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _plans.CancelAsync(sub.Id))).StatusCode);
        Assert.False((await BookFor(elder, _nurse, Day(1))).CoveredByPlan);

        // After cancelling, the family may request again.
        Assert.Equal(SubscriptionStatus.Pending, (await _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id)).Status);
    }

    [Fact]
    public async Task IndiaPlan_CannotBeRequestedForAParentInTheUae()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id,
            new UpsertManagedElderRequest("Dad", "+971 50 000 0006", Country.UAE, "Villa 1", "Al Barsha", "Dubai", null, null, null));
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id))).StatusCode);
    }

    [Fact]
    public async Task Family_SeesOnlyTheirEldersBookings_AndCanCancelAndRate()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        var b = await BookFor(elder, _nurse, Day(1));
        Assert.Equal(new[] { b.Id }, (await _bookings.ForUserAsync(_familyUser.Id, UserRole.Family)).Select(x => x.Id));
        Assert.Empty(await _bookings.ForUserAsync(_otherFamily.Id, UserRole.Family));

        // Family sees the elder's contact details like the elder would.
        var dto = b.ToDto(_familyUser.Id, UserRole.Family);
        Assert.Equal("+919000000005", dto.ElderPhone);
        Assert.Equal("", b.ToDto(_otherFamily.Id, UserRole.Family).ElderPhone);

        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _bookings.CancelAsync(b.Id, _otherFamily.Id, UserRole.Family))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() =>
            _bookings.RateAsync(b.Id, _otherFamily.Id, new RateBookingRequest(5, "x"), UserRole.Family))).StatusCode);

        // Complete the visit, then the family rates it.
        await _bookings.AcceptAsync(b.Id, _caregiver.Id);
        _clock.Now = new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero);
        await _bookings.StartAsync(b.Id, _caregiver.Id);
        await _bookings.CompleteAsync(b.Id, _caregiver.Id);
        var rated = await _bookings.RateAsync(b.Id, _familyUser.Id, new RateBookingRequest(5, "Very kind with mother"), UserRole.Family);
        Assert.Equal(5, rated.Rating);

        var b2 = await BookFor(elder, _nurse, Day(2));
        await _bookings.AcceptAsync(b2.Id, _caregiver.Id);
        var cancelled = await _bookings.CancelAsync(b2.Id, _familyUser.Id, UserRole.Family);
        Assert.Equal(BookingStatus.Cancelled, cancelled.Status);
        // CR-016: the family still sees who was assigned (name, no phone); another family doesn't.
        var familyView = cancelled.ToDto(_familyUser.Id, UserRole.Family);
        Assert.Equal(("C", (string?)null), (familyView.CancelledCaregiverName, familyView.CaregiverPhone));
        Assert.Null(cancelled.ToDto(_otherFamily.Id, UserRole.Family).CancelledCaregiverName);
        Assert.DoesNotContain(await _bookings.ForUserAsync(_caregiver.Id, UserRole.Caregiver), x => x.Id == b2.Id);
    }

    [Fact]
    public async Task FamilySos_RecordsWhoRaisedIt()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        var sos = (await _family.RaiseSosAsync(_familyUser.Id, elder.Id, null)).ToDto();
        Assert.Equal((elder.Id, "Shabana", "Omar", "+971500000004"), (sos.ElderId, sos.ElderName, sos.RaisedByName, sos.RaisedByPhone));
        Assert.Contains("Kothrud, Pune 411038", sos.Address);
        Assert.Equal("India", sos.ElderCountry); // CR-024: admin shows the alert time in the elder's zone
    }

    [Fact]
    public async Task Stats_KeepPlanRevenueSeparateFromBookingRevenue()
    {
        await ElderWithActivePlan();
        var elder2 = await _family.AddElderAsync(_otherFamily.Id, PuneMother());
        await _plans.RequestAsync(_otherFamily.Id, elder2.Id, _plan.Id); // pending: no revenue

        var stats = await new AdminController(_db, _bookings, _plans, _clock).Stats();
        Assert.Equal((1, 1, new MoneyDto(499m, "AED")), (stats.ActivePlans, stats.PendingPlans, stats.PlanRevenuePerMonth));
        Assert.Equal(new[] { new MoneyDto(0m, "INR"), new MoneyDto(0m, "AED") }, stats.Revenue); // no completed visits
    }

    /// <summary>CR-022: only plans with a running paid period are active / in plan revenue; lapsed ones are "payment due".</summary>
    [Fact]
    public async Task Stats_SeparateActive_PaymentDue_AndPendingPlans()
    {
        var (_, paidAhead) = await ElderWithActivePlan();                    // paid for December...
        await _plans.RenewAsync(paidAhead.Id);                               // ...and January
        var lapsing = await _family.AddElderAsync(_familyUser.Id, PuneMother() with { FullName = "Father" });
        await _plans.ActivateAsync((await _plans.RequestAsync(_familyUser.Id, lapsing.Id, _plan.Id)).Id); // December only
        var pendingElder = await _family.AddElderAsync(_otherFamily.Id, PuneMother());
        await _plans.RequestAsync(_otherFamily.Id, pendingElder.Id, _plan.Id);
        var admin = new AdminController(_db, _bookings, _plans, _clock);

        var dec = await admin.Stats();
        Assert.Equal((2, 0, 1, new MoneyDto(998m, "AED")), (dec.ActivePlans, dec.PaymentDuePlans, dec.PendingPlans, dec.PlanRevenuePerMonth));

        // 1 Jan 00:00 IST (31 Dec 18:30 UTC): December's payment has run out for the second plan.
        _clock.Now = new DateTimeOffset(2026, 12, 31, 18, 30, 0, TimeSpan.Zero);
        var jan = await admin.Stats();
        Assert.Equal((1, 1, 1, new MoneyDto(499m, "AED")), (jan.ActivePlans, jan.PaymentDuePlans, jan.PendingPlans, jan.PlanRevenuePerMonth));
        _clock.Now = _clock.Now.AddMinutes(-1); // 31 Dec 23:59 IST: still paid
        Assert.Equal((2, 0), ((await admin.Stats()).ActivePlans, (await admin.Stats()).PaymentDuePlans));
    }

    /// <summary>CR-019 review: completed plan visits are not booking revenue (the plan paid for them); caregivers earn 75% of all.</summary>
    [Fact]
    public async Task CompletedPlanVisits_AreExcludedFromGmv_ShownAsPlanVisitsValue_AndCaregiverEarns75Percent()
    {
        var (elder, _) = await ElderWithActivePlan();
        async Task Complete(Booking b)
        {
            await _bookings.AcceptAsync(b.Id, _caregiver.Id);
            _clock.Now = new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero);
            await _bookings.StartAsync(b.Id, _caregiver.Id);
            await _bookings.CompleteAsync(b.Id, _caregiver.Id);
            _clock.Now = new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);
        }
        var covered = await BookFor(elder, _nurse, Day(1));
        var charged = await BookFor(elder, _other, Day(2));
        Assert.True(covered.CoveredByPlan); Assert.False(charged.CoveredByPlan);
        await Complete(covered);
        await Complete(charged);

        var stats = await new AdminController(_db, _bookings, _plans, _clock).Stats();
        Assert.Equal(new[] { new MoneyDto(_other.PriceInr, "INR"), new MoneyDto(0m, "AED") }, stats.Revenue);
        Assert.Equal(new[] { new MoneyDto(_nurse.PriceInr, "INR"), new MoneyDto(0m, "AED") }, stats.PlanVisitsValue);

        var done = (await _bookings.ForUserAsync(_caregiver.Id, UserRole.Caregiver)).Select(b => (b.Currency, b.Price));
        Assert.Equal(new[] { new MoneyDto((_nurse.PriceInr + _other.PriceInr) * 0.75m, "INR"), new MoneyDto(0m, "AED") },
            new PayoutSettings(75).ShareOf(done));
    }

    [Fact]
    public async Task ListPending_ShowsFamilyContactForTheAdmin()
    {
        var elder = await _family.AddElderAsync(_familyUser.Id, PuneMother());
        await _plans.RequestAsync(_familyUser.Id, elder.Id, _plan.Id);
        var pending = Assert.Single(await _plans.ListAsync(SubscriptionStatus.Pending)).ToDto();
        Assert.Equal(("Omar", "+971500000004", "Shabana", "Pune", new MoneyDto(499m, "AED")),
            (pending.FamilyName, pending.FamilyPhone, pending.ElderName, pending.ElderCity, pending.Price));
        Assert.Equal("India", pending.ElderCountry); // CR-024: admin shows plan dates in the parent's zone
        Assert.Empty(await _plans.ListAsync(SubscriptionStatus.Active));
    }
}

/// <summary>CR-019: two bookings made at the same moment must not both take the last included visit.</summary>
public class CarePlanConcurrencyTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"eldercare-plan-race-{Guid.NewGuid():N}.db");
    private string Cs => $"Data Source={_path};Pooling=False;Default Timeout=30";
    private AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Cs).Options);

    public void Dispose()
    {
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm", _path + "-journal" })
            if (File.Exists(f)) File.Delete(f);
    }

    [Fact]
    public async Task ConcurrentBookings_NeverExceedTheAllowance()
    {
        const int racers = 6;
        int elderId, familyId, nurseId;
        // CR-022: a fixed mid-month clock, so "tomorrow" is never in the next (unpaid) month.
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 10, 6, 0, 0, TimeSpan.Zero));
        var when = clock.Now.UtcDateTime.AddDays(1);
        using (var db = NewDb())
        {
            db.Database.Migrate();
            var family = new User { FullName = "F", Email = "f@x.com", Phone = "+971 50 000 0004", Role = UserRole.Family, Country = Country.UAE };
            db.Add(family);
            db.SaveChanges();
            var elder = await new FamilyService(db, clock).AddElderAsync(family.Id,
                new UpsertManagedElderRequest("Mother", "9000000005", Country.India, "1 Road", "Kothrud", "Pune", "411038", null, null));
            var plans = new CarePlanService(db, clock);
            var sub = await plans.RequestAsync(family.Id, elder.Id, db.CarePlans.Single().Id);
            await plans.ActivateAsync(sub.Id);
            nurseId = db.Services.Single(s => s.Name == "Nurse Home Visit (vitals & medicines)").Id;
            // 3 of the 4 nurse visits used already: exactly one racer may get the last one.
            var svc = new BookingService(db, clock);
            for (var i = 0; i < 3; i++)
                Assert.True((await svc.CreateAsync(elder.Id, new CreateBookingRequest(nurseId, when, null, null, null, null, null), family.Id)).CoveredByPlan);
            (elderId, familyId) = (elder.Id, family.Id);
        }

        using var gate = new Barrier(racers);
        var results = await Task.WhenAll(Enumerable.Range(0, racers).Select(_ => Task.Run(async () =>
        {
            using var db = NewDb(); // own context + own connection
            var svc = new BookingService(db, clock);
            gate.SignalAndWait();
            return await svc.CreateAsync(elderId, new CreateBookingRequest(nurseId, when, null, null, null, null, null), familyId);
        })));

        Assert.Single(results, b => b.CoveredByPlan);
        Assert.All(results.Where(b => !b.CoveredByPlan), b => Assert.Equal("INR", b.Currency));
        using var check = NewDb();
        var month = CareCalendar.MonthOf(Country.India, when);
        Assert.Equal(4, await check.Bookings.CountAsync(b => b.CoveredByPlan && b.ElderId == elderId
            && b.ScheduledAt >= month.Start && b.ScheduledAt < month.End));
    }
}
