# Releasing

Maintainer runbook for cutting a new StickyNotesMcp release. This publishes native `win-x64` and `win-arm64` builds, each as an exe and as a Claude Desktop extension (`.mcpb`), and attaches them to a GitHub Release.

The maintainer's release agent normally does this. It checks every week and releases when the last release is about a month old and there is something new to ship, or sooner when a high or critical advisory affects the published version. It merges only Dependabot version bumps that pass CI and an AI review. Every other PR waits for the maintainer. Use the steps below to release by hand.

## Choosing a version

The tag is the version. No project file needs a bump first. Follow [SemVer](https://semver.org):

- **Breaking change** to a tool's name, inputs or output, or to a setting: major.
- **New feature:** minor.
- **Anything else**, including dependency and .NET runtime updates: patch.

## Steps

1. In [CHANGELOG.md](../CHANGELOG.md), check that nothing is missing from `[Unreleased]`. [git-cliff](https://git-cliff.org) lists the features and fixes since the last tag with `npx git-cliff --unreleased`. Write each entry for users, not as a commit subject. Then move the entries under the new version and its date, such as `## [1.1.0] - 2027-01-05`, add its link at the bottom, and merge that before you tag, so the release includes its own entry.
2. Check that CI passed on the latest `main` commit.
3. **Tag it and push the tag** — this is what triggers the release workflow:

   ```powershell
   git fetch origin
   git tag v1.1.0 origin/main
   git push origin v1.1.0
   ```

   The tag must match `v*.*.*` (e.g. `v1.1.0`) — [.github/workflows/release.yml](../.github/workflows/release.yml) only fires on tags matching that pattern (plus manual `workflow_dispatch` runs, which build and smoke-test but never publish a release).

4. **Watch the workflow** in the Actions tab. It:
   - builds and tests once,
   - publishes native single-file exes for `win-x64` and `win-arm64`,
   - packs each exe with the files in [`mcpb/`](../mcpb) into a `.mcpb` bundle that has the tag's version,
   - runs a smoke test against the exe in the `win-x64` bundle (starts it, sends an MCP `initialize` request over stdio, confirms a response with `serverInfo` comes back) — this is what actually proves the native exe works, not just that it compiles,
   - hashes each asset (SHA-256),
   - creates a GitHub Release titled with the tag and the date, such as `v1.1.0 (January 5, 2027)`, with all eight files attached and notes that name the bundled .NET runtime.

5. **Confirm the release** has:

   ```text
   StickyNotesMcp-win-x64.exe
   StickyNotesMcp-win-x64.exe.sha256
   StickyNotesMcp-win-x64.mcpb
   StickyNotesMcp-win-x64.mcpb.sha256
   StickyNotesMcp-win-arm64.exe
   StickyNotesMcp-win-arm64.exe.sha256
   StickyNotesMcp-win-arm64.mcpb
   StickyNotesMcp-win-arm64.mcpb.sha256
   ```

6. Sanity-check the README's download instructions still match — filenames in particular, since the workflow file names the assets, not the README.

## Notes

- `gh` (the GitHub CLI) isn't required for any of this — plain `git tag`/`git push` is enough. If you do have `gh` installed, `gh release view v1.1.0` is a quick way to double check the assets after the workflow finishes.
- Release assets are **not code-signed**. Windows SmartScreen will warn on first run for anyone who downloads them; there's no way around that without a paid code-signing certificate, which is out of scope for now. The README documents the `Unblock-File` + SHA-256 verification workaround.
- If the smoke test fails, the release job is skipped entirely (it depends on `build` succeeding) — no partial/broken release gets published.
- Never move or reuse a tag. The workflow won't replace a published release, so fix a bad one with a new patch version.
- The exes have the parts of .NET they use compiled in. SQLite comes from Windows. When Microsoft patches the runtime, users only get the fix through a new release, even if nothing in this repo changed.
