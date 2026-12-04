# NEXUS Launcher

A Windows-first Minecraft launcher focused on a polished interface, safe instance management, and configurable performance profiles.

**Status:** Initial scaffold. The launcher UI shell is being built; Minecraft authentication, installation, mod discovery, and launch workflows are not implemented yet.

## Planned stack
- C# / .NET 10
- WPF desktop shell
- Microsoft Edge WebView2 for the animated HTML/CSS/JavaScript interface
- Separate core services for Minecraft versions, accounts, mods, performance profiles, and folder sync

## Requirements
- Windows 10/11
- .NET 10 SDK
- Microsoft Edge WebView2 Runtime

## Build
Open NEXUS-Launcher.sln in Visual Studio 2022, or run:

    dotnet restore .\NEXUS-Launcher.sln
    dotnet build .\NEXUS-Launcher.sln -c Release

## Releases

Tagged releases (`v*`) are published as a self-contained Windows x64 single-file executable. The release workflow uploads only `NEXUS Launcher.exe` as a release asset. Microsoft Edge WebView2 Runtime is still required on the target PC.

## Project layout
- src/Nexus.Launcher — WPF desktop host and WebView2 UI
- src/Nexus.Launcher/UI — frontend assets

## Planned milestones
1. Desktop shell and responsive dashboard
2. Minecraft instance/version management
3. Secure Microsoft sign-in and game launching
4. Modrinth and CurseForge discovery and installation
5. Performance profiles and compatibility checks
6. Safe Minecraft-folder import/sync with backups
7. Packaging and release automation

## Safety and data handling
NEXUS will not ask users to enter their Microsoft password into the launcher. Account sign-in will use Microsoft's supported authentication flow. Folder sync will preview changes and create backups before modifying existing data.

Performance results depend on hardware, Minecraft version, drivers, and mod compatibility; no fixed FPS increase is guaranteed.
