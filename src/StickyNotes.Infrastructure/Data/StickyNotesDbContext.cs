using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StickyNotes.Core.Entities;

namespace StickyNotes.Infrastructure.Data;

public sealed class StickyNotesDbContext(DbContextOptions<StickyNotesDbContext> options) : DbContext(options)
{
    public DbSet<Media> Media => Set<Media>();

    public DbSet<Note> Notes => Set<Note>();

    public DbSet<SyncState> SyncStates => Set<SyncState>();

    public DbSet<User> Users => Set<User>();

    public static StickyNotesDbContext CreateReadOnly(string databaseFilePath)
    {
        return Create(databaseFilePath, SqliteOpenMode.ReadOnly);
    }

    public static StickyNotesDbContext CreateReadWrite(string databaseFilePath)
    {
        return Create(databaseFilePath, SqliteOpenMode.ReadWrite);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset?>().HaveConversion<TicksConverter>();
        configurationBuilder.Properties<Guid>().HaveConversion<string>();
    }

    private static StickyNotesDbContext Create(string databaseFilePath, SqliteOpenMode mode)
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databaseFilePath,
            Mode = mode,
            Pooling = false
        }.ToString();

        return new StickyNotesDbContext(
            new DbContextOptionsBuilder<StickyNotesDbContext>().UseSqlite(connectionString).Options);
    }
}