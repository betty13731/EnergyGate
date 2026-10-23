using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;
namespace EnergyGate.Core.BusinessLogic.Mappings;

public class AccPointMappingsProfile: Profile
{
    public AccPointMappingsProfile()
    {
        CreateMap<AccPoint, AccPointDto>()
            .ForMember(d=>d.AddrArr,map=> map.Ignore())
            .ForMember(d => d.VirtualPorts, map => map.Ignore());

        CreateMap<AccPointDto, AccPoint>()
          .ForMember(d=> d.LastPowerDate,map=>map.Ignore());
    }
}
