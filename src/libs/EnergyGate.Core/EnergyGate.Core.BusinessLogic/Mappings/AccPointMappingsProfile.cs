using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Core.Domen;
namespace EnergyGate.Core.BusinessLogic.Mappings;

public class AccPointMappingsProfile: Profile
{
    public AccPointMappingsProfile()
    {
        CreateMap<AccPoint, AccPointDto>()
            .ForMember(d=>d.AddrArr,map=> map.Ignore())
            .ForMember(d => d.IsUpdated, map => map.Ignore())
            ;

        CreateMap<AccPointDto, AccPoint>()
         // .ForMember(d => d.VirtualPortName, map => map.Ignore())
          .ForMember(d=> d.LastPowerDate,map=>map.Ignore());
    }
}
