using AutoMapper;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;

namespace EnergyGate.Core.BusinessLogic.Mappings;

/// <summary>Настраивает преобразования сущностей и DTO архивных данных.</summary>
public class ArchMappingsProfile : Profile
{
    public ArchMappingsProfile()
    {
        CreateMap<TreeSchema, TreeSchemaDto>()
            .ForMember(destination => destination.Sign,
                options => options.MapFrom(source => source.Sign ?? TreeSign.None));
        CreateMap<TreeSchemaDto, TreeSchema>()
            .ForMember(destination => destination.Sign,
                options => options.MapFrom(source => source.Sign))
            .ForMember(destination => destination.ParentNode, options => options.Ignore())
            .ForMember(destination => destination.Children, options => options.Ignore());
    }
}
