using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using Frappe.Platform.Modules;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// Each module has a schema of its own and none points at another nor queries it: in the database that the migrations of
/// all of them leave, and in the SQL that each one carries. What a module really sends is checked in each of its tests.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed partial class SchemaTests(HostsApp app)
{
    private const string KeysAcrossSchemas = """
        SELECT coalesce(string_agg(key.conname, ', ' ORDER BY key.conname), '')
        FROM pg_constraint AS key
        JOIN pg_class AS child ON child.oid = key.conrelid
        JOIN pg_class AS parent ON parent.oid = key.confrelid
        WHERE key.contype = 'f' AND child.relnamespace <> parent.relnamespace
        """;

    /// <summary>
    /// Row-level security does not look at a foreign key: by its id alone, a row could hang from one of another tenant. One
    /// that is by its id alone may stay next to the one that carries the tenant, until a release takes it away.
    /// The tables of the platform are not here: a line of the audit may be of no tenant, and only the platform writes them.
    /// </summary>
    private const string KeysWithoutTheirTenant = """
        WITH keys AS (
          SELECT key.*, key.convalidated AND key.conenforced AND EXISTS (
            SELECT 1
            FROM unnest(key.conkey, key.confkey) AS pair (child, parent)
            WHERE pair.child = child.attnum AND pair.parent = parent.attnum
          ) AS carries
          FROM pg_constraint AS key
          JOIN pg_attribute AS child ON child.attrelid = key.conrelid AND child.attname = 'tenant_id'
          JOIN pg_attribute AS parent ON parent.attrelid = key.confrelid AND parent.attname = 'tenant_id'
          WHERE key.contype = 'f' AND key.connamespace <> 'platform'::regnamespace
        )
        SELECT coalesce(string_agg(one.conrelid::regclass || '.' || one.conname, ', ' ORDER BY one.conname), '')
        FROM keys AS one
        WHERE NOT one.carries AND NOT EXISTS (
          SELECT 1
          FROM keys AS other
          WHERE other.carries AND other.conrelid = one.conrelid AND other.confrelid = one.confrelid
            AND other.conkey @> one.conkey AND other.confkey @> one.confkey
            AND cardinality(other.conkey) = cardinality(one.conkey) + 1
        )
        """;

    private static readonly string[] Modules = ["orders", "identity", "geo"];

    [Test]
    public async Task NoForeignKey_GoesFromOneSchemaToAnother() =>
        await Assert.That(await app.ScalarAsOwnerAsync<string>(KeysAcrossSchemas)).IsEmpty();

    [Test]
    public async Task ForeignKeyThatDoes_IsFound()
    {
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var key = new NpgsqlCommand(
            $"""
            CREATE TABLE widgets.crossing (country varchar(2) CONSTRAINT fk_crossing REFERENCES geo.countries (id));
            {KeysAcrossSchemas};
            """,
            connection,
            transaction
        );

        await Assert.That(await key.ExecuteScalarAsync()).IsEqualTo("fk_crossing");
    }

    [Test]
    public async Task EveryForeignKey_BetweenTwoTablesOfATenant_CarriesTheTenant() =>
        await Assert.That(await app.ScalarAsOwnerAsync<string>(KeysWithoutTheirTenant)).IsEmpty();

    [Test]
    public async Task ForeignKeyThatDoesNot_IsFound_AlsoWhenAnotherOneOnlyLooksLikeIt()
    {
        await using var connection = new NpgsqlConnection(app.OwnerConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var key = new NpgsqlCommand(
            $"""
            CREATE TABLE widgets.parents (
              id uuid PRIMARY KEY, tenant_id uuid, kind int, UNIQUE (tenant_id, id), UNIQUE (tenant_id, id, kind)
            );
            CREATE TABLE widgets.children (
              tenant_id uuid,
              kind int,
              alone_id uuid CONSTRAINT fk_1_alone REFERENCES widgets.parents (id),
              replaced_id uuid CONSTRAINT fk_replaced REFERENCES widgets.parents (id),
              unread_id uuid,
              wider_id uuid CONSTRAINT fk_3_by_id_next_to_a_wider_one REFERENCES widgets.parents (id),
              CONSTRAINT fk_with_tenant FOREIGN KEY (tenant_id, replaced_id) REFERENCES widgets.parents (tenant_id, id),
              CONSTRAINT fk_wider FOREIGN KEY (tenant_id, wider_id, kind) REFERENCES widgets.parents (tenant_id, id, kind)
            );
            ALTER TABLE widgets.children ADD CONSTRAINT fk_2_nobody_read_its_rows
              FOREIGN KEY (tenant_id, unread_id) REFERENCES widgets.parents (tenant_id, id) NOT VALID;
            {KeysWithoutTheirTenant};
            """,
            connection,
            transaction
        );

        await Assert
            .That(await key.ExecuteScalarAsync())
            .IsEqualTo(
                "widgets.children.fk_1_alone, widgets.children.fk_2_nobody_read_its_rows, widgets.children.fk_3_by_id_next_to_a_wider_one"
            );
    }

    [Test]
    public async Task NoModule_CarriesSqlOfAnotherSchema()
    {
        var modules = app.Services.GetServices<ModuleDescriptor>().ToList();
        var names = modules.ConvertAll(module => module.Name);
        var sql = modules
            .SelectMany(module => module.Assemblies.SelectMany(TextsOf), (module, text) => (module.Name, Text: text))
            .Where(one => Sql().IsMatch(one.Text))
            .ToList();

        var crossed = sql.Where(one => SchemaBoundary.Crossed(one.Name, one.Text, names).Count > 0);

        await Assert.That(sql).IsNotEmpty();
        await Assert.That(crossed.Select(one => $"{one.Name}: {one.Text}").ToArray()).IsEmpty();
    }

    [Test]
    [Arguments("SELECT s.id FROM identity.subjects AS s", "identity")]
    [Arguments("SELECT 1 FROM \"identity\".\"subjects\"", "identity")]
    [Arguments("SELECT 1 FROM Identity . subjects", "identity")]
    [Arguments("SELECT 1 FROM orders.orders AS o JOIN geo.countries AS g ON g.code = o.country", "geo")]
    [Arguments("SELECT o.identity FROM orders.orders AS o WHERE o.geo = $1", "")]
    [Arguments("SELECT 1 FROM orders.orders -- as identity.subjects does\nWHERE type = 'geo.country'", "")]
    [Arguments("SELECT 1 /* identity.subjects */ FROM platform.audit_entries", "")]
    public async Task SchemaOfAnother_IsFound_WhereverSqlNamesIt(string sql, string crossed) =>
        await Assert.That(string.Join(',', SchemaBoundary.Crossed("orders", sql, Modules))).IsEqualTo(crossed);

    /// <summary>Every text that the code of an assembly holds.</summary>
    private static List<string> TextsOf(Assembly assembly)
    {
        using var file = new PEReader(File.OpenRead(assembly.Location));
        var reader = file.GetMetadataReader();
        List<string> texts = [];
        for (var next = reader.GetNextHandle(default(UserStringHandle)); !next.IsNil; next = reader.GetNextHandle(next))
        {
            texts.Add(reader.GetUserString(next));
        }

        return texts;
    }

    [GeneratedRegex(
        @"\b(SELECT|INSERT|UPDATE|DELETE|FROM|JOIN|REFERENCES|TABLE)\b",
        RegexOptions.ExplicitCapture,
        1000
    )]
    private static partial Regex Sql();
}
