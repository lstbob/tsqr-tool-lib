using System.Data;
using TSQR.ToolLibrary.Domain;
using TSQR.ToolLibrary.Domain.Aggregates.ToolAggregate;
using TSQR.ToolLibrary.Infrastructure.Persistence.Relational.Abstractions;

namespace TSQR.ToolLibrary.IntegrationTests.Support;

public sealed class StaleReadToolRepository(
    IToolRepository inner,
    IDbConnectionFactory connectionFactory,
    ConcurrentWriteHook hook) : IRepository<Tool, ToolId>
{
    public async Task<Tool?> GetByIdAsync(ToolId id, CancellationToken cancellationToken = default)
    {
        var tool = await inner.GetByIdAsync(id, cancellationToken);

        if (tool is not null && hook.TryConsume())
            TouchRow(id);

        return tool;
    }

    public Task AddAsync(Tool entity, CancellationToken cancellationToken = default) =>
        inner.AddAsync(entity, cancellationToken);

    public void Update(Tool entity) => inner.Update(entity);

    public void Delete(Tool entity) => inner.Delete(entity);

    private void TouchRow(ToolId id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Tools SET Description = Description WHERE Id = @Id";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "Id";
        parameter.DbType = DbType.Int32;
        parameter.Value = id.Value;
        command.Parameters.Add(parameter);

        command.ExecuteNonQuery();
    }
}
