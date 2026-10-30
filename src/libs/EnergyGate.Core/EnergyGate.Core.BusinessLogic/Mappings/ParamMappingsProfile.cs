using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

/// <summary>Настраивает преобразования сущностей и DTO параметров приборов.</summary>
public class ParamMappingsProfile: Profile
{
    public ParamMappingsProfile()
    {
        CreateMap<Param, ParamDto>();
        CreateMap<ParamDto, Param>();
    }
}
