namespace EnergyGate.Core.BusinessLogic.Contracts;
public class DevTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; }
  //  public virtual ICollection<AccPointDto> AccPoints { get; set; }
    public override string ToString() => $"{nameof(DevTypeDto)}:{Name}";
}
