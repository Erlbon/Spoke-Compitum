# Spoke-Compitum

*compitum*, Latin: a crossroads. One window where Roda's AI clients meet: a list of sessions, the conversation, and a side pane.
Each session is a real command-line program (Claude Code, or another you have installed) running in a terminal drawn in
Roda's look, Metal Light or Dark.

Part of the Roda Works. Status: first slice, see `CHANGELOG.md` for what works and what is not built.

Build: `dotnet build src/Compitum/Compitum.csproj`. It expects Spoke-Quadrum beside it (`..\Spoke-Quadrum`), whose terminal
engine and terminal control it builds against. Needs the .NET 10 SDK and 64-bit Windows 10 or 11.

Start a client at launch: `Compitum.exe --open "Claude Code"` (add `--dark` for the dark theme).

Licence: Apache License 2.0. Third-party code and fonts: `THIRD-PARTY-NOTICES.md`.
