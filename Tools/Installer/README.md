# UnitedFront Windows player setup

[Download the installer](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.100.0/UnitedFront-Setup.exe) · [SHA-256 checksum](https://github.com/jverdugo/UnitedFront_ML_NDIV/releases/download/v0.100.0/UnitedFront-Setup.exe.sha256)

From the download folder, run `Get-FileHash .\UnitedFront-Setup.exe -Algorithm SHA256` in PowerShell. Compare the full hash with the checksum before opening the file. If they differ, stop and download it again from the official release.

Installation uses public GitHub requests. No GitHub sign-in or access token is required. The folder check and configuration repair run locally. Never send your configuration or backups to support.

Run UnitedFront-Setup.exe on Windows with .NET Framework 4.8. Close NDIV first.

1. Choose **Browse** and select **NDIV.exe**. **Check folder** verifies the required files, flags, version markers and autoload entries. A nested copy is a warning. Leave other mods in place.
2. Choose **Install / update from GitHub** to fetch the latest published numbered player ZIP, including previews. Review the destination and confirm. The installer checks the asset against GitHub's SHA-256 digest. A missing asset or checksum stops the install.
3. If your player files are complete, **Repair override.cfg** works offline. It creates the file or autoload section if missing, corrects duplicate or reversed UnitedFront entries and keeps unrelated entries. Save the config as UTF-8. Windows can hide the .txt extension, so check for override.cfg.txt if other mods are missing.
4. Start the game, enable UnitedFront in **MODS**, restart NDIV and press **F7**. Solo players need the separate Windows director.

Setup keeps existing connection.json and never deletes nested copies. Updates can replace custom artwork and translations. **Open backups** (**View backups** in development builds) shows timestamped folders under %LOCALAPPDATA%\UnitedFrontInstaller\Backups. To restore, close the game, copy backed-up files to their original relative paths and review new-files.txt for files created during that install. Keep backups private. If a write fails, Setup attempts rollback.

The installer is unsigned. Obtain it from a trusted distribution and check its published checksum. It requires write access to the selected game folder.

## Building

Run `./build.ps1 -Test` in Windows PowerShell with the .NET Framework compiler installed and NDIV closed. The test uses a simulated game folder and the public GitHub release. Output goes to bin. Distribute only UnitedFront-Setup.exe. The game, director and credentials are not bundled.
