using System.Text.Json;

namespace EnergyGate.Core.BusinessLogic.Contracts;

public class VirtualPortCoordinatesDto
{
    public SchematicPortCoordinatesDto? Schematic { get; set; }
}

public class SchematicPortCoordinatesDto
{
    public int PageIndex { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
}

public static class VirtualPortCoordinatesJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static VirtualPortCoordinatesDto Deserialize(string? coordinatesJson)
    {
        if (string.IsNullOrWhiteSpace(coordinatesJson))
            return new VirtualPortCoordinatesDto();

        using var document = JsonDocument.Parse(coordinatesJson);
        var coordinates = document.RootElement.ValueKind switch
        {
            JsonValueKind.Array => new VirtualPortCoordinatesDto(),
            JsonValueKind.Object => document.RootElement.Deserialize<VirtualPortCoordinatesDto>(Options)
                ?? new VirtualPortCoordinatesDto(),
            JsonValueKind.Null => new VirtualPortCoordinatesDto(),
            _ => throw new JsonException("Coordinates must be a JSON object or null.")
        };

        Validate(coordinates);
        return coordinates;
    }

    public static string Serialize(VirtualPortCoordinatesDto coordinates)
    {
        Validate(coordinates);
        return coordinates.Schematic is null
            ? "null"
            : JsonSerializer.Serialize(coordinates, Options);
    }

    public static void Validate(VirtualPortCoordinatesDto coordinates)
    {
        ArgumentNullException.ThrowIfNull(coordinates);

        if (coordinates.Schematic is { } schematic
            && (schematic.PageIndex < 0
                || !double.IsFinite(schematic.X)
                || !double.IsFinite(schematic.Y)
                || schematic.X is < 0 or > 1
                || schematic.Y is < 0 or > 1))
        {
            throw new ArgumentException("Schematic coordinates must use a non-negative page index and normalized X/Y values.", nameof(coordinates));
        }
    }
}