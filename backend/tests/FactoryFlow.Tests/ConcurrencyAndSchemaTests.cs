using FactoryFlow.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryFlow.Tests;

public class ConcurrencyTests
{
    [Fact]
    public async Task Second_writer_on_the_same_material_gets_a_conflict()
    {
        await using var app = new TestApp();
        await using var first = app.NewDb();
        await using var second = app.NewDb();
        var a = await first.Materials.SingleAsync(m => m.Code == "MAT-GO");
        var b = await second.Materials.SingleAsync(m => m.Code == "MAT-GO");

        a.Stock -= 10;
        await first.SaveChangesAsync();

        b.Stock -= 10; // based on a stale read
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal(390, await app.StockOf("MAT-GO"));
    }
}

/// <summary>The hand-written migration must build exactly the schema EF Core derives from the model.</summary>
public class MigrationSchemaTests
{
    private const string SchemaQuery = """
        SELECT 'col ' || table_name || '.' || column_name || ' ' || data_type || coalesce('(' || character_maximum_length || ')', '') || ' ' || is_nullable
          FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'
        UNION ALL
        SELECT 'con ' || tc.table_name || ' ' || tc.constraint_type || ' ' || tc.constraint_name
          FROM information_schema.table_constraints tc
         WHERE tc.table_schema = 'public' AND tc.table_name <> '__EFMigrationsHistory' AND tc.constraint_type <> 'CHECK'
        UNION ALL
        SELECT 'chk ' || conname || ' ' || pg_get_constraintdef(oid) FROM pg_constraint WHERE contype = 'c' AND connamespace = 'public'::regnamespace
        UNION ALL
        SELECT 'idx ' || indexdef FROM pg_indexes WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'
        """;

    private static async Task<List<string>> SchemaOf(string connection, bool migrate)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureDeletedAsync();
        if (migrate) await db.Database.MigrateAsync();
        else await db.Database.EnsureCreatedAsync();
        var rows = await db.Database.SqlQueryRaw<string>(SchemaQuery).ToListAsync();
        await db.Database.EnsureDeletedAsync();
        return rows.Order().ToList();
    }

    [Fact]
    public async Task Migration_matches_model()
    {
        if (TestApp.Postgres is not { } pg) return; // PostgreSQL only (runs in CI)
        var migrated = await SchemaOf($"{pg};Database=ff_schema_migrate", migrate: true);
        var modeled = await SchemaOf($"{pg};Database=ff_schema_model", migrate: false);
        Assert.Equal(modeled, migrated);
    }
}
