using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Core.Domen;

namespace EnergyGate.Core.BusinessLogic.Mappings;

public class ParamMappingsProfile: Profile
{
    public ParamMappingsProfile()
    {
        CreateMap<Param, ParamDto>();

        CreateMap<ParamDto, Param>()
        ;
    }
}
