using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Core.Domen;

namespace EnergyGate.Core.BusinessLogic.Mappings;

public class VirtualPortMappingsProfile: Profile
{
    public VirtualPortMappingsProfile()
    {
        CreateMap<VirtualPort, VirtualPortDto>();
        CreateMap<VirtualPortDto, VirtualPort>();
    }
}
