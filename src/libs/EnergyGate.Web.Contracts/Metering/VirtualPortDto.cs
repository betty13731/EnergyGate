namespace EnergyGate.Web.Contracts.Metering;

public sealed record VirtualPortDto(
    int Id,
    string Name,
    string NetAddress,
    PortCoordinatesDto? Coordinates,
    string Location,
    int Order,
    string Family,
    int ReqInterval,
    PortAliasDto Alias,
    PortApiDto? Api,
    string Connect,
    int AvailableCounterCount,
    int UnavailableCounterCount,
    IReadOnlyList<AccPointDto> AccPoints);

public sealed record PortCoordinatesDto(PortSchematicCoordinatesDto? Schematic);
public sealed record PortSchematicCoordinatesDto(double X, double Y);
public sealed record PortAliasDto(string Alias, string Alias1);
public sealed record PortApiDto(string User, string Password, string Port, string PortNumber);

public sealed record AccPointDto(
    int Id,
    string Name,
    int Addr,
    int Speed,
    string Parity,
    string? Password,
    float Ktu,
    float Kti,
    bool K_use_db,
    float Klf,
    uint? Order,
    float Cnst,
    int VariantIspoln,
    bool U1,
    float? K,
    string Data,
    int DevTypeId,
    bool Auto,
    bool IsPoll,
    bool Active,
    DateTime? DeviceDate,
    DateTime? LogDate,
    int? Dev_cnst,
    int VirtualPortId,
    bool IsHexPass,
    DevTypeDto? DevTypes,
    IReadOnlyList<ParamDto> Params);

public sealed record DevTypeDto(int Id, string Name);
public sealed record ParamDto(int Id, int AccPointId, int TagId);

public sealed record PortAvailabilityDto(int PortId, string Status);
public sealed record PortCounterDto(int Id, string Name, int Address, bool Active);
