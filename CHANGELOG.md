# Changelog

Changes that matter to people who use StickyNotesMcp. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added

- Claude Desktop can install the server as an extension: download the `.mcpb` file from the Releases page and choose it in Claude Desktop's settings. There's no config file to edit, and an on/off switch decides whether Claude can change your notes. It's off by default.
- `StickyNotes__AllowChanges`, an on/off setting that the extension uses. `StickyNotes__Mode` still works as before.

### Removed

- The project can no longer be packed as a .NET tool. It was never published to NuGet. Use the exe from the Releases page, or build it yourself.

## [1.0.0] - 2026-12-30

### Added

- Your assistant can now create, edit and delete notes, if you set `StickyNotes__Mode` to `ReadWrite`. By default the server still only reads. The new tools are `create_sticky_note`, `edit_sticky_note` and `delete_sticky_note`. An edit changes only the text you ask for and keeps the note's formatting, pictures and color. Sticky Notes closes and reopens for a second or two with each change, and then syncs it.
- `get_sticky_notes` also returns each note's `id`.

### Changed

- An `appsettings.json` is now read only from the folder the exe is in, not from the folder the server is started in, so opening a project can't change your settings. Environment variables work as before.
- Repeated spaces in a note are kept.

### Fixed

- Text with a backslash, such as `C:\temp`, lost part of its text when it was read.

## [0.3.0] - 2026-12-29

### Added

- `get_sticky_notes` now tells clients that it only reads, and describes the data it returns. Clients that support structured output also get the notes as typed data. The text output is the same as before.

## [0.2.0] - 2026-12-28

### Fixed

- Each read left a copy of your notes database in the temp folder. The copy is now deleted. To remove the ones earlier versions left, close your MCP clients and delete the `sticky_mcp_*` folders in `%TEMP%`.

## [0.1.2] - 2026-12-27

### Changed

- Updated the MCP SDK to 2.5.0, and Entity Framework Core and the other Microsoft packages.

## [0.1.1] - 2026-09-20

### Added

- The project can be packed and installed as a .NET tool, which runs as `sticky-notes-mcp`.

### Fixed

- The ARM64 build failed to publish.

## [0.1.0] - 2026-08-25

### Added

- The `get_sticky_notes` tool, which returns your current notes with the newest first.

[Unreleased]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.3.0...v1.0.0
[0.3.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.1.2...v0.2.0
[0.1.2]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/releases/tag/v0.1.0
