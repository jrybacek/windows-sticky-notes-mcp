using StickyNotes.Infrastructure.Data;

namespace StickyNotes.Infrastructure.Tests.Data;

public class SqliteDatabaseTests
{
    [Fact]
    public void ForeignKeys_AreEnabledByDefault()
    {
        using var database = NoteDatabase.Create();
        using var connection = SqliteDatabase.OpenReadOnly(Path.Combine(database.Directory, database.FileName));
        using var statement = connection.Prepare("PRAGMA foreign_keys");

        Assert.True(statement.Step());
        Assert.Equal(1L, statement.GetInt64(0));
    }

    [Fact]
    public void OpenReadOnly_MissingFile_ThrowsSqliteDatabaseException()
    {
        using var database = new NoteDatabase();
        var missingPath = Path.Combine(database.Directory, database.FileName);

        Assert.Throws<SqliteDatabaseException>(() => SqliteDatabase.OpenReadOnly(missingPath));
    }

    [Fact]
    public void Prepare_InvalidSql_ThrowsSqliteDatabaseException()
    {
        using var database = NoteDatabase.Create();
        using var connection = SqliteDatabase.OpenReadOnly(Path.Combine(database.Directory, database.FileName));

        Assert.Throws<SqliteDatabaseException>(() => connection.Prepare("SELECT * FROM NoSuchTable"));
    }

    [Fact]
    public void RoundTripsNullEmptyUtf8GuidBoolAndInt64()
    {
        using var database = NoteDatabase.Create();
        var path = Path.Combine(database.Directory, database.FileName);
        var id = Guid.CreateVersion7();
        var timestamp = new DateTimeOffset(2025, 3, 15, 12, 30, 45, TimeSpan.Zero);

        using (var writeDb = SqliteDatabase.OpenReadWrite(path))
        {
            using var insert = writeDb.Prepare(
                "INSERT INTO Note (Id, CreatedAt, UpdatedAt, DeletedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme) " +
                "VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10)");
            insert.BindGuid(1, id);
            insert.BindDateTimeOffset(2, timestamp);
            insert.BindDateTimeOffset(3, null);
            insert.BindDateTimeOffset(4, null);
            insert.BindBool(5, false);
            insert.BindBool(6, true);
            insert.BindGuid(7, null);
            insert.BindText(8, string.Empty);
            insert.BindText(9, "Caf\u00E9 \u2615");
            insert.BindText(10, null);
            insert.ExecuteNonQuery();
        }

        using var readDb = SqliteDatabase.OpenReadOnly(path);
        using var select = readDb.Prepare(
            "SELECT Id, CreatedAt, UpdatedAt, IsFutureNote, IsOpen, ParentId, RemoteId, Text, Theme FROM Note WHERE Id = ?1");
        select.BindGuid(1, id);

        Assert.True(select.Step());
        Assert.Equal(id, select.GetGuid(0));
        Assert.Equal(timestamp, select.GetDateTimeOffset(1));
        Assert.Null(select.GetDateTimeOffset(2));
        Assert.False(select.GetBool(3));
        Assert.True(select.GetBool(4));
        Assert.Null(select.GetNullableGuid(5));
        Assert.Equal(string.Empty, select.GetString(6));
        Assert.Equal("Caf\u00E9 \u2615", select.GetString(7));
        Assert.Null(select.GetString(8));
        Assert.False(select.Step());
    }

    [Fact]
    public void Transaction_Rollback_UndoesWrites()
    {
        using var database = NoteDatabase.Create();
        var path = Path.Combine(database.Directory, database.FileName);

        using (var db = SqliteDatabase.OpenReadWrite(path))
        {
            db.ExecuteNonQuery("BEGIN IMMEDIATE");
            using var insert = db.Prepare("INSERT INTO Note (Id, Text) VALUES (?1, ?2)");
            insert.BindGuid(1, Guid.CreateVersion7());
            insert.BindText(2, "temporary");
            insert.ExecuteNonQuery();
            db.ExecuteNonQuery("ROLLBACK");
        }

        using var context = database.Open();
        Assert.Empty(context.NoteRows);
    }
}
