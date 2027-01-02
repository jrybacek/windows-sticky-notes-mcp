# Configuration

The server works without any settings. It only reads your notes unless you change the mode.

## Mode

| Setting | Default | Meaning |
| --- | --- | --- |
| `StickyNotes__Mode` | `ReadOnly` | `ReadOnly` offers only `get_sticky_notes`. `ReadWrite` also offers the tools that create, edit and delete notes. |
| `StickyNotes__AllowChanges` | *(not set)* | `true` means `ReadWrite` and `false` means `ReadOnly`. If it's set, `StickyNotes__Mode` is ignored. The Claude Desktop extension uses it for its **Let Claude change my notes** switch. |

In `ReadOnly` mode the other tools don't exist for your client, and the server never closes Sticky Notes or changes its database. With any other value for either setting, the server doesn't start.

> [!IMPORTANT]
> In `ReadWrite` mode, Sticky Notes closes and reopens for a second or two with each change, because the app reads its database only when it starts. See the [limitations](../README.md#limitations) before you turn it on.

Set the mode in the same places as the database location below, and restart your MCP client. The [README](../README.md#let-your-assistant-change-your-notes) has examples.

## Database location

The database **location** is configurable at runtime via environment variables, under the `StickyNotes` section:

| Setting | Default | Meaning |
| --- | --- | --- |
| `StickyNotes__SourceDirectory` | *(auto)* | Folder containing `plum.sqlite`. |
| `StickyNotes__DatabaseFileName` | `plum.sqlite` | Database file name. |

Set these in your MCP client's server config (an `env` block, e.g. in `.claude.json` or `config.toml`) if you're running a downloaded release exe — this is the primary way to override the database location without rebuilding.

If you use the downloaded exe, an `appsettings.json` in the same folder as it works too. An `appsettings.json` in the folder the server is started from is ignored, so a project you open can't change these settings. In the file, the settings go inside a `StickyNotes` section, without the `StickyNotes__` prefix:

```json
{ "StickyNotes": { "Mode": "ReadWrite" } }
```

An environment variable wins over the file.

## Customizing the schema (if your version differs)

The schema has changed across Sticky Notes versions. The table and column names are verified against 6.x and come from [`src/StickyNotes.Core/Entities/Note.cs`](../src/StickyNotes.Core/Entities/Note.cs) and its base classes: `[Table("Note")]` names the table, and each property has its column's name. Writing also uses the `Media`, `SyncState` and `User` tables, which have their own classes in the same folder. If your install differs, change `[Table]` or add a `[Column("...")]` attribute, and rebuild — this requires building from source; see [CONTRIBUTING.md](../CONTRIBUTING.md).

## Inspecting your own schema

Copy the DB out and open it in [DB Browser for SQLite](https://sqlitebrowser.org/):

```powershell
$src = "$env:LOCALAPPDATA\Packages\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe\LocalState"
$dst = "$env:TEMP\sticky_inspect"
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item "$src\plum.sqlite","$src\plum.sqlite-wal","$src\plum.sqlite-shm" $dst -ErrorAction SilentlyContinue
```
