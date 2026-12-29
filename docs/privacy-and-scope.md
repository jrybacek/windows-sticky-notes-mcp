# Privacy & scope

## Why it deliberately does **not** do some things

- **No writes while the app is open.** The Sticky Notes app holds note state in memory, so it would overwrite the change. The server closes the app, changes the database and opens the app again. See [Architecture](architecture.md#how-it-writes).
- **No cloud API.** Microsoft Graph has a notes API, but the Sticky Notes app doesn't show the changes it makes to most notes. This server works with the **local** database only, and the app does the syncing.
- **No new formatting or pictures.** Text it adds is plain. Formatting and pictures that are already in a note stay.

## Backups

Before each change, the server copies the database to `%LOCALAPPDATA%\Packages\Microsoft.MicrosoftStickyNotes_8wekyb3d8bbwe\LocalState\mcp-backup`. Pictures of a deleted note are moved there too. Each change replaces the backup before it, so it only undoes the last one, and it holds your notes' text until then. To restore it, close Sticky Notes and copy the files back to the folder above, and the pictures to its `media` folder. The backup is for an emergency: changes that already synced can come back from your Microsoft account.

## Privacy

This server sends no data anywhere on its own. The Sticky Notes app syncs what it writes to your Microsoft account, like anything you type. When your MCP client calls `get_sticky_notes`, the returned note text is sent to that client's LLM provider as part of the conversation — the same as any other tool output. Your notes leave your machine only to the extent your AI client sends tool results to its model.
