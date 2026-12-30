New in 0.1.2:

- **Choose the folder:** New session shows the folders that you used and the tools in one panel.
- **Longer messages:** the message box grows to eight lines. Shift+Enter makes a new line, and a paste keeps every line.

> [!WARNING]
> Use Compitum only in a folder that you have a copy of. The AI tools can change and delete files and run commands. Compitum does not check what they do, and it cannot undo it.

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). You need 64-bit Windows 10 or 11.
2. Unpack the zip.
3. Start `Compitum.exe`. Press **New session**, and pick the folder of your project.

You install the AI tools and sign in to them yourself.

## Things to know

- This is an early version. The tabs **Changes**, **Files** and **Web** are not built yet. Context and quota show only for Claude Code.
- When you close Compitum, every session stops. When Windows shuts down, Compitum does not ask first.
- Before each release, GitHub starts the program on Windows and opens a PowerShell session in it. A small stand-in takes the place of Claude Code; the real AI tools are not tested there.
- The files are not signed, so Windows may warn the first time. `SHA256SUMS` holds the checksum.
