using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

/// <summary>Настраивает преобразования сущностей и DTO архивных данных.</summary>
public class ArchMappingsProfile : Profile
{
    public ArchMappingsProfile()
    {
        CreateMap<TreeSchema, TreeSchemaDto>().ReverseMap();
    }
}
