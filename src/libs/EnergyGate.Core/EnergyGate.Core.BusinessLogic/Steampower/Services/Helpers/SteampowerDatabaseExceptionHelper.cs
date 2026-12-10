using System.Data.Common;

namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerDatabaseExceptionHelper
{
    public static bool IsDatabaseException(Exception exception) =>
        exception is DbException || exception.InnerException is DbException;
}
