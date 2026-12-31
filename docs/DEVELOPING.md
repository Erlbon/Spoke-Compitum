# Spoke-Compitum for developers

Back to the [README](../README.md).

## Build

You need 64-bit Windows 10 or 11 and the .NET 10 SDK.

Compitum builds against the terminal engine and the terminal control of
[Spoke-Quadrum](https://github.com/Erlbon/Spoke-Quadrum). Put both repositories in the same folder, with these names:

```powershell
git clone https://github.com/Erlbon/Spoke-Quadrum.git
git clone --recurse-submodules https://github.com/Erlbon/Spoke-Compitum.git
cd Spoke-Compitum
dotnet build src/Compitum/Compitum.csproj
```

The program is then `src\Compitum\bin\Debug\net10.0-windows\Compitum.exe`.

On Linux, it builds with `-p:EnableWindowsTargeting=true`, but does not run. The tests run only on GitHub.

## Release

`pack.ps1` makes the files of a release. GitHub does this on Windows for each pull request (`.github/workflows/release.yml`), and starts the
packed program with a PowerShell session. `tests/Check-Sessions.ps1` then checks the quota, `--continue`, a changed conversation, a
missing folder and the question before closing, with a stand-in for Claude Code. To release a new version, in one pull request:

1. Change the version in `Directory.Build.props`.
2. Write the release notes in `RELEASE-NOTES.md`, and name the version there. Add it to `CHANGELOG.md`.
3. If Spoke-Quadrum's terminal has changed, change its commit in the workflow.

Merge the pull request when its check passes. GitHub then publishes the release.

## How it works

- **Look:** each session is a real command-line program in a pseudo-console (ConPTY). Compitum draws the terminal in Roda's
  look, Metal Light or Dark.
- **Clients:** `Clients.cs` finds the programs and makes their command lines.
- **Command line:** `--open "<client name>"` and `--dark` are for the user. Roda's Code room can use `--open`.
  `--continue "<session id>"` continues a Claude Code session of the folder that Compitum starts in.
- **One copy:** `OneCopy.cs` lets one window run for each user. A second start sends its folder, `--open` and `--continue` to that window through a
  named pipe, and ends with exit code 0. If the window does not answer in ten seconds, the exit code is 1.
- **Status line:** `Compitum.exe --statusline <session>` is for Claude Code only. Compitum passes it a settings file with `--settings`,
  one for each session. Claude Code then runs this command and gives it the context and the quota. If Spoke-Struo's folder is there, the command also
  writes the quota to `quota\claude-code-cli.json` in it, in the form of Spoke-Struo's own status line.
- **Hooks:** the same settings file makes Claude Code run `Compitum.exe --hook <session>` when a conversation starts, at each message,
  and when it asks something. Compitum keeps only the event and the id of the conversation. `Id` in `sessions.json` is Compitum's own
  name for a session, and `ToolId` is the conversation that is open in it: `/clear` changes only the second.
- **State:** `Dispatch.cs` reads and writes Compitum's files. [Sessions](SESSIONS.md) says where they are and lists them.
- **Changelog:** `CHANGELOG.md` is built into the program and shown in **About**.
