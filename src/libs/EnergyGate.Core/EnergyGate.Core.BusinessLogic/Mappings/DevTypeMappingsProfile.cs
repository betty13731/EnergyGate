using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

public class DevTypeMappingsProfile: Profile
{
    public DevTypeMappingsProfile()
    {
        CreateMap<DevType, DevTypeDto>();
        CreateMap<DevTypeDto, DevType>();
    }
}
