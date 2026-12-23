using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using System.Text.RegularExpressions;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ArchivePublicationDockerTests
{
    [TestMethod]
    [TestCategory("MySqlDocker")]
    public async Task SaveArchiveSnapshotAsync_WaitsForThePeriodLock()
    {
        var database = Environment.GetEnvironmentVariable("EG_FLOW_DB");
        var expectedUuid = Environment.GetEnvironmentVariable("EG_DOCKER_UUID");
        if (string.IsNullOrWhiteSpace(database)
            || !Regex.IsMatch(database, @"\Aeg_flow_[0-9a-f]{32}\z", RegexOptions.CultureInvariant)
            || !Guid.TryParse(expectedUuid, out var expectedServerUuid)
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("EG_DOCKER_USER"))
            || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("EG_DOCKER_PASSWORD")))
        {
            Assert.Inconclusive("MySQL Docker test requires EG_FLOW_DB, EG_DOCKER_UUID and Docker credentials.");
            return;
        }

        var builder = DevelopmentTestApi.CreateBuilder(useLocalDocker: true);
        var archiveOptions = builder.Services
            .Single(descriptor => descriptor.ServiceType == typeof(ArchiveDbOptions))
            .ImplementationInstance as ArchiveDbOptions;
        Assert.IsNotNull(archiveOptions);
        archiveOptions.Database = database;

        await using var app = builder.Build();
        var archive = app.Services.GetRequiredService<IArchiveDataService>();
        var period = new ReportPeriod(new DateTime(2026, 11, 30), ArchivePeriod.Monthly);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await using var connection = new MySqlConnection(archiveOptions.GetConnectionString());
            await connection.OpenAsync(timeout.Token);
            await using (var identity = new MySqlCommand("SELECT @@server_uuid, DATABASE()", connection))
            await using (var reader = await identity.ExecuteReaderAsync(timeout.Token))
            {
                Assert.IsTrue(await reader.ReadAsync(timeout.Token));
                Assert.AreEqual(expectedServerUuid, Guid.Parse(reader.GetString(0)));
                Assert.AreEqual(database, reader.GetString(1));
            }

            await using (var schema = new MySqlCommand("""
                SELECT COUNT(*)
                FROM information_schema.tables
                WHERE table_schema = DATABASE()
                  AND table_name IN ('archs', 'arch_tree_schema')
                  AND engine = 'InnoDB'
                """, connection))
            {
                Assert.AreEqual(2, Convert.ToInt32(await schema.ExecuteScalarAsync(timeout.Token)));
            }

            await using (var existingRows = new MySqlCommand(
                "SELECT (SELECT COUNT(*) FROM archs) + (SELECT COUNT(*) FROM arch_tree_schema)", connection))
            {
                Assert.AreEqual(0, Convert.ToInt32(await existingRows.ExecuteScalarAsync(timeout.Token)),
                    "The isolated archive database must be empty before the test.");
            }

            var key = FormattableString.Invariant(
                $"EnergyGate:{database}:archive:m:{period.Date:yyyyMMdd}");
            await using var lockCommand = new MySqlCommand("SELECT GET_LOCK(SHA2(@key, 256), 0)", connection);
            lockCommand.Parameters.AddWithValue("@key", key);
            Assert.AreEqual(1, Convert.ToInt32(await lockCommand.ExecuteScalarAsync(timeout.Token)));

            var rows = new[]
            {
                new ArchiveTreeDataDto
                {
                    Level = 0,
                    Id = 1,
                    Name = "Lock test",
                    Type = ObjectType.Group,
                    DocId = DocumentType.BalanceTotal
                }
            };

            Task<DateTime> publication;
            bool waitedForLock;
            try
            {
                publication = archive.SaveArchiveSnapshotAsync(period.Choice, period.Date, rows, timeout.Token);
                await Task.Delay(TimeSpan.FromSeconds(2));
                waitedForLock = !publication.IsCompleted;
            }
            finally
            {
                await using var release = new MySqlCommand("SELECT RELEASE_LOCK(SHA2(@key, 256))", connection);
                release.Parameters.AddWithValue("@key", key);
                Assert.AreEqual(1, Convert.ToInt32(await release.ExecuteScalarAsync(CancellationToken.None)));
            }

            var dateF = await publication;
            Assert.IsTrue(waitedForLock, "The archive write must wait while another connection holds the period lock.");
            Assert.AreEqual((false, (DateTime?)dateF),
                (await archive.GetArchiveHeaderAsync(period.Choice, period.Date, timeout.Token))!.Value);
            var savedRows = await archive.GetArchivedTreeAsync(period.Choice, period.Date, timeout.Token);
            Assert.AreEqual("Lock test", savedRows.Single().Name);
        }
        finally
        {
            if (await archive.ArchiveExistsAsync(period.Choice, period.Date))
                await archive.DeleteArchiveSnapshotAsync(period.Choice, period.Date);
        }
    }
}
