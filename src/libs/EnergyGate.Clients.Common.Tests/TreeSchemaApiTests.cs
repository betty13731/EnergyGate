using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.WebApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TreeSchemaApiTests
{
    [TestMethod]
    public async Task TreeSchema_AcceptedDoesNotConfirmWrites()
    {
        using var client = new HttpClient(new AcceptedHandler()) { BaseAddress = new Uri("http://localhost") };
        var tree = new HttpDataGateway(client).TreeSchema;
        const DocumentType doc = DocumentType.BalanceTemplate;
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => tree.CreateAsync(new() { DocId = doc, Name = "Создание" }));
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => tree.UpdateAsync(new() { DocId = doc, Id = 1, Name = "Правка" }));
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => tree.DeleteAsync(doc, 1));
    }

    private class AcceptedHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted));
    }

    [TestMethod]
    public async Task TreeSchema_PersistsChangesAcrossDocumentsAndProtectsBranches()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var factory = new PooledDbContextFactory<ArchivesContext>(
            new DbContextOptionsBuilder<ArchivesContext>().UseSqlite(connection).Options);
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        var builder = DevelopmentTestApi.CreateBuilder();
        builder.Services.AddSingleton<IDbContextFactory<ArchivesContext>>(factory);
        await using var app = builder.Build();
        app.MapEnergyGateApi();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        IDataGateway gateway = new HttpDataGateway(client);
        const DocumentType balance = DocumentType.BalanceTemplate;
        const DocumentType spp = DocumentType.SppTemplate;
        var direct = app.Services.GetRequiredService<ITreeSchemaCrudService>();
        var first = await direct.CreateAsync(new() { DocId = balance, Name = "Баланс", Sign = TreeSign.Plus });
        var second = await gateway.TreeSchema.CreateAsync(new() { DocId = spp, Name = "СПП", Sign = TreeSign.Reference });
        Assert.AreNotEqual(first.Id, second.Id);
        Assert.AreEqual(TreeSign.Plus, first.Sign);
        Assert.AreEqual(TreeSign.Reference, second.Sign);
        Assert.AreEqual(TreeSign.Plus, (await gateway.TreeSchema.GetByIdAsync(first.Id))?.Sign);

        var tree = gateway.TreeSchema;
        async Task Reject(HttpStatusCode status, Func<Task> action)
        {
            var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(action);
            Assert.AreEqual(status, error.StatusCode);
        }

        await Reject(HttpStatusCode.BadRequest, () => tree.CreateAsync(new() { DocId = balance, Name = " " }));
        await Reject(HttpStatusCode.BadRequest, () => tree.DeleteAsync(balance, 0));
        await Reject(HttpStatusCode.Conflict, () => tree.CreateAsync(new() { DocId = balance, ParentId = second.Id, Name = "Ошибка" }));
        Assert.AreEqual(2, (await tree.GetAllAsync()).Count);
        var child = await tree.CreateAsync(new()
        {
            DocId = balance, ParentId = first.Id, Name = " Точка ", Type = ObjectType.Point,
            Sign = TreeSign.Minus, Koe = 1.25, Kod1C = "01"
        });
        Assert.AreEqual("Точка", (await tree.GetByIdAsync(child.Id))?.Name);
        Assert.AreEqual(TreeSign.Minus, (await tree.GetByIdAsync(child.Id))?.Sign);
        Assert.AreEqual(1.25, (await tree.GetByDocumentAndIdAsync(balance, child.Id))?.Koe);
        Assert.IsNull(await tree.GetByDocumentAndIdAsync(spp, child.Id));
        Assert.AreEqual(2, (await tree.GetAllAsync(balance)).Count);
        Assert.AreEqual(first.Id, (await tree.GetChildrenAsync(balance, 0)).Single().Id);
        Assert.AreEqual(child.Id, (await tree.GetChildrenAsync(balance, first.Id)).Single().Id);
        await Reject(HttpStatusCode.Conflict, () => tree.DeleteAsync(balance, first.Id));
        await Reject(HttpStatusCode.Conflict, () => tree.UpdateAsync(new()
        {
            Id = first.Id, DocId = balance, Name = "Цикл", ParentId = child.Id
        }));
        Assert.AreEqual("Баланс", (await tree.GetByIdAsync(first.Id))?.Name);

        var move = new UpdateTreeSchemaDto
        {
            Id = child.Id, DocId = balance, Name = "Перенос", Type = child.Type, Sign = TreeSign.Reference
        };
        var moved = await tree.UpdateAsync(move);
        Assert.AreEqual("Перенос", moved?.Name);
        Assert.AreEqual(TreeSign.Reference, moved?.Sign);
        var movedEntity = await db.TreeSchema.SingleAsync(row => row.Id == child.Id);
        Assert.IsNull(movedEntity.Parent);
        Assert.AreEqual(TreeSign.Reference, movedEntity.Sign);
        Assert.IsFalse(await tree.DeleteAsync(spp, child.Id));
        Assert.IsTrue(await tree.DeleteAsync(balance, child.Id));
        Assert.IsNull(await tree.GetByIdAsync(child.Id));
        Assert.IsNull(await tree.UpdateAsync(move));
        Assert.IsFalse(await tree.DeleteAsync(balance, child.Id));

        const DocumentType unified = DocumentType.BalanceTotal;
        var root = await tree.CreateAsync(new() { DocId = unified, Name = "Дебаланс", Type = ObjectType.Object });
        var branch = await tree.CreateAsync(new() { DocId = unified, ParentId = root.Id, Name = "Ветка", Type = ObjectType.Group });
        await Reject(HttpStatusCode.Conflict, () => tree.CreateAsync(new() { DocId = unified, Name = "Второй корень" }));
        await Reject(HttpStatusCode.Conflict, () => tree.UpdateAsync(new()
        {
            Id = branch.Id, DocId = unified, Name = branch.Name, Type = branch.Type
        }));
        await Reject(HttpStatusCode.Conflict, () => tree.UpdateAsync(new()
        {
            Id = root.Id, DocId = unified, Name = root.Name, Type = ObjectType.Group
        }));
        Assert.IsTrue(await tree.DeleteAsync(unified, branch.Id));
        await Reject(HttpStatusCode.Conflict, () => tree.DeleteAsync(unified, root.Id));

        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_insert BEFORE INSERT ON tree_schema BEGIN SELECT RAISE(ABORT, 'test'); END");
        await Reject(HttpStatusCode.ServiceUnavailable, () => tree.CreateAsync(new() { DocId = balance, Name = "Сбой" }));
        Assert.AreEqual(3, await db.TreeSchema.CountAsync());
    }
}
