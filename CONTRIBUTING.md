# Contributing

Thanks for considering a contribution to StickyNotesMcp. This covers building from source, the dev workflow, and how to submit changes. For what the project does and how to *use* it, see [README.md](README.md).

## Prerequisites

- Windows, with the Microsoft Sticky Notes app installed (for manual testing against a real database).
- [.NET SDK](https://dotnet.microsoft.com/download) 10.0.400 or later. [global.json](global.json) picks the newest one installed, including a later major version. The project targets .NET 10, so running the tests also needs the .NET 10 runtime, which a later SDK does not include.

## Build & test

```powershell
git clone https://github.com/jrybacek/windows-sticky-notes-mcp.git
cd windows-sticky-notes-mcp

dotnet build StickyNotes.slnx -c Release
dotnet test StickyNotes.slnx -c Release
```

The solution file (`StickyNotes.slnx`) is in the repo root, the projects are in `src\`, and each project's tests are in `test\<project>.Tests`.

The `StickyNotes.Mcp` project builds an exe called `StickyNotesMcp.exe`, the name releases use. It lands at `src\StickyNotes.Mcp\bin\Release\net10.0\StickyNotesMcp.exe`. Point your MCP client at that path the same way the README points it at a downloaded release asset (see [README.md](README.md#2-connect-your-client)).

## Publishing a release build locally

To reproduce exactly what the release workflow ships:

```powershell
dotnet publish src\StickyNotes.Mcp\StickyNotes.Mcp.csproj -c Release -r win-x64 -o .\publish
```

This needs the C++ build tools: in the Visual Studio Installer, choose **Desktop development with C++**, and the ARM64 build tools for `win-arm64`. Building and testing don't need them.

It produces a native, single-file `StickyNotesMcp.exe` in `.\publish`, which must stay under 5 MiB ([why](docs/architecture.md#decisions)). The `-r <rid>` flag is what triggers the native settings in [src/StickyNotes.Mcp/StickyNotes.Mcp.csproj](src/StickyNotes.Mcp/StickyNotes.Mcp.csproj) — a plain `dotnet build`/`dotnet publish` without a runtime identifier stays framework-dependent and multi-file, which is what you want for day-to-day development.

Supported RIDs for release assets: `win-x64`, `win-arm64`.

To check that an exe still answers like an earlier one, run both through the same requests. This needs Python, and only reads made-up notes:

```powershell
python test\exe\compare.py .\publish\StickyNotesMcp.exe <earlier exe>
```

`--writes` also tests the tools that change notes. They close the real Sticky Notes app, so it runs only in CI.

## Project layout

See [docs/architecture.md](docs/architecture.md) for the layers and the copy-then-read design. In short: `StickyNotes.Core` holds the `Note` entity and the interfaces, `StickyNotes.Application` the `NoteService`, `StickyNotes.Infrastructure` the database and the Sticky Notes app, and `StickyNotes.Mcp` the host and the MCP tools.

## Conventions

- **Interface-first / SOLID.** Consumers depend on interfaces (`INoteService`, `INoteRepository`), not concrete types, so each piece is independently testable. Follow this pattern for new components.
- **Warnings fail the build**, including SonarAnalyzer's. Shared settings are in [Directory.Build.props](Directory.Build.props) and [.editorconfig](.editorconfig).
- **No comments in C# code.** Put what a comment would say in a name, and the reason for a decision in [docs/architecture.md](docs/architecture.md).
- **Never write to STDOUT.** STDOUT is the MCP JSON-RPC channel. A stray `Console.WriteLine` (or any library that logs to stdout by default) silently corrupts the protocol stream and the client will fail to see the server register, with no obvious error. [Program.cs](src/StickyNotes.Mcp/Program.cs) removes the default loggers and sends every level to STDERR.
- **Add unit tests** for new behavior, in the `test/` project and folder that match the code: `src/StickyNotes.Core/Entities/Note.cs` is tested in `test/StickyNotes.Core.Tests/Entities/NoteTests.cs`. Follow the existing patterns (xUnit, and a temporary SQLite file, made and checked with EF Core, for repository tests).

## Commit style

Commits use gitmoji + a Conventional Commits-style scope, e.g.:

```
✨ feat(data): implement copy-then-read strategy for Sticky Notes DB
🧪 test: add unit tests for NoteRepository
📝 docs: add README, architecture, configuration, privacy, and troubleshooting documentation
```

## Submitting changes

1. Create a branch off `main`.
2. Make your change, with tests where it makes sense.
3. Make sure `dotnet test StickyNotes.slnx -c Release` passes locally — the same command CI runs.
4. Open a pull request against `main`. CI (`.github/workflows/ci.yml`) builds and tests on Windows automatically.

## Cutting a release

See [docs/releasing.md](docs/releasing.md) — that's a maintainer task, not something contributors need for a normal PR.
