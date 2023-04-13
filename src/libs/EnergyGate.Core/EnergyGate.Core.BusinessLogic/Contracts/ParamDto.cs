namespace EnergyGate.Core.BusinessLogic.Contracts;
public class ParamDto
{
    public int Id { get; set; }
    public int AccPointId { get; set; } = 0;
    public int tag_id { get; set; } = 0;
    public virtual AccPointDto AccPoints { get; set; }
}
