namespace EnergyGate.Common.Enums;
public enum PollMode
{
    None,
    Mercury201_ZU,
    Mercury234_15,
    All
}

public enum Intervals
{
    Cycled = -1,
    Timered = 15
}
public enum TimerPolling
{
    PowerFirst = 11,
    PowerSecond = 26,
    PowerThird = 41,
    Energy = 56
}
public enum Status
{
    Unknown,
    Success,
    TimedOut,
    NotFound,
    Found,
    IsPolling,
    Failed,
    Initialized,
    IsRunning,
    Stopped,
    Waited
}
public enum Unit
{
    None,
    Port,
    Point
}

public enum ConnectFamily
{
    WinSerial,
    LinuxSerial,
    Tcp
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
