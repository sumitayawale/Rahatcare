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
    private readonly User _elder, _caregiver, _unverified, _otherElder;
    private readonly ServiceOffering _bath;

    public BookingServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        _bath = new ServiceOffering { Category = ServiceCategory.Bathing, Name = "Bath", Description = "d", DurationMinutes = 60, Price = 500 };
        _elder = new User { FullName = "E", Email = "e@x.com", Role = UserRole.Elder, Address = "Home" };
        _otherElder = new User { FullName = "E2", Email = "e2@x.com", Role = UserRole.Elder, Address = "Home2" };
        _caregiver = new User { FullName = "C", Email = "c@x.com", Role = UserRole.Caregiver, Skills = "Bathing", IsVerified = true };
        _unverified = new User { FullName = "U", Email = "u@x.com", Role = UserRole.Caregiver, Skills = "Bathing" };
        _db.AddRange(_bath, _elder, _otherElder, _caregiver, _unverified);
        _db.SaveChanges();
        _svc = new BookingService(_db, TimeProvider.System);
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private Task<Booking> Book() =>
        _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, DateTime.UtcNow.AddDays(1), null, "Needs help"));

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
            _svc.CreateAsync(_elder.Id, new CreateBookingRequest(_bath.Id, DateTime.UtcNow.AddMinutes(-5), null, null)));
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
}
