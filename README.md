# Vanaportal Patcher

Vanaportal Patcher downloads and installs the latest Final Fantasy XI version update.
Updates are provided by [Vana Portal Downloads](https://vana-portal.com/downloads). The patcher checks Vana Portal for the latest update and downloads the matching files.

## Features

- Finds an FFXI installation using the PlayOnline registry settings.
- Downloads the update for that installation.
- Checks the download before installing it.
- Copies update files into the game folder and replaces files with matching names.
- Supports light and dark appearance.
- Closes the app after successful installation of version update files automatically.

#

![alt](Assets/Demo/demo-1.png)

*Start screen*

![alt](Assets/Demo/demo-2.png)

*Start screen, light mode*


![alt](Assets/Demo/demo-3.png)

*Downloaded latest update to temp folder*


![alt](Assets/Demo/demo-4.png)

*Dialog window with warning about what will happen during installation.*

## Build from source

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Clone or download this repository.
3. Double-click `build.cmd` to build and run the patcher.

The Microsoft Store version includes what it needs to run; users do not need to install .NET separately.
