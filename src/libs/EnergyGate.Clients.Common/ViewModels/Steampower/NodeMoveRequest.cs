namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Описывает перенос узла шаблона к новому родителю.</summary>
public record NodeMoveRequest(NodeViewModel Node, NodeViewModel NewParent);

