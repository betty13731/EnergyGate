namespace EnergyGate.Core.Domen.Contracts;

public sealed record VirtualPortCoordinates
{
    public SchematicPortCoordinates? Schematic { get; init; }

    public void Validate()
    {
        if (Schematic is { } schematic
            && (!double.IsFinite(schematic.X)
                || !double.IsFinite(schematic.Y)
                || schematic.X is < 0 or > 1
                || schematic.Y is < 0 or > 1))
        {
            throw new ArgumentException("Schematic coordinates must use normalized X/Y values.", nameof(Schematic));
        }
    }
}

public sealed record SchematicPortCoordinates(double X, double Y);
