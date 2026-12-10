using Microsoft.EntityFrameworkCore;
using EnergyGate.Core.Domen.Entities;
using System.IO.Ports;
using System.Text.Json;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using EnergyGate.Core.Domen.Contracts;

namespace EnergyGate.Core.DataAccess.Context;

/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>

public class VirtualPortConfiguration : IEntityTypeConfiguration<VirtualPort>
{
    public void Configure(EntityTypeBuilder<VirtualPort> modelBuilder)
    {
        modelBuilder.HasMany(c => c.AccPoints)
           .WithOne(e => e.VirtualPorts);
      
        modelBuilder
                  .Property(e => e.Family)
            .HasConversion(
                v => v.ToString(),
                v => (PortsFamily)Enum.Parse(typeof(PortsFamily), v));
        modelBuilder
            .Property(e => e.Connect)
            .HasConversion(
                v => v.ToString(),
                v => (ConnectFamily)Enum.Parse(typeof(ConnectFamily), v));
        modelBuilder.Property(e => e.Api)
            .HasConversion(
                value => JsonSerializer.Serialize(value),
                value => JsonSerializer.Deserialize<PortApiOptions>(value));
        modelBuilder.Property(e => e.Alias)
            .HasConversion(
                value => JsonSerializer.Serialize(value),
                value => JsonSerializer.Deserialize<PortAliasOptions>(value));
        modelBuilder.Property(e => e.Coordinates)
            .HasConversion(
                value => SerializeCoordinates(value),
                value => DeserializeCoordinates(value));
        modelBuilder
   .Property(e => e.IsPoll)
         .HasConversion(
             v => v ? 'y' : 'n',
             v => v.Equals('n') ? false : true);
    }

    private static readonly JsonSerializerOptions CoordinatesJsonOptions = new(JsonSerializerDefaults.Web);

    private static string? SerializeCoordinates(VirtualPortCoordinates? coordinates)
    {
        if (coordinates is null)
            return null;

        coordinates.Validate();
        return JsonSerializer.Serialize(coordinates, CoordinatesJsonOptions);
    }

    private static VirtualPortCoordinates? DeserializeCoordinates(string? coordinatesJson)
    {
        if (string.IsNullOrWhiteSpace(coordinatesJson))
            return null;

        using var document = JsonDocument.Parse(coordinatesJson);
        var coordinates = document.RootElement.ValueKind switch
        {
            JsonValueKind.Array => null,
            JsonValueKind.Object => document.RootElement.Deserialize<VirtualPortCoordinates>(CoordinatesJsonOptions),
            JsonValueKind.Null => null,
            _ => throw new JsonException("Coordinates must be a JSON object or null.")
        };

        coordinates?.Validate();

        return coordinates;
    }
}
/// <summary>Настраивает связи и преобразования полей точки учёта.</summary>
public class AccPointConfiguration : IEntityTypeConfiguration<AccPoint>
{
    public void Configure(EntityTypeBuilder<AccPoint> modelBuilder)
    {
        modelBuilder          
                   .HasMany(c => c.Params)
           .WithOne(e => e.AccPoints);
   
        modelBuilder
           .Property<string>("com_port");
        modelBuilder.Property(e => e.Data).HasConversion(
            value => value == DataType.Power ? "power" : value == DataType.Energy ? "energy" : null,
            value => value == "power" ? DataType.Power : value == "energy" ? DataType.Energy : DataType.None);
    modelBuilder
           .Property(e => e.Parity)
           .HasConversion(
               v => v.ToString(),
               v => (Parity)Enum.Parse(typeof(Parity), v));
        modelBuilder
        .Property(e => e.K_use_db)
           .HasConversion(
               v => v ? 'Y' : 'N',
               v => v.Equals('N') ? false : true);
        modelBuilder
       .Property(e => e.Active)
          .HasConversion(
              v => v ? 'y' : 'n',
              v => v.Equals('n') ? false : true);
        modelBuilder
         .Property(e => e.IsPoll)
            .HasConversion(
                v => v ? 'n' : 'y',
                v => v.Equals('n') ? true : false);
        modelBuilder
       .Property(e => e.Auto)
          .HasConversion(
              v => v ? 'r' : 'w',
              v => v.Equals('r') ? true : false);
        modelBuilder
       .Property(e => e.IsHexPass)
          .HasConversion(
              v => v ? 'y' : 'n',
              v => v.Equals('n') ? false : true);
        modelBuilder
     .Property(e => e.U1)
        .HasConversion(
            v => v ? 1 : 0,
            v => v.Equals(0) ? false : true);
        modelBuilder.HasQueryFilter(b => b.Active.Equals(true));
    }
}
/// <summary>Настраивает сущность типа прибора.</summary>
public class DevTypeConfiguration : IEntityTypeConfiguration<DevType>
{
    public void Configure(EntityTypeBuilder<DevType> modelBuilder) { }
}
