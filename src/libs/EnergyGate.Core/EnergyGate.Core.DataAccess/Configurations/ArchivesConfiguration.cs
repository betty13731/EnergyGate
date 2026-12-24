using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Common.Enums;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnergyGate.Core.DataAccess.Context;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>

/// <summary>Связывает заголовок периода archs со строками архивного дерева.</summary>
public class ArchConfiguration : IEntityTypeConfiguration<Arch>
{
    public void Configure(EntityTypeBuilder<Arch> modelBuilder)
    {
        modelBuilder.Property(e => e.Choice).HasConversion(
            value => value == ArchivePeriod.FirstDecade ? "d1" : value == ArchivePeriod.SecondDecade ? "d2" : "m",
            value => value == "d1" ? ArchivePeriod.FirstDecade : value == "d2" ? ArchivePeriod.SecondDecade : ArchivePeriod.Monthly);
        modelBuilder.HasKey(e => new { e.Choice, e.Date });

        modelBuilder.HasMany(e => e.ArchTreeSchemas)
            .WithOne(e => e.Archive)
            .HasForeignKey(e => new { e.Choice, e.Date });
    }
}
/// <summary>Настраивает текущее самоссылочное дерево tree_schema.</summary>
public class TreeSchemaConfiguration : IEntityTypeConfiguration<TreeSchema>
{
    public void Configure(EntityTypeBuilder<TreeSchema> modelBuilder)
    {
		modelBuilder.HasIndex(e => new { e.Parent, e.Id })
			.HasAnnotation("Relational:Name", "IX_tree_schema_parent_id");

		modelBuilder.HasOne(e => e.ParentNode)
			.WithMany(e => e.Children)
			.HasForeignKey(e => e.Parent);

        modelBuilder
          .Property(e => e.IsChart)
             .HasConversion(
                 v => v ? 'Y' : 'N',
                v => v.Equals('N') ? false : true);
        modelBuilder
                       .Property(e => e.Type)
                 .HasConversion(
                     v => v.ToString(),
                     v => (ObjectType)Enum.Parse(typeof(ObjectType), v, ignoreCase: true));

        modelBuilder.Property(e => e.Sign).HasConversion(
            sign => sign.HasValue ? sign.Value.ToDatabaseSign() : null,
            value => string.IsNullOrWhiteSpace(value) ? null : value.ToTreeSign());
       
    }
}
/// <summary>Настраивает составной ключ периода и самоссылки arch_tree_schema.</summary>
public class ArchTreeSchemaConfiguration : IEntityTypeConfiguration<ArchTreeSchema>
{
    public void Configure(EntityTypeBuilder<ArchTreeSchema> modelBuilder)
    {
        modelBuilder.HasIndex(e => new { e.Choice, e.Date, e.Parent, e.Id })
            .HasAnnotation("Relational:Name", "IX_arch_tree_schema_choice_date_parent_id");

        modelBuilder.Property(e => e.Choice).HasConversion(
            value => value == ArchivePeriod.FirstDecade ? "d1" : value == ArchivePeriod.SecondDecade ? "d2" : "m",
            value => value == "d1" ? ArchivePeriod.FirstDecade : value == "d2" ? ArchivePeriod.SecondDecade : ArchivePeriod.Monthly);
        modelBuilder.HasKey(e => new { e.Id, e.Date, e.Choice });

        modelBuilder.Property(e => e.Type).HasConversion(
            value => value.ToString(),
            value => (ObjectType)Enum.Parse(typeof(ObjectType), value, ignoreCase: true));

        modelBuilder.Property(e => e.Sign).HasConversion(
            sign => sign.HasValue ? sign.Value.ToDatabaseSign() : null,
            value => string.IsNullOrWhiteSpace(value) ? null : value.ToTreeSign());

		modelBuilder.HasOne(e => e.ParentNode)
			.WithMany(e => e.Children)
			.HasForeignKey(e => new { e.Parent, e.Date, e.Choice })
			.HasPrincipalKey(e => new { e.Id, e.Date, e.Choice });

        modelBuilder
        .Property(e => e.Auto)
           .HasConversion(
               v => (char?)(v.HasValue ? (v.Value ? 'r' : 'w') : null),
               v => (bool?)(v.Equals('r') ? true : (v.Equals('w') ? false : null)));
       
    }
}
