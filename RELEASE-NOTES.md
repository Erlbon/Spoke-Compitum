New in 0.1.0: the first release of Compitum, one window for Claude Code, Antigravity, Codex and PowerShell.

- **Sessions in one list:** each tool runs in its own session. A mark shows if it needs you, works or is quiet.
- **Claude Code:** change the model and the effort with buttons, see how full the session is and how much quota you have used, and continue your sessions after a restart.
- **Roll over:** continue a full Claude Code session in a new one, with a note about the work so far.

> [!WARNING]
> Use Compitum only in a folder that you have a copy of. The AI tools can change and delete files and run commands. Compitum does not check what they do, and it cannot undo it.

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). You need 64-bit Windows 10 or 11.
2. Unpack the zip.
3. Open a terminal in the folder of your project, and type the full path of `Compitum.exe`. Do not start it with a double-click: the sessions then work in Compitum's own folder.

You install the AI tools and sign in to them yourself.

## Things to know

- This is an early version. The tabs **Changes**, **Files** and **Web** are not built yet. Context and quota show only for Claude Code.
- Closing Compitum stops every session at once, also one that is working.
- Before each release, GitHub starts the program on Windows and opens a PowerShell session in it. The AI tools are not tested there.
- The files are not signed, so Windows may warn the first time. `SHA256SUMS` holds the checksum.
