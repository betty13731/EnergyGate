using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Steampower;

public record CalculationReadings(
    IReadOnlyList<PowerReadingDto> PowerReadings,
    IReadOnlyList<EnergyReadingDto> MonthlyEnergyReadings,
    IReadOnlyList<EnergyReadingDto> PreviousEnergyReadings,
    IReadOnlyList<EnergyReadingDto> EnergyStartBoundaryReadings,
    IReadOnlyList<EnergyReadingDto> PowerStartBoundaryReadings,
    IReadOnlyList<EnergyReadingDto> EndBoundaryReadings);
