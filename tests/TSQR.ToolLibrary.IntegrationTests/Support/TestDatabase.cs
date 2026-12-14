using Npgsql;

namespace TSQR.ToolLibrary.IntegrationTests.Support;

internal sealed class TestDatabase(string connectionString)
{
    public async Task<T?> ScalarAsync<T>(string sql, params (string Name, object? Value)[] args)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = CreateCommand(connection, sql, args);

        var value = await command.ExecuteScalarAsync();
        if (value is null or DBNull)
            return default;

        if (value is T typed)
            return typed;

        return (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T));
    }

    public async Task<IReadOnlyList<T>> ColumnAsync<T>(string sql, params (string Name, object? Value)[] args)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = CreateCommand(connection, sql, args);
        await using var reader = await command.ExecuteReaderAsync();

        var values = new List<T>();
        while (await reader.ReadAsync())
            values.Add((T)Convert.ChangeType(reader.GetValue(0), typeof(T)));

        return values;
    }

    public async Task<int> ExecuteAsync(string sql, params (string Name, object? Value)[] args)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = CreateCommand(connection, sql, args);

        return await command.ExecuteNonQueryAsync();
    }

    private static NpgsqlCommand CreateCommand(
        NpgsqlConnection connection,
        string sql,
        (string Name, object? Value)[] args)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in args)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);

        return command;
    }
}
