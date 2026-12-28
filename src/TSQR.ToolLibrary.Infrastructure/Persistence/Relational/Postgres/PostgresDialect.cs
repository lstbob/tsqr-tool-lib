using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Postgres;

public sealed class PostgresDialect : ISqlDialect
{
    public string SelectInsertedIdSuffix => "\nRETURNING Id";
}
