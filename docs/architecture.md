# Architecture

## How it reads safely

The Sticky Notes DB runs in WAL mode and the app keeps it open. To avoid lock contention or inconsistent reads, the server **copies** `plum.sqlite` (plus its `-wal` and `-shm` sidecars — the most recent edits often live in the WAL) to a temp directory, opens the copy **read-only**, queries it, and deletes the copy. It never opens the live database for anything but a file copy.

The copy is opened without connection pooling. A pooled connection keeps the file open after the query, so Windows would refuse to delete the copy and your notes would stay in the temp folder.

## Layers

Dependencies point inward only. Core references nothing, Application and Infrastructure reference Core, and the server references both.

| Project | Holds |
| --- | --- |
| `StickyNotes.Core` | The `Note` entity, and the interfaces for everything outside: `INoteRepository` and `INoteTextCleanerService`. |
| `StickyNotes.Application` | `NoteService`, the rules for every source of notes: it leaves out blank ones, sorts the newest first and returns `NoteModel`s. |
| `StickyNotes.Infrastructure` | `NoteRepository`, which copies and queries the database with EF Core (LINQ, no raw SQL). `StickyNotesDbContext`, `DatabaseSnapshot` for the copy, `NoteTextCleanerService` for the app's formatting codes, and `StickyNotesOptions` for the database location. |
| `StickyNotes.Mcp` | `Program.cs`, the `get_sticky_notes` tool in `StickyNotesTools`, and `NoteViewModel`, the shape clients receive. |

`AddApplication` and `AddInfrastructure` register each layer's own classes. When the server starts, it checks that every registered class can be made and that the mappings are complete.

## Decisions

- **`NoteRepository` has no generic base repository.** It reads another app's database through a new copy on every call, so there is no shared context to inherit and nothing to save.
- **`NoteRepository` removes the formatting codes, not `NoteService`.** The codes are how the local database stores text. Another source would have its own format.
- **Clients see only `text` and `updatedAt`.** `NoteViewModel` hides the other members with `[JsonIgnore]`. The local `Id` in particular isn't the Id Microsoft's own services use for the same note, so a client shouldn't start to rely on it.
- **`Note` is also the map of the local table.** Its `Id` must be a GUID, or the read fails. A member the table doesn't have needs `[NotMapped]`.
- **Times can be missing.** Sticky Notes stores them as .NET ticks (100 ns since 0001-01-01 UTC) in columns that allow null. `TicksConverter` turns a value that isn't a valid time into null instead of failing the whole read.
- **The tool's name is set explicitly**, so a change to the MCP SDK's naming can't rename it.
- **The tool gets its services through its constructor.** The MCP SDK shows a method parameter it can't fill to clients as an input, so a missing registration would change the tool.
- **The tool doesn't catch exceptions.** The MCP SDK logs them and gives the client an error result.

## Formatting codes

Sticky Notes 6.x stores a note's text with control words, a little like RTF:

```text
\id=<guid> \b bold \b0 \ul underline \ul0 \i italic \i0 \l list-bullet
```

A control word is a backslash, letters, optional digits (`\b0`) and an optional value (`\id=<guid>`) that ends at a space or the next backslash. Real newlines separate blocks. `NoteTextCleanerService` removes the control words and the extra spaces they leave, and keeps the line breaks.
