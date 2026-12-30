New in 0.1.4:

- **Antigravity:** its sessions stay in the list and continue the same conversation, and **Model** lists its models. The effort is part of each model's name.
- **Send waits:** when a tool may be asking you something, **Send** asks first.
- **Dark and Light:** an open terminal changes all its text.
- **Smaller screens:** the window fits the screen.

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
- Before each release, GitHub starts the program on Windows and opens a PowerShell session in it. Small stand-ins take the place of Claude Code and Antigravity; the real AI tools are not tested there.
- The files are not signed, so Windows may warn the first time. `SHA256SUMS` holds the checksum.
