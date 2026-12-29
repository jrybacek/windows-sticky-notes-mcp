# Changelog

Changes that matter to people who use StickyNotesMcp. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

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

[Unreleased]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.1.2...v0.2.0
[0.1.2]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/jrybacek/windows-sticky-notes-mcp/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/jrybacek/windows-sticky-notes-mcp/releases/tag/v0.1.0
