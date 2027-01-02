using Microsoft.EntityFrameworkCore;
using SQLitePCL;
using StickyNotes.Core.Entities;
using System.ComponentModel.DataAnnotations.Schema;

namespace StickyNotes.Infrastructure.Tests;

internal sealed class NoteDatabase : IDisposable
{
    static NoteDatabase()
    {
        raw.SetProvider(new SQLite3Provider_winsqlite3());
    }

    public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("sticky_test_").FullName;

    public string FileName { get; } = $"{Guid.NewGuid():N}.sqlite";

    public void Dispose()
    {
        System.IO.Directory.Delete(Directory, true);
    }

    public static NoteDatabase Create(params NoteRow[] rowList)
    {
        var database = new NoteDatabase();
        using var context = database.Open();
        context.Database.EnsureCreated();
        context.NoteRows.AddRange(rowList);
        context.SaveChanges();
        return database;
    }

    public void Execute(FormattableString sql)
    {
        using var context = Open();
        context.Database.ExecuteSql(sql);
    }

    public NoteRowContext Open()
    {
        return new NoteRowContext(Path.Combine(Directory, FileName));
    }

    internal sealed class NoteRowContext(string databaseFilePath) : DbContext
    {
        public DbSet<Media> Media => Set<Media>();

        public DbSet<NoteRow> NoteRows => Set<NoteRow>();

        public DbSet<SyncState> SyncStates => Set<SyncState>();

        public DbSet<User> Users => Set<User>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<Guid>().HaveConversion<string>();
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite($"Data Source={databaseFilePath};Pooling=False");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Media>().ToTable("Media");
            modelBuilder.Entity<SyncState>().ToTable("SyncState");
            modelBuilder.Entity<User>().ToTable("User");
        }
    }
}

[Table("Note")]
internal sealed record NoteRow(string? Text, long? UpdatedAt, long? DeletedAt = null)
{
    public long? CreatedAt { get; init; } = UpdatedAt;

    public string Id { get; init; } = Guid.NewGuid().ToString();

    public bool? IsFutureNote { get; init; }

    public bool? IsOpen { get; init; }

    public string? ParentId { get; init; }

    public string? RemoteId { get; init; }

    public string? Theme { get; init; }
}