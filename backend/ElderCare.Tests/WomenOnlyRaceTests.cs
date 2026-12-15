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
/// Batch C review (CR-032): the caregiver's gender changes after AcceptAsync's women-only pre-check but before the atomic
/// UPDATE. The UPDATE itself must refuse (403, booking stays open). Simulated with an interceptor, like RevokeRaceTests.
/// </summary>
public class WomenOnlyRaceTests : IDisposable
{
    private sealed class ChangeGenderBeforeBookingUpdate : DbCommandInterceptor
    {
        public int? CaregiverId { get; set; }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (CaregiverId is int id && command.CommandText.TrimStart().StartsWith("UPDATE \"Bookings\"", StringComparison.Ordinal))
            {
                CaregiverId = null; // once
                using var change = command.Connection!.CreateCommand();
                change.Transaction = command.Transaction;
                change.CommandText = $"UPDATE \"Users\" SET \"Gender\" = 'Male' WHERE \"Id\" = {id}";
                change.ExecuteNonQuery();
            }
            return ValueTask.FromResult(result);
        }
    }

    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly ChangeGenderBeforeBookingUpdate _interceptor = new();
    private readonly AppDbContext _db;
    private readonly BookingService _svc;
    private readonly User _elder, _caregiver;
    private readonly ServiceOffering _bath;

    public WomenOnlyRaceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).AddInterceptors(_interceptor).Options);
        _db.Database.Migrate();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 1, PriceAed = 1 };
        _elder = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder, AddressLine = "1 Road", Locality = "Camp", City = "Pune", Pincode = "411001" };
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true, Gender = CaregiverGender.Female };
        _db.AddRange(_bath, _elder, _caregiver);
        _db.SaveChanges();
        _svc = new BookingService(_db, TimeProvider.System);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    [Fact]
    public async Task GenderChangedBeforeTheUpdate_AcceptRefusedWith403_BookingStaysOpen()
    {
        var b = await _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, DateTime.UtcNow.AddDays(1), null, null, null, null, null, WomenOnly: true));
        _interceptor.CaregiverId = _caregiver.Id;
        var ex = await Assert.ThrowsAsync<BookingException>(() => _svc.AcceptAsync(b.Id, _caregiver.Id));
        Assert.Equal((403, "This visit is for women caregivers only"), (ex.StatusCode, ex.Message));
        Assert.Null(_interceptor.CaregiverId); // the change really happened in between
        var after = await _db.Bookings.AsNoTracking().SingleAsync(x => x.Id == b.Id);
        Assert.Equal((BookingStatus.Requested, (int?)null), (after.Status, after.CaregiverId));
    }

    [Fact]
    public async Task NotWomenOnly_SameRace_StillAccepted()
    {
        var b = await _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, DateTime.UtcNow.AddDays(1), null, null, null, null, null, WomenOnly: false));
        _interceptor.CaregiverId = _caregiver.Id;
        Assert.Equal(BookingStatus.Accepted, (await _svc.AcceptAsync(b.Id, _caregiver.Id)).Status);
    }
}
