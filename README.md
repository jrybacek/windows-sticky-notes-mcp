# StickyNotesMcp

[![CI](https://github.com/jrybacek/windows-sticky-notes-mcp/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/jrybacek/windows-sticky-notes-mcp/actions/workflows/ci.yml)
[![Version](https://img.shields.io/github/v/release/jrybacek/windows-sticky-notes-mcp)](https://github.com/jrybacek/windows-sticky-notes-mcp/releases)
[![Target Framework](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2Fjrybacek%2Fwindows-sticky-notes-mcp%2Fmain%2FDirectory.Build.props&query=%2F%2FTargetFramework&label=Target%20Framework)](https://dotnet.microsoft.com/download/dotnet)
[![License](https://img.shields.io/github/license/jrybacek/windows-sticky-notes-mcp)](LICENSE)

An MCP server that reads the notes in your Windows Sticky Notes app and, if you turn it on, changes them.

This [Model Context Protocol](https://modelcontextprotocol.io) server works with the **real** Windows Sticky Notes database — the live `plum.sqlite` that the Microsoft Sticky Notes app actually writes to, not a mock or a separate text file like most "sticky notes MCP" demos. It exposes your actual, Microsoft-account-synced notes to MCP clients like Claude Desktop, Claude Code, and Codex, so an AI assistant can read your notes and help you act on them.

## Table of Contents

- [Background](#background)
- [Install](#install)
- [Usage](#usage)
- [Documentation](#documentation)
- [Contributing](#contributing)
- [License](#license)

## Background

- **Read-only by default.** One setting [lets your assistant change your notes](#let-your-assistant-change-your-notes) too. There's no extra sign-in for either.
- Works with the **real** Microsoft Sticky Notes database (`plum.sqlite`), not a mock store.
- Returns your current, non-deleted notes as **structured JSON** (`id`, `text` and `updatedAt`), most-recently-updated first, with the app's formatting markers stripped to clean text.
- **Edits keep the rest of the note:** formatting, pictures and color stay as they are, and the Sticky Notes app syncs the change to your other devices.
- **Careful with your notes:** reading only ever uses a copy of the database. Each change is tried on a copy first, and the database is backed up before the real one.
- SOLID .NET 10 codebase with unit tests.

## Install

### Requirements

- Windows with the Microsoft Sticky Notes app installed (reading is verified against version **6.x**, and writing against **6.1.4.0**).
- An MCP client (Claude Desktop, Claude Code, Codex CLI, etc.).

No .NET runtime install is required — the prebuilt release below is self-contained.

**Using Claude Desktop?** [Install the extension](#claude-desktop) and skip the rest. For other clients, start with step 1.

### 1. Download

Grab the latest `StickyNotesMcp-win-x64.exe` (or `StickyNotesMcp-win-arm64.exe` for ARM64 Windows devices) from the [Releases page](https://github.com/jrybacek/windows-sticky-notes-mcp/releases).

Put it somewhere stable — it stays in place after setup, so a temp/Downloads folder isn't a good fit:

```powershell
New-Item -ItemType Directory -Force "$env:LOCALAPPDATA\Programs\StickyNotesMcp" | Out-Null
Move-Item ~\Downloads\StickyNotesMcp-win-x64.exe "$env:LOCALAPPDATA\Programs\StickyNotesMcp\"
```

Then verify and unblock it:

```powershell
$exe = "$env:LOCALAPPDATA\Programs\StickyNotesMcp\StickyNotesMcp-win-x64.exe"

# Compare against the .sha256 file published alongside the release asset
Get-FileHash -Algorithm SHA256 $exe

# The exe is downloaded from the internet, and unsigned - Windows will otherwise
# block or SmartScreen-warn on first run.
Unblock-File $exe
```

> **Unsigned binary:** these release assets are not code-signed. SmartScreen may warn on
> first run — verify the SHA-256 against the published `.sha256` file before trusting it,
> then choose *More info → Run anyway*. See [Troubleshooting](docs/troubleshooting.md) if
> Windows blocks it outright.

Prefer to build it yourself instead? See [CONTRIBUTING.md](CONTRIBUTING.md).

### 2. Connect your client

Pick your client below. `sticky-notes` is just a suggested server name — use whatever you like, as long as it's consistent within one config. The examples use the path of the downloaded exe.

#### Claude Code

```powershell
claude mcp add --scope user --transport stdio sticky-notes -- "$env:LOCALAPPDATA\Programs\StickyNotesMcp\StickyNotesMcp-win-x64.exe"
```

`--scope user` makes the server available in every project, and writes the entry to `%USERPROFILE%\.claude.json`. The `--` before the path is required — without it, Claude Code tries to parse the path as its own flags.

Equivalent manual edit to `%USERPROFILE%\.claude.json`, under the top-level `mcpServers` object:

```json
{
  "mcpServers": {
    "sticky-notes": {
      "type": "stdio",
      "command": "C:\\Users\\you\\AppData\\Local\\Programs\\StickyNotesMcp\\StickyNotesMcp-win-x64.exe",
      "args": [],
      "env": {}
    }
  }
}
```

> Note: MCP servers go in `.claude.json`, **not** `settings.json` — the settings schema has no MCP server field. Restart Claude Code, then run `/mcp` to confirm the `sticky-notes` server is connected.

#### Claude Desktop

1. Download `StickyNotesMcp-win-x64.mcpb` (or `StickyNotesMcp-win-arm64.mcpb` for ARM64 Windows devices) from the [Releases page](https://github.com/jrybacek/windows-sticky-notes-mcp/releases). It includes the server, so you don't need the exe.
2. In Claude Desktop, open **Settings → Extensions → Advanced settings → Install Extension…** and choose the file. Claude Desktop warns that Anthropic hasn't verified the extension. You can compare the file with its `.sha256` file first.
3. Leave **Let Claude change my notes** off to only read your notes. See [what turning it on does](#let-your-assistant-change-your-notes). The extension page says **Enabled** either way, so select **Configure** there to check.
4. Make sure the extension is turned on, then ask *"What's on my sticky notes?"*

If you added the server to the config file before, remove that entry, or Claude Desktop runs it twice.

##### Set it up by hand instead

This uses the exe from step 1.

> **Microsoft Store / MSIX build:** the in-app **Settings → Edit Config** button opens `%APPDATA%\Claude\claude_desktop_config.json`, but the Store build does **not** read that file — it reads a *virtualized* copy. Edit the virtualized path below, or your server will silently never appear.

1. Open (creating it if needed) the config file at the path the MSIX build actually reads:

   ```text
   %LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\claude_desktop_config.json
   ```

   Save it as valid JSON, **UTF-8 without a BOM**. (If you use the standalone, non-Store `.exe` build instead, its config lives at `%APPDATA%\Claude\claude_desktop_config.json`.)

2. Add the server, pointing `command` at the exe you downloaded:

   ```json
   {
     "mcpServers": {
       "sticky-notes": {
         "command": "C:\\Users\\you\\AppData\\Local\\Programs\\StickyNotesMcp\\StickyNotesMcp-win-x64.exe"
       }
     }
   }
   ```

3. **Fully quit Claude Desktop, then relaunch it.** Closing the window is *not* enough — Claude Desktop keeps running in the system tray and will not reload the config. Right-click the tray icon → **Quit** (or end every `Claude.exe` in Task Manager, or run `taskkill /IM Claude.exe /F`), then start it again. Only a full restart makes it re-read the config and launch the stdio server.

4. **Verify:** `Settings → Developer` lists `sticky-notes`, and a `mcp-server-sticky-notes.log` file appears. Then ask *"What's on my sticky notes?"*

#### Codex CLI

```powershell
codex mcp add sticky-notes -- "$env:LOCALAPPDATA\Programs\StickyNotesMcp\StickyNotesMcp-win-x64.exe"
```

Equivalent manual edit to `%USERPROFILE%\.codex\config.toml`:

```toml
[mcp_servers.sticky-notes]
command = 'C:\Users\you\AppData\Local\Programs\StickyNotesMcp\StickyNotesMcp-win-x64.exe'
args = []
```

> Use a single-quoted TOML string (`'...'`) for the path. TOML's single-quoted "literal"
> strings don't process backslash escapes, so a Windows path doesn't need doubled
> backslashes there — a double-quoted string would need `\\` for every `\`.

Restart Codex, then confirm the server is connected (`/mcp` in the Codex CLI, or check its MCP status output).

## Usage

Ask your assistant *"What's on my sticky notes?"* — it should call `get_sticky_notes` and return your current notes:

```json
[
  {
    "text": "Buy milk",
    "updatedAt": "2026-12-27T15:04:05+00:00",
    "id": "365a1fed-08fc-47a8-8956-0230fe775ffc"
  }
]
```

### Let your assistant change your notes

By default your assistant can only read your notes. `ReadWrite` mode lets it create, edit and delete them too.

> [!IMPORTANT]
> **In `ReadWrite` mode, Sticky Notes closes and reopens with each change**, for a second or two. Reading never does this.
>
> **Why:** the app keeps your notes in memory and reads its database only when it starts. If a note changed in the database while the app was open, the app wouldn't show it, and would overwrite it the next time it saves. **Sync now** doesn't make it read the database again, and it doesn't show most changes made through Microsoft Graph.

**With the Claude Desktop extension**, open it in **Settings → Extensions** and turn on **Let Claude change my notes**.

**With any other setup**, set `StickyNotes__Mode` to `ReadWrite` in your client's config, and restart the client.

Claude Code, and Claude Desktop set up by hand, in the `sticky-notes` entry. If it already has an `env` line, change that one, because a second one can be ignored:

```json
"env": { "StickyNotes__Mode": "ReadWrite" }
```

Codex CLI:

```toml
[mcp_servers.sticky-notes.env]
StickyNotes__Mode = "ReadWrite"
```

Then ask it to change something: *"Add eggs to my shopping note."* These tools are added:

| Tool | What it does |
| --- | --- |
| `create_sticky_note` | Creates a yellow note. |
| `edit_sticky_note` | Replaces a piece of a note's text, or adds lines at the end. It refuses if the formatting changes in the middle of the text to replace. |
| `delete_sticky_note` | Deletes a note and its pictures, on every device. It refuses if the note changed after it was read. |

#### Limitations

- **Every change is a restart.** Three edits close and reopen Sticky Notes three times.
- **It waits for you to pause.** Before it closes the app, the server waits for two seconds without typing or mouse use. After 30 seconds without a pause, it changes nothing and says so.
- **Syncing needs the app.** If Sticky Notes isn't running, the change is saved, and syncs the next time you open it.
- **Plain text only.** It can't add formatting or pictures, or choose a color. What's already in a note stays.
- **Only the last change can be undone**, by [restoring the backup by hand](docs/privacy-and-scope.md#backups).
- **It relies on undocumented behavior**, tested with Sticky Notes 6.1.4.0. If the database looks different, it changes nothing.

[Architecture](docs/architecture.md#how-it-writes) explains each step.

## Documentation

- [Architecture](docs/architecture.md) — how reading and writing work, and the layered design.
- [Configuration](docs/configuration.md) — read-only and read-write mode, database location options and customizing the schema for other Sticky Notes versions.
- [Privacy & scope](docs/privacy-and-scope.md) — what the server deliberately does *not* do, and how your note data flows.
- [Troubleshooting](docs/troubleshooting.md) — garbled output, resurfacing notes, registration failures, "database not found".
- [Releasing](docs/releasing.md) — maintainer runbook for cutting a new release.

## Contributing

Want to build from source, run the tests, or open a PR? See [CONTRIBUTING.md](CONTRIBUTING.md). For questions, [open an issue](https://github.com/jrybacek/windows-sticky-notes-mcp/issues).

## License

MIT © Joe Rybacek — see [LICENSE](LICENSE).

Not affiliated with or endorsed by Microsoft. It uses an undocumented local database whose format may change without notice in any Sticky Notes update. Provided as-is; verify against your own data before depending on it.
