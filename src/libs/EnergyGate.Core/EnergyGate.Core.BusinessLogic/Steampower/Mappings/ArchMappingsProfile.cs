using AutoMapper;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.Domen.Entities;
using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Mappings;

/// <summary>Настраивает преобразования сущностей и DTO архивных данных.</summary>
public class ArchMappingsProfile : Profile
{
    public ArchMappingsProfile()
    {
        CreateMap<Arch, ArchDto>().ReverseMap();
        CreateMap<ArchTreeSchema, ArchTreeSchemaDto>()
            .ForMember(target => target.Data, options => options.MapFrom(source => ParseDataType(source.Data)))
            .ForMember(target => target.Node, options => options.Ignore());
        CreateMap<ArchTreeSchemaDto, ArchTreeSchema>()
            .ForMember(target => target.Data, options => options.MapFrom(source => ToDatabaseData(source.Data)));
        CreateMap<TreeSchema, TreeSchemaDto>().ReverseMap();
    }

    private static DataType ParseDataType(string? value) => value?.ToLowerInvariant() switch
    {
        "power" => DataType.Power,
        "energy" => DataType.Energy,
        _ => DataType.None
    };

    private static string? ToDatabaseData(DataType value) => value switch
    {
        DataType.Power => "power",
        DataType.Energy => "energy",
        _ => null
    };
}
