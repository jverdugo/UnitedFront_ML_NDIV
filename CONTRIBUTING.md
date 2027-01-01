# Contributing to UnitedFront

This is early prototype software. Start from a short-lived branch and keep changes to the service, client, scenarios and documentation easy to review.

## Run the checks

From the repository root with the .NET 10 SDK installed, run

~~~sh
dotnet build Engine/UnitedFront.csproj -c Release
dotnet run --no-build -c Release --project Engine/UnitedFront.csproj -- --self-test
git diff --check
~~~

The self-test creates disposable directories under UF_STATE or the system temporary directory. Use a dedicated test location outside the checkout. The suite exercises the supplied scenarios. If you introduce a scenario with fewer than two opening offers, adapt the concurrency fixture without dropping the existing coverage.

For mission changes validate generated operations with the game's Mission Kit. Record the game build, scenario, language, reproduction steps, expected outcome and actual outcome. Separate simulated tests from live flight results. Do not attach full profiles, keys, tokens, personal paths or raw game logs.

## Hosting checks

After the Release build, use Node.js 22 and OpenSSL on PATH. Stop local setup and reserve loopback ports 5090, 15088 and 15443 for the test.

~~~sh
node --check Engine/Setup/app.js
node tests/hosting.mjs Engine/bin/Release/net10.0/UnitedFront.dll
~~~

The test creates a temporary certificate and isolated state. It checks setup authorization, certificate name matching, two HTTPS players, credential rotation, revocation, independent request limits and save compatibility. The [workflow](.github/workflows/engine.yml) also packages the Windows build.

For UI changes, verify a scenario edit in the browser, test an invalid invite, then reconnect with F7 and check the F9 board at headquarters. Record whether you tested in NDIV or a standalone harness. Redact invites and setup keys from screenshots.

## Translations and scenarios

- Copy [English UI text](Client/UnitedFront/lang/en.json) to a lowercase language-code filename. Set language to its native display name. Keep the existing keys and integer placeholders. Restart the client and test the selector and long labels.
- Objective translations live in [Engine/lang](Engine/lang/). Test them in a new campaign. Validate the generated text against HUD limits.
- For a new theater, follow the [scenario guide](docs/CONFIGURATION.md). Include a description of the opening position, victory conditions and intended difficulty. Document the source and usage rights of any new map data.

## Versioning

The source version follows Semantic Versioning with prerelease identifiers. The current version is in [VERSION](VERSION) and Engine/UnitedFront.csproj. Keep them in sync. Tag a reviewed release with v followed by that version. Record user-visible changes and compatibility notes in [CHANGELOG.md](CHANGELOG.md).

Keep the NDIV mod.json manifest and active.json marker in sync with VERSION. Do not assume cross-version save or API compatibility during the prototype phase.

## Before opening a pull request

Review the staged diff. Check tracked configuration files for personal edits. Exclude generated binaries, state, operation files, the game executable and third-party mods. Preserve the existing license and attribution.

Run `node tests/public-files.mjs` from the root of a clean source export that includes new files. Review any flagged content before publishing. Keep local connection settings, invite codes, access tokens and raw surveys outside the export.

Check the export itself, including hidden files and new documentation. The public connection template uses the loopback address, an empty token file setting and a polling interval. Keep saved Director profiles outside the distribution. Review screenshots, document properties and embedded files manually. The text scanner cannot inspect them. Leave Git history, build output and local campaign state out of source archives.

## Contributor credits

Include your preferred public name or handle and a short description of your contribution in [the credits](CONTRIBUTORS.md) when you want individual recognition. Code, testing, translations, scenario design, maps and documentation all count. You can also request collective credit. Use a pull request to correct missing or inaccurate entries. Keep personal email addresses and private details out of the credits.
