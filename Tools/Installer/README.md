# UnitedFront Windows player setup

### Tech Tree 4.2.0

Download the refreshed v0.101.1 helper even if you already have the original installer. It uses shorter temporary filenames during install and rollback. If Windows still reports an excessive path length, use a shorter game directory. It keeps XinbaModules and the Xinba420 Mods loader ahead of both UnitedFront entries when installing or repairing. Install Tech Tree over NDIV 0.8.0 first and retain its startup configuration. Laser Rework v24 is optional. Match the patch revision and settings across multiplayer clients.

For a manual install with Tech Tree already configured, select **Repair override.cfg** to correct the startup order. If the helper detects an NDIV Mod Manager block it stops without editing the file. Use the manager package in that case. Thanks to **Luna Ariadust** for the configuration guidance and compatibility patch foundation.

Verified with a headless startup of NDIV 0.8.0, Tech Tree 4.2.0 and UnitedFront 0.101.0 without Laser Rework. In-game menus, rewards and multiplayer still need interactive testing.

UnitedFront 0.101.1 requires NDIV 0.8.x. Download the new installer before upgrading from 0.100.1.

For an offline build, pass `-Bundle` with the absolute path of the trusted player ZIP to `build.ps1 -Test`. Use the packaged player files from a clean source checkout with the default connection profile. The separate `UnitedFront-Setup-NDIV08-Offline.exe` uses only its bundled files. The normal build fetches published releases and verifies the GitHub asset digest. Both require the 0.8 player manifest, board filter and host sharing files. They check the file version of NDIV.exe and stop before making changes if it is missing or outside 0.8.x.

Close NDIV, select NDIV.exe and review the changes. Repair only fixes override.cfg. Install the player package to replace old or missing files. Move standalone Xinba archives outside mods before opting into legacy autoload removal. Keep the separate director for solo hosting.

[Download the installer](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.101.1/UnitedFront-Setup.exe) · [SHA-256 checksum](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.101.1/UnitedFront-Setup.exe.sha256)

From the download folder, run `Get-FileHash .\UnitedFront-Setup.exe -Algorithm SHA256` in PowerShell. Compare the full hash with the checksum before opening the file. If they differ, stop and download it again from the official release.

Installation uses public GitHub requests. No GitHub sign-in or access token is required. The folder check and configuration repair run locally. Never send your configuration or backups to support.

Run UnitedFront-Setup.exe on Windows with .NET Framework 4.8. Close NDIV first.

1. Choose **Browse** and select **NDIV.exe**. **Check folder** verifies the required files, flags, version markers and autoload entries. A nested copy is a warning. Leave other mods in place.
2. Choose **Install / update from GitHub** to fetch the latest published numbered player ZIP, including previews. Review the destination and confirm. The installer checks the asset against GitHub's SHA-256 digest. A missing asset or checksum stops the install.
3. If your player files are complete, **Repair override.cfg** works offline. It creates the file or autoload section if missing, corrects duplicate or reversed UnitedFront entries and keeps unrelated entries. Save the config as UTF-8. Windows can hide the .txt extension, so check for override.cfg.txt if other mods are missing.
4. Start the game, enable UnitedFront in **MODS**, restart NDIV and press **F7**. Solo players need the separate Windows director.

Setup keeps existing connection.json and never deletes nested copies. Updates can replace custom artwork and translations. **View backups** shows timestamped folders under %LOCALAPPDATA%\UnitedFrontInstaller\Backups. To restore, close the game, copy backed-up files to their original relative paths and review new-files.txt for files created during that install. Keep backups private. If a write fails, Setup attempts rollback.

The installer is unsigned. Obtain it from a trusted distribution and check its published checksum. It requires write access to the selected game folder.

## Building

Run `./build.ps1 -Test` in Windows PowerShell with the .NET Framework compiler installed and NDIV closed. The test uses a simulated game folder and the public GitHub release. Output goes to bin. Distribute only UnitedFront-Setup.exe. The game, director and credentials are not bundled.
