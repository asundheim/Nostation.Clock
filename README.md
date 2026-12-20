# Nostation.Clock
This program runs in the background to periodically resync the Matrix [Lab] NOSTATION macropad clock.

# Use
From [Releases](https://github.com/asundheim/Nostation.Clock/releases) 
- Download `Nostation.Clock-win-x64.exe` or `Nostation.Clock-win-arm64.exe` (`arm64` is untested)
- Put it somewhere 
- Run it once

It will then run in the background, launch on startup, and resync the Nostation when appropriate.

**To uninstall:** `Nostation.Clock-win-x64.exe --uninstall`

# Details
This is a tiny self-contained 1.07MB .NET Native AOT application.
It will automatically resync up to 10 (if you somehow have more than that, recompile it) discovered Matrix [Lab] NOSTATION display clocks every:
- 30 minutes
- User log-in
- USB reconnect

# Build and publish
The project targets .NET 11. You will also need to install the native tools corresponding to your desired architecture.

After that, `dotnet build` will build the project.

To produce the `.exe`:

`dotnet publish .\Nostation.Clock.csproj -c Release -r win-x64` 

or

`dotnet publish .\Nostation.Clock.csproj -c Release -r win-arm64`