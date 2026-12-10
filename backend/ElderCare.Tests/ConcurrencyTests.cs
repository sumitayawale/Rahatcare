using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ElderCare.Tests;

/// <summary>CR-003: separate DbContexts / connections on one SQLite file race to accept the same booking.</summary>
public class ConcurrencyTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"eldercare-race-{Guid.NewGuid():N}.db");
    private string Cs => $"Data Source={_path};Pooling=False;Default Timeout=30";

    private AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Cs).Options);

    public void Dispose()
    {
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm", _path + "-journal" })
            if (File.Exists(f)) File.Delete(f);
    }

    [Fact]
    public async Task TwoCaregiversAcceptSameBooking_ExactlyOneWins_OthersGet409()
    {
        const int racers = 6;
        int bookingId;
        var caregiverIds = new List<int>();
        using (var db = NewDb())
        {
            db.Database.Migrate();
            var svc = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, PriceInr = 1, PriceAed = 129 };
            var elder = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder, AddressLine = "1 Road", Locality = "Camp", City = "Pune", Pincode = "411001" };
            var cgs = Enumerable.Range(0, racers).Select(i => new User
                { FullName = $"C{i}", Email = $"c{i}@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true }).ToList();
            db.AddRange(svc, elder); db.AddRange(cgs);
            db.SaveChanges();
            var b = await new BookingService(db, TimeProvider.System)
                .CreateAsync(elder.Id, new CreateBookingRequest(svc.Id, DateTime.UtcNow.AddDays(1), null, null, null, null, null));
            bookingId = b.Id;
            caregiverIds.AddRange(cgs.Select(c => c.Id));
        }

        using var gate = new Barrier(racers);
        var tasks = caregiverIds.Select(id => Task.Run(async () =>
        {
            using var db = NewDb(); // own context + own connection
            var svc = new BookingService(db, TimeProvider.System);
            gate.SignalAndWait();
            try { await svc.AcceptAsync(bookingId, id); return (id, ok: true, code: 200); }
            catch (BookingException ex) { return (id, ok: false, code: ex.StatusCode); }
        })).ToList();
        var results = await Task.WhenAll(tasks);

        var winner = Assert.Single(results, r => r.ok);
        Assert.All(results.Where(r => !r.ok), r => Assert.Equal(409, r.code));
        using var check = NewDb();
        var final = await check.Bookings.AsNoTracking().SingleAsync(x => x.Id == bookingId);
        Assert.Equal(BookingStatus.Accepted, final.Status);
        Assert.Equal(winner.id, final.CaregiverId);
    }
}
