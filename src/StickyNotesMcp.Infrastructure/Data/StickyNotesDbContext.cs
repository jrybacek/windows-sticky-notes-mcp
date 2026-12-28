using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StickyNotesMcp.Core.Entities;

namespace StickyNotesMcp.Infrastructure.Data;

public sealed class StickyNotesDbContext(DbContextOptions<StickyNotesDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes => Set<Note>();

    public static StickyNotesDbContext CreateReadOnly(string databaseFilePath)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databaseFilePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();

        return new StickyNotesDbContext(
            new DbContextOptionsBuilder<StickyNotesDbContext>().UseSqlite(connectionString).Options);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<TicksConverter>();
    }
}