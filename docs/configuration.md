# Configuration

## Database location

The database **location** is configurable at runtime via environment variables, under the `StickyNotes` section:

| Setting | Default | Meaning |
| --- | --- | --- |
| `StickyNotes__SourceDirectory` | *(auto)* | Folder containing `plum.sqlite`. |
| `StickyNotes__DatabaseFileName` | `plum.sqlite` | Database file name. |

Set these in your MCP client's server config (an `env` block, e.g. in `.claude.json` or `config.toml`) if you're running a downloaded release exe — this is the primary way to override the database location without rebuilding.

If you're running a build from source, an `appsettings.json` in the folder the server is started from works too. MCP clients choose that folder, so the environment variables are more reliable.

## Customizing the schema (if your version differs)

The schema has changed across Sticky Notes versions. The table and column names are verified against 6.x and come from [`src/StickyNotesMcp.Core/Entities/Note.cs`](../src/StickyNotesMcp.Core/Entities/Note.cs) and its base classes: `[Table("Note")]` names the table, and each property has its column's name (`Id`, `Text`, `CreatedAt`, `UpdatedAt`, `DeletedAt`). If your install differs, change `[Table]` or add a `[Column("...")]` attribute, and rebuild — this requires building from source; see [CONTRIBUTING.md](../CONTRIBUTING.md).

## Inspecting your own schema

Copy the DB out and open it in [DB Browser for SQLite](https://sqlitebrowser.org/):

```powershell
$src = "$env:LOCALAPPDATA\Packages\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe\LocalState"
$dst = "$env:TEMP\sticky_inspect"
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item "$src\plum.sqlite","$src\plum.sqlite-wal","$src\plum.sqlite-shm" $dst -ErrorAction SilentlyContinue
```
