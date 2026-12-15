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
            .ForMember(destination => destination.AvailableCounterCount, options => options.MapFrom(port =>
                port.AccPoints == null ? 0 : port.AccPoints.Count(point => point.Active)))
            .ForMember(destination => destination.UnavailableCounterCount, options => options.MapFrom(port =>
                port.AccPoints == null ? 0 : port.AccPoints.Count(point => !point.Active)));
        CreateMap<VirtualPortDto, VirtualPort>()
          .ForMember(destination => destination.IsPoll, options => options.Ignore());
    }
}
