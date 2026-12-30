New in 0.1.3:

- **The right conversation:** after /clear or /resume in Claude Code, Continue and Roll over use the conversation that is open. Before, they used the old one.
- **A careful roll-over:** the new session starts in plan mode, so it changes nothing before you say so. Closing Compitum also stops the hand-over note.
- **Model and Effort:** Compitum asks first when its command could answer a question or send text that you have typed.
- **Pasting:** Compitum asks first when a tool would run each pasted line at once.
- **Typing:** the message box keeps the keyboard when a roll-over of another session ends.
- **Needs you:** Claude Code now tells Compitum when it asks something, so the diamond shows and Compitum asks before it closes.
- **No crash:** a session whose folder is gone, a list of sessions or folders that another program uses, or an unexpected reading no longer closes Compitum and its sessions.
- **Claude Code from the Claude desktop app:** Compitum takes the newest copy that the app has checked.
- **Less on disk:** Compitum keeps only the figures and the last event of a session, not everything that Claude Code sends.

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
