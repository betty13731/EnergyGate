namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Описывает перенос узла шаблона к родителю или в корень дерева.</summary>
public record NodeMoveRequest(NodeViewModel Node, NodeViewModel? NewParent);

