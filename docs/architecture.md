# Architecture

## How it reads safely

The Sticky Notes DB runs in WAL mode and the app keeps it open. To avoid lock contention or inconsistent reads, the server **copies** `plum.sqlite` (plus its `-wal` file, where the most recent edits often live) to a temp directory, opens the copy **read-only**, queries it, and deletes the copy. It never opens the live database for anything but a file copy.

The copy is opened without connection pooling. A pooled connection keeps the file open after the query, so Windows would refuse to delete the copy and your notes would stay in the temp folder.

## How it writes

Only in [`ReadWrite` mode](configuration.md#mode).

The Sticky Notes app keeps your notes in memory. It ignores changes made to the database while it's open, and overwrites them the next time it saves. It reads the database again only when it starts, so `NoteRepository` makes each change like this:

1. **Try it on a copy.** A request that can't work, such as text that isn't in the note, fails here, and the app never closes.
2. **Wait** until the app has been open, and has saved nothing, for three seconds, and there was no keyboard or mouse input for two. The app can take a second to save what you type.
3. **Close the app**, lock the database, check the change against it, and copy it to a new backup.
4. **Change the note**, and add the change to the app's own upload queue, in the same transaction. Once it's saved, the older backup is deleted. Backups are in dated `mcp-backup-…` folders, next to the database.
5. **Open the app again**, even if the change failed. If someone opened it in the meantime, it's closed first, so that it reads the change.

The upload queue is `OutboundQueueJson` in the `SyncState` table:

```json
[{ "type": "update", "localNoteId": "365a1fed-08fc-47a8-8956-0230fe775ffc" }]
```

The type is `create`, `update` or `delete`, and a `delete` also has the note's `remoteNoteId`. When the app starts, it sends each note in the queue to Microsoft. Without the entry, a change stays on this PC until someone edits the note in the app. The format was recorded from version 6.1.4.0 in December 2026.

If another device changed the note in the meantime, Microsoft refuses the upload. The app then fetches the newer version, merges the two and sends the result.

`StickyNotesAppService` closes and opens the app. A lock file makes several servers, one for each MCP client, take turns.

## Layers

Dependencies point inward only. Core references nothing, Application and Infrastructure reference Core, and the server references both.

| Project | Holds |
| --- | --- |
| `StickyNotes.Core` | The entities, one for each table the server uses, `INoteRepository`, the interface for reading and writing notes, and `IStickyNotesAppService`. |
| `StickyNotes.Application` | `NoteService`, the rules for every source of notes: it leaves out blank ones, sorts the newest first, refuses to create a blank one and returns `NoteModel`s. |
| `StickyNotes.Infrastructure` | `NoteRepository`, which reads and changes the database with EF Core (LINQ, no raw SQL). `NoteMarkup` for the app's formatting codes, `StickyNotesAppService` to close and open the app, `StickyNotesDbContext`, `DatabaseSnapshot` for the copy, and `StickyNotesOptions` for the database location. |
| `StickyNotes.Mcp` | `Program.cs`, the tools in `StickyNotesTools` and `StickyNotesWriteTools`, `WithStickyNotesTools`, which offers the second only if changes are allowed, and `NoteViewModel`, the shape clients receive. |

`AddApplication` and `AddInfrastructure` register each layer's own classes. When the server starts, it checks that every registered class can be made and that the mappings are complete.

## Decisions

- **`NoteRepository` has no generic base repository.** It reads another app's database through a new copy on every call, so there is no shared context to inherit.
- **Infrastructure handles the formatting codes, not `NoteService`.** They are how the database stores text.
- **Notes aren't written through Microsoft Graph.** Graph has a [notes API](https://learn.microsoft.com/graph/api/resources/note), but it changes only an outer copy of a note. The apps show an inner document that Graph can't reach. In tests in December 2026, Graph reported success for an update to a note made or edited in the app, and the app never showed it. Notes it created were always gray.
- **Writing is off by default.** It closes the Sticky Notes app and relies on undocumented behavior, so people have to choose it. In `ReadOnly` mode `WithStickyNotesTools` doesn't register `StickyNotesWriteTools`, so there's nothing for a client to call.
- **Settings files are read only from the server's own folder.** An MCP client can start the server in any project's folder, and an `appsettings.json` there must not be able to turn on writing or change which database is used.
- **Clients see only `id`, `text` and `updatedAt`.** `NoteViewModel` hides the other members with `[JsonIgnore]`. The `id` is the local one, which isn't the one Microsoft's own services use for the same note.
- **Replacing text needs the old text, and deleting needs `updatedAt`.** Both make the change fail if the note is no longer what the client read.
- **The entities are also the maps of the local tables.** Each `Id` must be a GUID, or the read fails. A member the table doesn't have needs `[NotMapped]`. GUIDs are saved in small letters, as the app does.
- **Times can be missing.** Sticky Notes stores them as .NET ticks (100 ns since 0001-01-01 UTC) in columns that allow null. `TicksConverter` turns a value that isn't a valid time into null instead of failing the whole read.
- **The tools' names are set explicitly**, so a change to the MCP SDK's naming can't rename them.
- **The tools get their services through their constructor.** The MCP SDK shows a method parameter it can't fill to clients as an input, so a missing registration would change the tool.
- **The tools don't catch exceptions.** The MCP SDK logs them and gives the client an error result without the reason. `ToolErrorFilter` adds the reason for a `NoteOperationException`, because the client needs it to know what to do next.

## Formatting codes

Sticky Notes 6.x stores a note's text with control words, a little like RTF:

```text
\id=<guid> \b bold \b0 \ul underline \ul0 \i italic \i0 \l list-bullet
```

A control word is a backslash, letters, optional digits (`\b0`) and an optional value (`\id=<guid>`). One space after it belongs to it. A real backslash is doubled, so `C:\temp` is stored as `C:\\temp`. Real newlines separate blocks, and each block starts with its own `\id`. Bold, lists and the rest carry on from one block to the next until they're turned off.

`NoteMarkup` removes the control words to read a note. To edit one, it replaces only the characters that differ between the old text and the new, and leaves every control word where it is. A line added after a list item therefore joins the list.
