using System.Data.Common;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ElderCare.Tests;

/// <summary>
/// CR-004 race: the admin revokes the caregiver after BookingService's "is verified?" pre-check but before the
/// atomic UPDATE runs. Simulated with an interceptor that revokes the caregiver just before the next UPDATE on Bookings.
/// </summary>
public class RevokeRaceTests : IDisposable
{
    private sealed class RevokeBeforeBookingUpdate : DbCommandInterceptor
    {
        public int? RevokeCaregiverId { get; set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (RevokeCaregiverId is int id && command.CommandText.TrimStart().StartsWith("UPDATE \"Bookings\"", StringComparison.Ordinal))
            {
                RevokeCaregiverId = null; // once
                using var revoke = command.Connection!.CreateCommand();
                revoke.Transaction = command.Transaction;
                revoke.CommandText = $"UPDATE \"Users\" SET \"IsVerified\" = 0 WHERE \"Id\" = {id}";
                revoke.ExecuteNonQuery();
            }
            return ValueTask.FromResult(result);
        }
    }

    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly RevokeBeforeBookingUpdate _interceptor = new();
    private readonly AppDbContext _db;
    private readonly BookingService _svc;
    private readonly User _elder, _caregiver;
    private readonly ServiceOffering _bath;

    public RevokeRaceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).AddInterceptors(_interceptor).Options);
        _db.Database.Migrate();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 1, PriceAed = 129 };
        _elder = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder, AddressLine = "1 Road", Locality = "Camp", City = "Pune", Pincode = "411001" };
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _db.AddRange(_bath, _elder, _caregiver);
        _db.SaveChanges();
        _svc = new BookingService(_db, TimeProvider.System);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private Task<Booking> Book(DateTime? when = null) =>
        _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, when ?? DateTime.UtcNow.AddDays(1), null, null, null, null, null));

    [Fact]
    public async Task RevokedBetweenCheckAndUpdate_CannotEndUpHoldingAcceptedJob()
    {
        var b = await Book();
        _interceptor.RevokeCaregiverId = _caregiver.Id;

        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _caregiver.Id));
        Assert.Equal(403, ex.StatusCode);
        Assert.Contains("awaiting verification", ex.Message);

        var after = await _svc.GetAsync(b.Id);
        Assert.Equal(BookingStatus.Requested, after.Status);
        Assert.Null(after.CaregiverId);
    }

    [Fact]
    public async Task RevokedBetweenCheckAndUpdate_CannotStartVisit()
    {
        var b = await Book(DateTime.UtcNow.AddMinutes(40)); // inside the 30-minute start window soon enough
        await _svc.AcceptAsync(b.Id, _caregiver.Id);
        var svcLater = new BookingService(_db, new FakeClock(new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero)));
        _interceptor.RevokeCaregiverId = _caregiver.Id;

        var ex = await Assert.ThrowsAsync<BookingException>(() => svcLater.StartAsync(b.Id, _caregiver.Id));
        Assert.Equal(403, ex.StatusCode);
        Assert.Equal(BookingStatus.Accepted, (await _svc.GetAsync(b.Id)).Status);
    }

    [Fact]
    public async Task RevokedBetweenCheckAndUpdate_CannotCompleteVisit()
    {
        var b = await Book(DateTime.UtcNow.AddMinutes(40));
        var svcLater = new BookingService(_db, new FakeClock(new DateTimeOffset(b.ScheduledAt, TimeSpan.Zero)));
        await svcLater.AcceptAsync(b.Id, _caregiver.Id);
        await svcLater.StartAsync(b.Id, _caregiver.Id);
        _interceptor.RevokeCaregiverId = _caregiver.Id;

        var ex = await Assert.ThrowsAsync<BookingException>(() => svcLater.CompleteAsync(b.Id, _caregiver.Id));
        Assert.Equal(403, ex.StatusCode);
        Assert.Equal(BookingStatus.InProgress, (await _svc.GetAsync(b.Id)).Status);
    }

    [Fact]
    public async Task StillVerified_LosingTheRace_Gets409NotForbidden()
    {
        // Sanity: when the update affects 0 rows for another reason, the caregiver still gets 409.
        var other = new User { FullName = "C2", Email = "c2@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _db.Add(other); await _db.SaveChangesAsync();
        var b = await Book();
        await _svc.AcceptAsync(b.Id, other.Id);
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _caregiver.Id));
        Assert.Equal(409, ex.StatusCode);
    }
}
