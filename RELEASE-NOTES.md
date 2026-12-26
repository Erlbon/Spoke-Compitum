New in 0.1.1:

- **A question before it closes:** Compitum asks first when a session works or needs you, or when you have used a tool that cannot be continued later. Before, it stopped everything at once.
- **Quota in Struo and Roda:** a Claude Code session in Compitum now also passes the quota on to Spoke-Struo, if you have it. Before, its reading could stay unknown.
- **Continue a session:** `--continue "session id"` opens a Claude Code session that ran in this folder, such as a background job of Spoke-Struo.
- **Terminal:** a touchpad scrolls smoothly, Chinese, Japanese and emoji characters get their full background, and AltGr types characters such as @ and {.

> [!WARNING]
> Use Compitum only in a folder that you have a copy of. The AI tools can change and delete files and run commands. Compitum does not check what they do, and it cannot undo it.

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). You need 64-bit Windows 10 or 11.
2. Unpack the zip.
3. Open a terminal in the folder of your project, and type the full path of `Compitum.exe`. Do not start it with a double-click: the sessions then work in Compitum's own folder.

You install the AI tools and sign in to them yourself.

## Things to know

- This is an early version. The tabs **Changes**, **Files** and **Web** are not built yet. Context and quota show only for Claude Code.
- When you close Compitum, every session stops. When Windows shuts down, Compitum does not ask first.
- Before each release, GitHub starts the program on Windows and opens a PowerShell session in it. A small stand-in takes the place of Claude Code; the real AI tools are not tested there.
- The files are not signed, so Windows may warn the first time. `SHA256SUMS` holds the checksum.
