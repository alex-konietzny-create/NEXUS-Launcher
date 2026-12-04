# NEXUS Launcher

A Windows-first Minecraft launcher focused on a polished interface, safe instance management, mod discovery, and configurable performance tools.

**Status:** Early development preview — not yet a playable Minecraft launcher. The current build includes the WPF/WebView2 desktop shell, Modrinth search and mod-file installation for existing modded instances, official Minecraft release listing, isolated instance-folder creation, per-instance JAR mod management, and a safe folder-sync preview/import workflow. It does **not** yet authenticate Microsoft accounts, install Minecraft or mod loaders, launch the game, or provide full performance-profile controls. Do not treat the current preview as a complete launcher.

## Stack
- C# / .NET 10
- WPF desktop shell
- Microsoft Edge WebView2 for the HTML/CSS/JavaScript interface
- Separate core services for versions, instances, mod discovery, and folder sync

## Requirements
- Windows 10/11 x64
- Microsoft Edge WebView2 Runtime

## Build
Open `NEXUS-Launcher.sln` in Visual Studio, or run:

    dotnet restore .\NEXUS-Launcher.sln
    dotnet build .\NEXUS-Launcher.sln -c Release

## Releases
Every successful push build also uploads a downloadable `NEXUS-Launcher-win-x64` workflow artifact containing only `NEXUS Launcher.exe` (available for 14 days). Tagged releases (`v*`) are published as a self-contained Windows x64 single-file executable. The release workflow uploads **only** `NEXUS Launcher.exe` as a release asset. Microsoft Edge WebView2 Runtime is still required on the target PC.

## Current functionality
- Dark launcher dashboard with navigation and animated styling.
- Official Mojang release manifest lookup.
- Modrinth project search with Minecraft version and loader filters.
- Install listed Modrinth mod files into a selected Fabric/Forge/NeoForge/Quilt instance, with required project dependencies and no-overwrite file handling.
- Manage installed JAR mods per instance: list files, enable/disable by safely renaming `.jar` to `.jar.disabled`, and remove files after confirmation. Linked mods folders and linked files are not followed.
- Create and list isolated local NEXUS instance folders.
- Preview selected folders from an existing Minecraft directory.
- Import selected files into an instance after a fresh preview and explicit confirmation. Existing files are never overwritten; symbolic links and junctions are skipped/rejected. This import is non-destructive to the source, but it does not yet create a separate backup archive.

## Planned milestones
1. Complete core service tests and harden folder import.
2. Secure Microsoft sign-in and Minecraft entitlement checks.
3. Minecraft vanilla installation and launch lifecycle.
4. Expand Modrinth version/dependency-aware installation, integrity verification, and mod management.
5. CurseForge integration subject to API access and platform terms.
6. Performance profiles and compatible optimization suggestions.
7. Settings, diagnostics, packaging validation, and release automation.

## Safety and data handling
NEXUS will not ask users to enter their Microsoft password into the launcher. Account sign-in will use Microsoft's supported authentication flow. Folder sync requires a preview and confirmation, keeps the source untouched, and skips existing destination files rather than overwriting them.

Performance results depend on hardware, Minecraft version, drivers, and mod compatibility; no fixed FPS increase is guaranteed.
