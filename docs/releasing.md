# Releasing

Maintainer runbook for cutting a new StickyNotesMcp release. This publishes self-contained `win-x64` and `win-arm64` builds and attaches them to a GitHub Release.

The maintainer's release agent normally does this. It checks every week and releases when the last release is about a month old and there is something new to ship, or sooner when a high or critical advisory affects the published version. It merges only Dependabot version bumps that pass CI and an AI review. Every other PR waits for the maintainer. Use the steps below to release by hand.

## Choosing a version

The tag is the version. No project file needs a bump first. Follow [SemVer](https://semver.org):

- **Breaking change** to the tool's name, inputs, output, or settings: major, or minor while the version is 0.x.
- **New feature:** minor.
- **Anything else**, including dependency and .NET runtime updates: patch.

## Steps

1. Check that CI passed on the latest `main` commit.
2. **Tag it and push the tag** — this is what triggers the release workflow:

   ```powershell
   git fetch origin
   git tag v0.2.0 origin/main
   git push origin v0.2.0
   ```

   The tag must match `v*.*.*` (e.g. `v0.2.0`) — [.github/workflows/release.yml](../.github/workflows/release.yml) only fires on tags matching that pattern (plus manual `workflow_dispatch` runs, which build and smoke-test but never publish a release).

3. **Watch the workflow** in the Actions tab. It:
   - builds and tests once,
   - publishes self-contained single-file exes for `win-x64` and `win-arm64`,
   - runs a smoke test against the `win-x64` build (starts it, sends an MCP `initialize` request over stdio, confirms a response with `serverInfo` comes back) — this is what actually proves the published single-file exe works, not just that it compiles,
   - hashes each asset (SHA-256),
   - creates a GitHub Release titled with the tag and the date, such as `v0.2.0 (January 5, 2027)`, with all four files attached and notes that name the bundled .NET runtime.

4. **Confirm the release** has:

   ```
   StickyNotesMcp-win-x64.exe
   StickyNotesMcp-win-x64.exe.sha256
   StickyNotesMcp-win-arm64.exe
   StickyNotesMcp-win-arm64.exe.sha256
   ```

5. Sanity-check the README's download instructions still match — filenames in particular, since the workflow file names the assets, not the README.

6. In [CHANGELOG.md](../CHANGELOG.md), check that nothing is missing from `[Unreleased]`. [git-cliff](https://git-cliff.org) lists the features and fixes since the last tag with `npx git-cliff --unreleased`. Write each entry for users, not as a commit subject. Then move the `[Unreleased]` entries under the new version and its date, such as `## [0.2.0] - 2027-01-05`, and open a PR.

## Notes

- `gh` (the GitHub CLI) isn't required for any of this — plain `git tag`/`git push` is enough. If you do have `gh` installed, `gh release view v0.2.0` is a quick way to double check the assets after the workflow finishes.
- Release assets are **not code-signed**. Windows SmartScreen will warn on first run for anyone who downloads them; there's no way around that without a paid code-signing certificate, which is out of scope for now. The README documents the `Unblock-File` + SHA-256 verification workaround.
- If the smoke test fails, the release job is skipped entirely (it depends on `build` succeeding) — no partial/broken release gets published.
- Never move or reuse a tag. The workflow won't replace a published release, so fix a bad one with a new patch version.
- The exes include their own .NET runtime. When Microsoft patches the runtime, users only get the fix through a new release, even if nothing in this repo changed.
- `dotnet pack` needs the version passed in, such as `-p:Version=0.2.0`. Without it, the package is `0.0.0-dev`.
