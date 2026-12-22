using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.DeviceFactory.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.Services;

/// <summary>Собирает клиентские операции из бизнес-сервисов текущего процесса.</summary>
public class DirectDataGateway(
    IPollingDataGateway data,
    ISteampowerBusinessService steampower,
    IVirtualPortService virtualPorts,
    ITreeSchemaCrudService treeSchema,
    IDbContextFactory<DevicesContext> devicesContextFactory,
    IDbContextFactory<ArchivesContext> archivesContextFactory,
    DbConnectionOptions dbOptions,
    ArchiveDbOptions archiveDbOptions,
    ILogger<DirectDataGateway> logger) : IDataGateway
{
    public IPollingDataGateway Data { get; } = data;
    public ISteampowerBusinessService Steampower { get; } = steampower;
    public IVirtualPortService VirtualPorts { get; } = virtualPorts;
    public ITreeSchemaCrudService TreeSchema { get; } = treeSchema;

    public async Task<IReadOnlyList<DatabaseAvailabilityDto>> CheckDatabaseAvailabilityAsync(
        DatabaseAvailabilityScope scope,
        CancellationToken cancellationToken = default)
    {
        if (scope is not (DatabaseAvailabilityScope.Primary or DatabaseAvailabilityScope.All))
            throw new ArgumentOutOfRangeException(nameof(scope), scope, "Неизвестный набор баз данных для проверки.");

        var primaryCheck = CheckPrimaryDatabaseAsync(cancellationToken);
        if (scope == DatabaseAvailabilityScope.Primary)
            return [await primaryCheck];

        var archiveCheck = archivesContextFactory.CheckAvailabilityAsync(
            "Архивная БД",
            archiveDbOptions.Server ?? string.Empty,
            archiveDbOptions.Port,
            cancellationToken,
            logger, archiveDbOptions.Database);

        return await Task.WhenAll(primaryCheck, archiveCheck);
    }

    private Task<DatabaseAvailabilityDto> CheckPrimaryDatabaseAsync(CancellationToken cancellationToken) =>
        devicesContextFactory.CheckAvailabilityAsync(
            "Основная БД",
            dbOptions.Server ?? string.Empty,
            dbOptions.Port,
            cancellationToken,
            logger, dbOptions.Database);
}
