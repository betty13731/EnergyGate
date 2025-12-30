namespace EnergyGate.Common.Enums;
public enum Unit
{
    None, 
  //  Connect,
    Port,
    Point
}
public enum PortsFamily
{
    UNKNOWN,
    MOXA,
    USR,
    COM
}
public enum PointsFamily
{
    None,
    Mercury201,
    Mercury230,
    Mercury234,
    SetPsh
}
public enum PointCommandType
{
    GetStatus,
    SetPassword,
    GetSerialNumber,
    GetInfo,
    DeviceDate,
    VariantIspoln,
    KoeTransform,
    TimeIntegr,
    DisableInit,
    CountsEnergy,
    InstantEnergy,
    U1Energy,
    CurrentPointer,
    ReadFromMemory
}
public enum DbCommandType
{
    None = 0,
    UpdateInstant,
    InsertEnergy,
    InsertVoltage,
    InsertError,
    InsertPower,
    InsertInquiry,
    PowerHistorySproc
}
