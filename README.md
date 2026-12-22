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
This is a tiny self-contained 1.1MB .NET Native AOT application.
It will automatically resync up to 10 (if you somehow have more than that, recompile it) discovered Matrix [Lab] NOSTATION display clocks every:
- 60 seconds
- User log-in
- USB reconnect

After observing significant clock drift in 2 different devices over very short periods of time (accumulating multiple seconds of error every elapsed minute)
the resync period was adjusted from every 30 minutes to every 1 minute.

# Build and publish
The project targets .NET 11. You will also need to install the native tools corresponding to your desired architecture.

After that, `dotnet build` will build the project.

To produce the `.exe`:

`dotnet publish .\Nostation.Clock.csproj -c Release -r win-x64` 

or

`dotnet publish .\Nostation.Clock.csproj -c Release -r win-arm64`