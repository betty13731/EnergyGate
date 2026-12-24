using EnergyGate.Common.Enums;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class TreeSignDataAccessTests
{
    [TestMethod]
    public void TreeSchemaSignsUseExistingDatabaseCodes()
    {
        using var context = CreateContext();

        AssertDatabaseCodes(context, typeof(TreeSchema));
        AssertDatabaseCodes(context, typeof(ArchTreeSchema));
    }

    private static ArchivesContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ArchivesContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        return new ArchivesContext(options);
    }

    private static void AssertDatabaseCodes(ArchivesContext context, Type entityType)
    {
        var property = context.Model.FindEntityType(entityType)!
            .FindProperty(nameof(TreeSchema.Sign))!;
        var converter = property.GetTypeMapping().Converter!;

        Assert.AreEqual("in", converter.ConvertToProvider(TreeSign.Plus));
        Assert.AreEqual("out", converter.ConvertToProvider(TreeSign.Minus));
        Assert.AreEqual("spr", converter.ConvertToProvider(TreeSign.Reference));
        Assert.IsNull(converter.ConvertToProvider(TreeSign.None));
        Assert.AreEqual(TreeSign.Plus, converter.ConvertFromProvider("in"));
        Assert.AreEqual(TreeSign.Minus, converter.ConvertFromProvider("out"));
        Assert.AreEqual(TreeSign.Reference, converter.ConvertFromProvider("spr"));
        Assert.IsNull(converter.ConvertFromProvider(null));
    }
}
