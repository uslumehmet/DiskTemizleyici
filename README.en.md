# Disk Cleaner (Disk Temizleyici)

[Türkçe](README.md) | **English**

A small Windows app that cleans up unneeded files to free disk space. It shows every file it will delete and explains under each option what happens if you delete it.

**[Download DiskTemizleyici.exe](https://github.com/uslumehmet/DiskTemizleyici/releases/latest/download/DiskTemizleyici.exe)** · Windows 10 / 11 · No installation needed

![Suggestions](docs/suggestions.png)

![Large files](docs/large-files.png)

## What it does

It has three tabs:

- **Junk Files:** %TEMP%, Windows\Temp, crash dumps, Windows error reports, thumbnail cache, Prefetch and the Recycle Bin
- **Suggestions:** pip, npm, Yarn, NuGet, Gradle, Maven, Cargo and Go caches; Chrome, Edge, Brave, Opera and Firefox caches; Windows Update and Delivery Optimization caches; turning off hibernation. Only what exists on your PC is listed, largest first: "Deleting the npm cache frees 1.9 GB."
- **Large Files:** the 100, 500 or 1000 largest files on a drive or in a folder you choose

On every tab:

- Click a category to see every file it will delete with its full path, and untick the ones you want to keep
- Each option has a "What it deletes" and a "What happens" explanation
- Before deleting, it tells you how many files and how much space will go; afterwards it shows what was deleted and what was skipped and why
- Turkish and English interface

## Safety

- Nothing on the Suggestions tab is ticked to start with. On the Junk Files tab, Prefetch and the Recycle Bin also start unticked
- Temporary files changed in the last 24 hours start unticked, because a running installer may be using them
- Files in use by an open program are skipped and the cleanup carries on
- It never follows folder links (junctions). Even if a link inside %TEMP% points to another folder, files there are not touched. Right before each file is deleted, it checks again that the file is still inside its own folder
- For browsers only the cache is deleted. Cookies, history and saved passwords are not
- Large files are not deleted permanently; they go to the Recycle Bin. `pagefile.sys`, `hiberfil.sys` and files in folders such as Windows and Program Files are listed but cannot be ticked
- After turning off hibernation you can turn it back on from the same place

It does not clean the registry. Cleaning the registry frees no space, does not make the PC faster and can break things. The app does not connect to the internet.

## Usage

Download the exe and double-click it. Prefetch, Windows\Temp and hibernation need administrator rights, so Windows asks for permission when the app starts. The app scans the disk on its own when it opens.

Tick the category you want to clean, look at the files on the right and click **Clean**. Double-click a file to show it in File Explorer.

On first launch Windows may show a "Windows protected your PC" message. The app is not code-signed, so you can get past it with **More info → Run anyway**.

## Development

Written in C# with .NET 10 (WinForms). Building the code requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). It is not needed to use the app.

```
dotnet run --project src/DiskTemizleyici
dotnet test
```

- `src/DiskTemizleyici`: the window and Windows actions
- `src/DiskTemizleyici.Core`: categories, scanning and safe deletion rules
- `tests`: unit tests

## License

[MIT](LICENSE)
