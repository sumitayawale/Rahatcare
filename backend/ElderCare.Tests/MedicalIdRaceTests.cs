using System.Data.Common;
using ElderCare.Api.Data;
using ElderCare.Api.Domain;
using ElderCare.Api.Dtos;
using ElderCare.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ElderCare.Tests;

/// <summary>
/// Batch A review (CR-029): two first saves of the same elder's Medical ID at the same moment, from two contexts
/// (e.g. the elder and their family member). The second must become an update, not a 500.
/// Simulated deterministically: right after context A has looked and found no Medical ID, context B saves one.
/// </summary>
public class MedicalIdRaceTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"eldercare-medical-race-{Guid.NewGuid():N}.db");
    private string Cs => $"Data Source={_path};Pooling=False;Default Timeout=30";

    private sealed class SaveFromOtherContextAfterLookup(Func<Task> otherSave) : DbCommandInterceptor
    {
        private bool _done;
        public bool OtherSaved { get; private set; }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (!_done && command.CommandText.Contains("FROM \"MedicalInfos\"", StringComparison.Ordinal))
            {
                _done = true;
                // Read A's (empty) result first, so the other context can write (WAL: readers don't block writers).
                var table = new System.Data.DataTable();
                table.Load(result);
                await otherSave();
                OtherSaved = true;
                return table.CreateDataReader();
            }
            return result;
        }
    }

    public void Dispose()
    {
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" })
            if (File.Exists(f)) File.Delete(f);
    }

    [Fact]
    public async Task ConcurrentFirstSaves_SecondBecomesAnUpdate()
    {
        int elderId;
        using (var setup = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Cs).Options))
        {
            setup.Database.Migrate();
            setup.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
            var elder = new User { FullName = "Kamala", Email = "k@x.com", Role = UserRole.Elder, AddressLine = "1 Road", Locality = "Camp", City = "Pune", Pincode = "411001" };
            setup.Add(elder);
            setup.SaveChanges();
            elderId = elder.Id;
        }
        static UpsertMedicalIdRequest Req(string allergies) => new(BloodGroup.OPositive, allergies, null, null, null, null, null, null, null);

        using var other = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Cs).Options);
        var interceptor = new SaveFromOtherContextAfterLookup(() => new MedicalIdService(other, TimeProvider.System).UpsertAsync(elderId, Req("from family")));
        using var first = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Cs).AddInterceptors(interceptor).Options);

        var result = await new MedicalIdService(first, TimeProvider.System).UpsertAsync(elderId, Req("from elder"));

        Assert.True(interceptor.OtherSaved); // the family's save really happened in between
        Assert.Equal("from elder", result.Allergies); // last save wins, as for any edit
        using var check = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Cs).Options);
        var rows = await check.MedicalInfos.AsNoTracking().Where(m => m.ElderId == elderId).ToListAsync();
        Assert.Single(rows);
        Assert.Equal("from elder", rows[0].Allergies);
    }
}
