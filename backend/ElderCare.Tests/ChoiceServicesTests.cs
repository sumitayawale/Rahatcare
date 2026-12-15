using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Tests;

/// <summary>CR-032 (women-only, "ask first" hold, favourites) and CR-033 (physiotherapy skill) matching rules.</summary>
public class ChoiceServicesTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 4, 0, 0, TimeSpan.Zero); // 09:30 IST
    private readonly FakeClock _clock = new(Start);
    private readonly BookingService _svc;
    private readonly CaregiverChoiceService _choices;
    private readonly User _elder, _otherElder, _female, _male, _preferred, _physio;
    private readonly ServiceOffering _bath, _physioSession;

    public ChoiceServicesTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.Migrate();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 500, PriceAed = 129 };
        _physioSession = _db.Services.Single(s => s.Name == "Physiotherapy Session at Home");
        _elder = new User { FullName = "Kamala Devi", Email = "k@x.com", Role = UserRole.Elder, AddressLine = "1 Road", Locality = "Camp", City = "Pune", Pincode = "411001" };
        _otherElder = new User { FullName = "Other", Email = "o@x.com", Role = UserRole.Elder, AddressLine = "2 Road", Locality = "Baner", City = "Pune", Pincode = "411045" };
        _female = new User { FullName = "Anita", Email = "f@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true, Gender = CaregiverGender.Female };
        _male = new User { FullName = "Joseph", Email = "m@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true, Gender = CaregiverGender.Male };
        _preferred = new User { FullName = "Priya", Email = "p@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true, Gender = CaregiverGender.PreferNotToSay };
        _physio = new User { FullName = "Rahul", Email = "r@x.com", Role = UserRole.Caregiver, Skills = "Physiotherapy", IsVerified = true, Gender = CaregiverGender.Male };
        _db.AddRange(_bath, _elder, _otherElder, _female, _male, _preferred, _physio);
        _db.SaveChanges();
        _svc = new BookingService(_db, _clock, new BookingSettings(120));
        _choices = new CaregiverChoiceService(_db, _clock);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private DateTime Now => _clock.Now.UtcDateTime;
    private Task<Booking> Book(User elder, DateTime when, bool? womenOnly = null, int? preferred = null, ServiceOffering? service = null) =>
        _svc.CreateAsync(elder.Id, new CreateBookingRequest((service ?? _bath).Id, when, null, null, null, null, null, womenOnly, preferred));
    private async Task<bool> Sees(User cg, Booking b) => (await _svc.OpenForCaregiverAsync(cg.Id)).Any(x => x.Id == b.Id);

    /// <summary>A completed visit by this caregiver for this elder (the clock is moved and put back).</summary>
    private async Task<Booking> PastVisit(User elder, User cg)
    {
        var b = await Book(elder, Now.AddHours(1));
        await _svc.AcceptAsync(b.Id, cg.Id);
        var saved = _clock.Now;
        _clock.Now = new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero);
        await _svc.StartAsync(b.Id, cg.Id);
        await _svc.CompleteAsync(b.Id, cg.Id);
        _clock.Now = saved;
        return b;
    }

    // ---------- women-only ----------

    [Fact]
    public async Task WomenOnly_VisibleAndAcceptableOnlyByFemaleCaregivers()
    {
        var b = await Book(_elder, Now.AddDays(1), womenOnly: true);
        Assert.True(b.WomenOnly);
        Assert.True(await Sees(_female, b));
        Assert.False(await Sees(_male, b));
        Assert.False(await Sees(_preferred, b)); // "Prefer not to say" is not Female
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _male.Id))).StatusCode);
        Assert.Equal(BookingStatus.Accepted, (await _svc.AcceptAsync(b.Id, _female.Id)).Status);
        Assert.Null(b.ToDto(_female.Id, UserRole.Caregiver).PreferredCaregiverName);
    }

    [Fact]
    public async Task WomenOnly_DefaultsToTheEldersSavedPreference()
    {
        await _choices.SetPreferencesAsync(_elder.Id, new VisitPreferencesRequest(true));
        Assert.True((await _choices.PreferencesAsync(_elder.Id)).WomenCaregiversOnly);
        Assert.True((await Book(_elder, Now.AddDays(1))).WomenOnly);
        Assert.False((await Book(_elder, Now.AddDays(1), womenOnly: false)).WomenOnly); // the box can be unticked
    }

    // ---------- "Ask <name> first" ----------

    [Fact]
    public async Task PreferredCaregiver_HasTheJobForTwoHours_ThenItOpensToAll()
    {
        await PastVisit(_elder, _preferred);
        var b = await Book(_elder, Now.AddDays(1), preferred: _preferred.Id);
        Assert.Equal(Now.AddHours(2), b.PreferredHoldUntil);
        Assert.Equal("Priya", b.ToDto(_elder.Id, UserRole.Elder).PreferredCaregiverName);

        var open = (await _svc.OpenForCaregiverAsync(_preferred.Id)).Single(x => x.Id == b.Id);
        Assert.Equal("Kamala", open.ToOpenJobDto(_preferred.Id).AskedForYouBy); // "⭐ Kamala asked for you"
        Assert.False(await Sees(_female, b));
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _female.Id))).StatusCode);

        _clock.Advance(TimeSpan.FromMinutes(119));
        Assert.False(await Sees(_male, b));
        _clock.Advance(TimeSpan.FromMinutes(1)); // hold over
        Assert.True(await Sees(_male, b));
        Assert.Null((await _svc.OpenForCaregiverAsync(_male.Id)).Single(x => x.Id == b.Id).ToOpenJobDto(_male.Id).AskedForYouBy);
        Assert.Equal(_male.Id, (await _svc.AcceptAsync(b.Id, _male.Id)).CaregiverId);
    }

    [Fact]
    public async Task Hold_EndsAnHourBeforeASoonVisit_OrNotAtAll()
    {
        await PastVisit(_elder, _preferred);
        var soon = await Book(_elder, Now.AddMinutes(90), preferred: _preferred.Id);
        Assert.Equal(Now.AddMinutes(30), soon.PreferredHoldUntil); // min(now + 2 h, visit - 1 h)
        var verySoon = await Book(_elder, Now.AddMinutes(45), preferred: _preferred.Id);
        Assert.Null(verySoon.PreferredHoldUntil); // visit - 1 h is already past: open to everyone now
        Assert.True(await Sees(_male, verySoon));
    }

    [Fact]
    public async Task UnverifiedPreferredCaregiver_DoesNotHoldTheJob_AndReleasingEndsTheHold()
    {
        await PastVisit(_elder, _preferred);
        var b = await Book(_elder, Now.AddDays(1), preferred: _preferred.Id);
        Assert.False(await Sees(_male, b));
        await _svc.SetCaregiverVerifiedAsync(_preferred.Id, false);
        Assert.True(await Sees(_male, b)); // revoked: not held
        await _svc.SetCaregiverVerifiedAsync(_preferred.Id, true);
        Assert.False(await Sees(_male, b));

        await _svc.AcceptAsync(b.Id, _preferred.Id);
        await _svc.ReleaseAsync(b.Id, _preferred.Id); // "Can't make it"
        Assert.True(await Sees(_male, b));
    }

    [Fact]
    public async Task Preferred_MustHaveVisitedBefore_OfferTheService_AndFitWomenOnly()
    {
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => Book(_elder, Now.AddDays(1), preferred: _female.Id))).StatusCode);
        await PastVisit(_otherElder, _female); // a visit for someone else doesn't count
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => Book(_elder, Now.AddDays(1), preferred: _female.Id))).StatusCode);
        await PastVisit(_elder, _male);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => Book(_elder, Now.AddDays(1), womenOnly: true, preferred: _male.Id))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<BookingException>(() => Book(_elder, Now.AddDays(1), preferred: _male.Id, service: _physioSession))).StatusCode);
    }

    // ---------- favourites ----------

    [Fact]
    public async Task PastCaregivers_AreOnlyThoseWhoCompletedAVisit_FavouritesFirst()
    {
        var withMale = await PastVisit(_elder, _male);
        var withPreferred = await PastVisit(_elder, _preferred);
        var accepted = await Book(_elder, Now.AddDays(1));
        await _svc.AcceptAsync(accepted.Id, _female.Id); // accepted, not completed: not a past caregiver
        await PastVisit(_otherElder, _female);              // another elder's caregiver

        var past = await _choices.PastCaregiversAsync(_elder.Id);
        Assert.Equal(new[] { "Joseph", "Priya" }, past.Select(p => p.Name).Order());
        Assert.All(past, p => Assert.False(p.Favourite));

        var fav = await _choices.SetFavouriteAsync(_elder.Id, withMale.Id, true);
        Assert.Equal(("Joseph", true), (fav[0].Name, fav[0].Favourite));
        Assert.Equal(409, (await Assert.ThrowsAsync<BookingException>(() => _choices.SetFavouriteAsync(_elder.Id, accepted.Id, true))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<BookingException>(() => _choices.SetFavouriteAsync(_otherElder.Id, withPreferred.Id, true))).StatusCode);
        Assert.False((await _choices.SetFavouriteAsync(_elder.Id, withMale.Id, false)).Single(p => p.Name == "Joseph").Favourite);
    }

    // ---------- CR-033 ----------

    [Fact]
    public async Task PhysiotherapyJobs_OnlyForPhysioSkilledCaregivers()
    {
        var b = await Book(_elder, Now.AddDays(1), service: _physioSession);
        Assert.Equal((799m, "INR"), (b.Price, b.Currency));
        Assert.True(await Sees(_physio, b));
        Assert.False(await Sees(_female, b));
        Assert.Equal(403, (await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _female.Id))).StatusCode);
        Assert.Equal(_physio.Id, (await _svc.AcceptAsync(b.Id, _physio.Id)).CaregiverId);
        Assert.False(await Sees(_physio, await Book(_elder, Now.AddDays(1)))); // and a physio doesn't get bathing jobs
    }
}
