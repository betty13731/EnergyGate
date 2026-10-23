using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

public class VirtualPortMappingsProfile: Profile
{
    public VirtualPortMappingsProfile()
    {
        CreateMap<VirtualPort, VirtualPortDto>();
        CreateMap<VirtualPortDto, VirtualPort>()
          .ForMember(destination => destination.IsPoll, options => options.Ignore());
    }
}
