# Spoke-Compitum

Spoke-Compitum is one window for the command-line programs of AI tools, such as Claude Code. It shows a list of your
sessions, the conversation, and details of the session. It is made for [Roda](https://github.com/Erlbon/Roda), a desktop
for Windows, but it also works alone.

*Compitum* is Latin for "a crossroads".

> [!WARNING]
> Start Compitum only in a folder that you have a copy of. The AI tools can change and delete files and run commands on
> your PC. Compitum does not check what they do, and it cannot undo it. Read each question from the tool before you say yes.

## Download

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).
2. Download the zip from the [latest release](https://github.com/Erlbon/Spoke-Compitum/releases/latest).
3. Unpack it, and follow [First steps](#first-steps).

Compitum is new, and this is an early version. The files are not signed, so Windows may warn the first time.

## What it can do

- Run Claude Code, Antigravity, Codex and PowerShell, each in its own session.
- Change the model and the effort of Claude Code, and the model of Antigravity, with buttons.
- Keep your Claude Code and Antigravity sessions when you close Compitum, and continue them later.
- Show how full a Claude Code session is, and how much of your quota you have used.
- Continue a full session in a new one, with a note about the work so far.

The tabs **Changes**, **Files** and **Web** are not built yet. Context and quota show only for Claude Code.

## What you need

- 64-bit Windows 10 or 11
- The [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- One or more of the AI tools. You install them and sign in to them yourself.

Compitum shows the tools that it finds when it starts:

| Name in Compitum | What it looks for |
|---|---|
| **Claude Code** | `claude.exe` in a folder on your PATH, or the copy in the Claude desktop app |
| **Antigravity** | `agy.exe` in a folder on your PATH |
| **Codex** | `codex.exe` in a folder on your PATH |
| **PowerShell** | PowerShell 7, or else Windows PowerShell |

## First steps

1. Press **New session**.
2. Pick the folder. The folder that you used last is picked already. Press **Another folder...** for a new one.
3. Press the tool.
4. Look at **Folder** in the **Session** tab. Make sure that it is the correct folder.
5. Type in the box below the conversation, then press **Enter** or **Send**. **Shift+Enter** makes a new line.

> [!WARNING]
> Look at the conversation before you press **Send**. Compitum types your text into the tool and presses Enter. If the tool
> asks a question at that moment, this can answer it. In PowerShell, your text runs as a command.

You can also type directly in the conversation. There, **Ctrl+Shift+C** copies and **Ctrl+Shift+V** pastes. A right-click copies
the selected text, or pastes when nothing is selected. Compitum asks you first if the text has more than one line and the tool takes
each line at once, as PowerShell can.

### Start options

| Option | What it does |
|---|---|
| `--open "Claude Code"` | Starts this tool at once. Use a name from the table above. |
| `--continue "session id"` | Continues a Claude Code session that ran in this folder. |
| `--dark` | Starts with the dark look. If Compitum is already open, its look does not change. |

## What the marks mean

| Mark | Meaning |
|---|---|
| Diamond | The tool needs you. |
| Turning arc | The tool is working. |
| Tick | The tool is quiet, or it has stopped. |
| Square | A new session has taken over this one. |

Claude Code tells Compitum when it asks you something. This can take two seconds to show. For the other tools, Compitum guesses it
from what is on the screen: a tool that asks you something without a sound shows a tick. Look at the conversation to be sure.

## What Compitum gives to the tools

Compitum starts each tool in your folder, with the same rights as you. It does not add permissions, and it does not take any
away. The tool's own settings decide when it asks you first.

- **Claude Code** gets the session, the model, the effort and your messages. A new session starts with the model Opus.
- Compitum also asks Claude Code for the context and the quota. For this, it replaces your own status line in these sessions.
  If you have Spoke-Struo, Compitum passes the quota on to it.
- Compitum adds hooks to these sessions, so that Claude Code tells it which conversation is open and when it asks you something.
- **Antigravity** gets the folder, your messages, the model that you choose, and a place for its log. Compitum reads the
  conversation's id there.
- **The other tools** get only the folder and your messages.

Compitum has no account and does not use the internet itself. The AI tools do: they send your messages, and the files that
they read, to their makers. Their makers' terms and prices apply.

## Close, continue and take over

Closing Compitum stops every session. It asks you first if a session works or needs you, or if you have used a tool that cannot
be continued later. Claude Code and Antigravity sessions stay in the list. The other sessions do not.

When a Claude Code session is 80 percent full, Compitum shows it in the list. Press **Roll over** to move the work to a new
session. This uses some of your quota. Read more in [Sessions](docs/SESSIONS.md).

## Help and contact

Questions, bugs and ideas: [open an issue](https://github.com/Erlbon/Spoke-Compitum/issues). **Send feedback...** in
**About** opens the same page. You see the text first, and nothing goes out until you send it.

Do not post a security problem in public. Write to [erlbon@proton.me](mailto:erlbon@proton.me).

## For developers

The build and the design are in [docs/DEVELOPING.md](docs/DEVELOPING.md). What works now is in [CHANGELOG.md](CHANGELOG.md).

## Licence

Apache License 2.0, see [LICENSE](LICENSE). For the other code and the fonts, see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
