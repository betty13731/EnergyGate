using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Core.Domen;

namespace EnergyGate.Core.BusinessLogic.Mappings;

public class DevTypeMappingsProfile: Profile
{
    public DevTypeMappingsProfile()
    {
        CreateMap<DevType, DevTypeDto>();
        CreateMap<DevTypeDto, DevType>();
    }
}
