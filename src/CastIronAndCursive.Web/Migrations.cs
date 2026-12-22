using Npgsql;

namespace CastIronAndCursive.Web;

internal static class Migrations
{
    public static async Task ApplyAsync(NpgsqlDataSource database)
    {
        await using var connection = await database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var setup = connection.CreateCommand();
        setup.CommandText = """
            select pg_advisory_xact_lock(hashtext('cast-iron-and-cursive/migrations'));
            create table if not exists schema_migrations (
                filename text primary key, applied_at timestamptz not null default now()
            );
            """;
        await setup.ExecuteNonQueryAsync();

        var assembly = typeof(Migrations).Assembly;
        var scripts = assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        foreach (var filename in scripts)
        {
            await using var register = connection.CreateCommand();
            register.CommandText = "insert into schema_migrations (filename) values ($1) on conflict do nothing";
            register.Parameters.AddWithValue(filename);
            if (await register.ExecuteNonQueryAsync() == 0)
                continue;

            using var reader = new StreamReader(assembly.GetManifestResourceStream(filename)!);
            await using var command = connection.CreateCommand();
            command.CommandText = await reader.ReadToEndAsync();
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }
}
