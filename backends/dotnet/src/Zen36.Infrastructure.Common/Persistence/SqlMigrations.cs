using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Zen36.Infrastructure.Common.Persistence;

/// <summary>One versioned SQL file from db/postgres/migrations/&lt;schema&gt;/NNN_name.sql.</summary>
public sealed record SqlMigration(int Version, string Name, string Sql)
{
    public string Checksum { get; } = ComputeChecksum(Sql);

    /// <summary>SHA-256 (lower-case hex) of the text with line endings as \n and no BOM, so Windows and Linux
    /// checkouts give the same value. The Java runner must compute it the same way.</summary>
    public static string ComputeChecksum(string sql)
    {
        var normalized = sql.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}

public static partial class SqlMigrationSource
{
    /// <summary>
    /// Loads the migrations a module embeds with LogicalName "migrations/&lt;schema&gt;/NNN_name.sql"
    /// (see the module csproj). Fails on bad names, duplicates or gaps, so mistakes show at build/test time.
    /// </summary>
    public static IReadOnlyList<SqlMigration> FromAssembly(Assembly assembly, string schema)
    {
        var prefix = $"migrations/{schema}/";
        var migrations = new List<SqlMigration>();

        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
        {
            var fileName = Path.GetFileNameWithoutExtension(resource[prefix.Length..]);
            var match = FileName().Match(fileName);
            if (!match.Success)
            {
                throw new InvalidOperationException($"Migration file '{fileName}.sql' must be named NNN_lower_case_words.sql.");
            }

            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            migrations.Add(new SqlMigration(int.Parse(match.Groups[1].Value), fileName, reader.ReadToEnd()));
        }

        migrations.Sort((a, b) => a.Version.CompareTo(b.Version));
        for (var i = 0; i < migrations.Count; i++)
        {
            if (migrations[i].Version != i + 1)
            {
                throw new InvalidOperationException(
                    $"Migrations for schema '{schema}' must be numbered 001, 002, ... without gaps or duplicates; found {migrations[i].Name}.");
            }
        }

        return migrations;
    }

    [GeneratedRegex("^([0-9]{3})_[a-z0-9_]+$")]
    private static partial Regex FileName();
}

/// <summary>
/// Applies plain SQL migrations to one schema, following the runner contract in db/postgres/migrations/README.md
/// (advisory lock, schema_migrations history with checksums, one transaction per file). The Java backend
/// implements the same contract, so either backend can continue a database the other one created.
/// </summary>
public sealed partial class SqlMigrator(ILogger<SqlMigrator> logger)
{
    private const string Runner = "zen36-dotnet";

    public async Task MigrateAsync(string connectionString, string schema, IReadOnlyList<SqlMigration> migrations, CancellationToken cancellationToken)
    {
        if (!SchemaName().IsMatch(schema))
        {
            throw new ArgumentException($"Invalid schema name '{schema}'.", nameof(schema));
        }

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ExecuteAsync(connection, null, "SELECT pg_advisory_lock(hashtext('zen36.migrations'))", cancellationToken);

        try
        {
            await ExecuteAsync(connection, null, $"""
                CREATE SCHEMA IF NOT EXISTS {schema};
                CREATE TABLE IF NOT EXISTS {schema}.schema_migrations (
                    version     integer      PRIMARY KEY,
                    name        text         NOT NULL,
                    checksum    char(64)     NOT NULL,
                    applied_by  text         NOT NULL,
                    applied_at  timestamptz  NOT NULL DEFAULT now(),
                    runner      text         NOT NULL
                );
                """, cancellationToken);

            var applied = await ReadAppliedAsync(connection, schema, cancellationToken);
            var byVersion = migrations.ToDictionary(m => m.Version);

            foreach (var (version, (name, checksum)) in applied)
            {
                if (!byVersion.TryGetValue(version, out var file))
                {
                    throw new InvalidOperationException($"{schema}: migration {name} is applied in the database but its file is missing.");
                }

                if (!string.Equals(file.Checksum, checksum.Trim(), StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"{schema}: migration {name} was changed after it was applied. Never edit an applied migration; add a new file.");
                }
            }

            foreach (var migration in migrations.Where(m => !applied.ContainsKey(m.Version)))
            {
                logger.LogInformation("Applying migration {Schema}/{Migration}", schema, migration.Name);
                await using var tx = await connection.BeginTransactionAsync(cancellationToken);
                await ExecuteAsync(connection, tx, migration.Sql, cancellationToken);

                await using var record = new NpgsqlCommand(
                    $"INSERT INTO {schema}.schema_migrations (version, name, checksum, applied_by, runner) VALUES (@v, @n, @c, current_user, @r)",
                    connection,
                    tx);
                record.Parameters.AddWithValue("v", migration.Version);
                record.Parameters.AddWithValue("n", migration.Name);
                record.Parameters.AddWithValue("c", migration.Checksum);
                record.Parameters.AddWithValue("r", Runner);
                await record.ExecuteNonQueryAsync(cancellationToken);

                await tx.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            await ExecuteAsync(connection, null, "SELECT pg_advisory_unlock(hashtext('zen36.migrations'))", CancellationToken.None);
        }
    }

    private static async Task<Dictionary<int, (string Name, string Checksum)>> ReadAppliedAsync(NpgsqlConnection connection, string schema, CancellationToken ct)
    {
        var applied = new Dictionary<int, (string, string)>();
        await using var cmd = new NpgsqlCommand($"SELECT version, name, checksum FROM {schema}.schema_migrations", connection);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            applied[reader.GetInt32(0)] = (reader.GetString(1), reader.GetString(2));
        }

        return applied;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction? tx, string sql, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, connection, tx);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    [GeneratedRegex("^[a-z_][a-z0-9_]*$")]
    private static partial Regex SchemaName();
}
