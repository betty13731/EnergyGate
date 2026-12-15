using EnergyGate.Core.Domen.Contracts;

namespace EnergyGate.WebApi;

internal sealed record PortCoordinatesCommandRequest(string Action, SchematicPortCoordinates? Coordinates);
