namespace EnergyGate.Core.BusinessLogic.Contracts;

using EnergyGate.Common.Enums;

public class ArchDto
{
    public ArchivePeriod Choice { get; set; } = ArchivePeriod.Monthly;
    public DateTime Date { get; set; }
    public DateTime? DateF { get; set; }

    public virtual ICollection<ArchTreeSchemaDto> ArchTreeSchemas { get; set; } = new List<ArchTreeSchemaDto>();
}
