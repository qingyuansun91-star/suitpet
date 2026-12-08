# Sun Xiaochuan Desktop Pet

A Windows desktop pet that wanders around your screen, talks when you click it,
and runs away in panic from a bucket of hot porridge.

![Console](docs/console.png)

## What it is

A sprite of a man that walks around your desktop. Click him and he plays a random
voice clip (the file name is used as the caption). A control panel styled like an
old stamped document lets you change how many pets there are, what they say, and
how fast they move.

Single-file exe, no installer, no network access, no registry writes, no admin rights.

## Features

- Wanders randomly across the whole screen, flips when it hits an edge
- Click to play a random voice clip + speech bubble
- Control panel: count (1–12), lines, speech rhythm, speed, size
- A draggable "100°C porridge" bucket — drag it near him and he bolts at 12× speed
- Always on top, no taskbar button, never steals focus
- Single instance: clicking the desktop icon just reopens the panel

## Install

**Download**: grab `SuitPet.exe` from [Releases](../../releases) and double-click it.

**Or let your AI agent do it** — paste this into your assistant:

```
Install a Windows desktop pet from github: qingyuansun91-star/suitpet
1. Download the latest SuitPet.exe from its Releases page
2. Put it in %LOCALAPPDATA%\Programs\SuitPet\
3. Create a desktop shortcut named "孙笑川桌宠" using the exe's own icon
4. Launch it and tell me how the control panel works
```

## Build from source

Requires the .NET 8 SDK on Windows:

```powershell
.\build.ps1
```

or:

```powershell
dotnet publish src\SuitPet.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

## Privacy

No network requests, no clipboard/filesystem scraping beyond its own `voices` folder,
no registry entries, no autostart. Uninstall = delete the exe and the folder.

## Custom voices

The exe ships with **16 built-in voice clips**, so it works out of the box.
To use your own, create a `voices` folder next to the exe and drop
`mp3/wav/m4a` files in it — it overrides the built-in set. The **file name
becomes the caption** shown in the bubble.

Lookup order: `pet.json` → `voices` next to the exe → built-in.

## License

Code: MIT. Character art and the 16 voice clips are bundled by the project
author; redistribute at your own responsibility.
