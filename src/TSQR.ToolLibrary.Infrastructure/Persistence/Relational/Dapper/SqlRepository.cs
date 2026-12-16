using Npgsql;
using TSQR.ToolLibrary.Domain.Aggregates.FineAccountAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Dapper;

public class SqlRepository<TEntity, TId>(
    ISqlUnitOfWork uow,
    ISqlEntityMapping<TEntity, TId> mapping,
    ISqlDialect dialect,
    IDomainEventCollector eventCollector,
    ICurrentCommunity currentCommunity)
    : IRelationalRepository<TEntity, TId>
    where TEntity : Entity<TId>, IAggregateRoot
    where TId : ValueObject
{
    public IUnitOfWork UnitOfWork => uow;
    protected ISqlConnection Database => uow.Connection;
    protected ICurrentCommunity CurrentCommunity => currentCommunity;
    protected ISqlDialect Dialect => dialect;

    public virtual Task<TEntity?> GetByIdAsync(
        TId id,
        CancellationToken cancellationToken = default
    )
    {
        return mapping.GetByIdAsync(uow.Connection, id, currentCommunity.CommunityId.Value);
    }

    public virtual async Task AddAsync(
        TEntity entity,
        CancellationToken cancellationToken = default
    )
    {
        var db = uow.Connection;
        var sql = mapping.InsertSql + dialect.SelectInsertedIdSuffix;
        object? databaseId;
        try
        {
            databaseId = await db.ExecuteScalarAsync<object>(
                sql,
                mapping.ToInsertParameters(entity));
        }
        catch (PostgresException ex)
            when (entity is FineAccount
                && ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new ConcurrencyConflictException(mapping.TableName);
        }

        if (databaseId is null)
        {
            throw new InvalidOperationException(
                $"Insert for {typeof(TEntity).Name} did not return an identifier.");
        }

        entity.SetAssignedId(mapping.CreateId(databaseId));
        entity.SetRowVersion(await mapping.GetRowVersionAsync(db, entity.Id));
        eventCollector.Track(entity);
    }

    public virtual void Update(TEntity entity)
    {
        var db = uow.Connection;
        var newRowVersion = db.ExecuteScalar<long>(
            mapping.UpdateSql,
            mapping.ToUpdateParameters(entity));

        if (newRowVersion == 0)
        {
            throw new ConcurrencyConflictException(mapping.TableName);
        }

        entity.SetRowVersion(newRowVersion);
        eventCollector.Track(entity);
    }

    public virtual void Delete(TEntity entity)
    {
        var db = uow.Connection;
        var affectedRows = db.Execute(
            mapping.DeleteSql,
            mapping.ToDeleteParameters(entity));

        if (affectedRows == 0)
        {
            throw new ConcurrencyConflictException(mapping.TableName);
        }
    }
}
