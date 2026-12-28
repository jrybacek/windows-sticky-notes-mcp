using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations.Schema;

namespace StickyNotesMcp.Tests;

internal sealed class NoteDatabase : IDisposable
{
    public string Directory { get; } = System.IO.Directory.CreateTempSubdirectory("sticky_test_").FullName;

    public string FileName { get; } = $"{Guid.NewGuid():N}.sqlite";

    public void Dispose()
    {
        System.IO.Directory.Delete(Directory, true);
    }

    public static NoteDatabase Create(params NoteRow[] rowList)
    {
        var database = new NoteDatabase();
        using var context = new NoteRowContext(Path.Combine(database.Directory, database.FileName));
        context.Database.EnsureCreated();
        context.AddRange(rowList);
        context.SaveChanges();
        return database;
    }

    private sealed class NoteRowContext(string databaseFilePath) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite($"Data Source={databaseFilePath};Pooling=False");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<NoteRow>();
        }
    }
}

[Table("Note")]
internal sealed record NoteRow(string? Text, long? UpdatedAt, long? DeletedAt = null)
{
    public long? CreatedAt { get; init; } = UpdatedAt;

    public string Id { get; init; } = Guid.NewGuid().ToString();
}