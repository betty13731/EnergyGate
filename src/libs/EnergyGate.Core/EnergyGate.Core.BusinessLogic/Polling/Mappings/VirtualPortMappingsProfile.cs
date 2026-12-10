using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

/// <summary>Настраивает преобразования сущностей и DTO виртуальных портов.</summary>
public class VirtualPortMappingsProfile: Profile
{
    public VirtualPortMappingsProfile()
    {
        CreateMap<VirtualPort, VirtualPortDto>()
            .ForMember(destination => destination.AvailableCounterCount, options => options.Ignore())
            .ForMember(destination => destination.UnavailableCounterCount, options => options.Ignore());
        CreateMap<VirtualPortDto, VirtualPort>()
          .ForMember(destination => destination.IsPoll, options => options.Ignore());
    }
}
