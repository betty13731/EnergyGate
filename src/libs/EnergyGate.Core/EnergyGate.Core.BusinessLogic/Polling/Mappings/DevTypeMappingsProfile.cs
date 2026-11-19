using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

/// <summary>Настраивает преобразования сущностей и DTO типов приборов.</summary>
public class DevTypeMappingsProfile: Profile
{
    public DevTypeMappingsProfile()
    {
        CreateMap<DevType, DevTypeDto>();
        CreateMap<DevTypeDto, DevType>();
    }
}
