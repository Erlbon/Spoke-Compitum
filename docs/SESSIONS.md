# Sessions in Compitum

Back to the [README](../README.md).

## Close and continue

> [!WARNING]
> Wait until the tools are quiet before you close Compitum. Closing stops every session. Compitum asks you first if it sees that
> a session works or needs you, but it guesses this from the screen. When Windows shuts down, it does not ask.
> A tool that is changing files stops in the middle. Compitum cannot undo what it has done.

| Session | After you close Compitum |
|---|---|
| Claude Code | It stays in the list. Click it to continue the same conversation. |
| Antigravity | The same, once you have sent it a message. Before that, it is gone from the list. |
| Codex and PowerShell | It is gone from the list. |

A session in the list that is not open uses no memory. Compitum starts it again only when you click it. If its folder is not there
any more, the session says so and does not start.

If you use `/clear` or `/resume` in Claude Code, the session in the list follows the conversation that is open then. After `/clear`,
this happens with your first message. Claude Code keeps the conversation before it: use `/resume` there to find it.

Only one Compitum window can be open. If you start Compitum again, the open window comes to the front. New session then starts with the
folder of that start picked, if it was started in a project's folder. The sessions that are already open keep their own folder.

To continue a Claude Code session that ran outside Compitum, start `Compitum.exe --continue "session id"` in the folder that the
session ran in. Claude Code finds a session only from its own folder.

## When a tool asks you something

**Send** asks first when Claude Code asks you something, or may still ask if it can trust the folder. Antigravity, Codex and
PowerShell tell Compitum nothing: it sees their question only if they ring the terminal's bell. Look at the conversation
before you press **Send**.

## Change the tool, the model or the effort

The buttons are above the conversation.

- **The tool:** starts a new session in the same folder. The conversation does not go with it. The old session continues to run.
- **Antigravity's model:** Compitum stops Antigravity and starts it again with the model, in the same conversation. The effort is
  part of the model's name. Compitum asks first if Antigravity may be working or asking.
- **Claude Code's model** and **effort:** Compitum sends `/model` or `/effort` to Claude Code. Do this when Claude Code is not asking
  you a question. Compitum asks you first if it sees a question, or if text that you typed may still wait in the conversation.

> [!NOTE]
> Claude Code saves the model that you choose this way as your default. It then also applies to new sessions outside Compitum. The same
> goes for the effort, but not for **max**.

## Roll over to a new session

A Claude Code session can hold only so much text. A roll-over starts a new session with a note about the work so far.

When a session is 80 percent full, the list shows how full it is. Press **Roll over** when it suits you. Compitum never starts a
roll-over by itself.

> [!WARNING]
> Answer Claude Code's questions, and let long commands finish, before you press **Roll over**. A roll-over stops the old
> session at once, with a question or a command that is still open.

What Compitum does:

1. It stops the old session.
2. It asks Claude Code for a note about the work. Claude Code reads the whole conversation again, which uses some of your quota.
3. It starts a new session in the same folder, with the same model and effort. The new session gets the note.

The new session starts in Claude Code's plan mode: it tells you where the work stands, and does not change files. To let it work,
press **Shift+Tab** in the conversation until it shows the mode that you want.

This can take up to ten minutes. If the note fails, or the new session does not start, the old session stays in the list. Click it to
continue it. If you close Compitum in this time, the note stops too.

The old session stays under the new one. Click **earlier session** to see it. Compitum cannot open its conversation again, but
Claude Code still has it:

1. Click the old session. In the **Session** tab, find its **Id**.
2. Open a terminal in the folder of the session.
3. Type `claude --resume` and the id, then press **Enter**. This needs `claude.exe` in a folder on your PATH.

## What Compitum saves

Everything is in `Home\<your user name>\Compitum` in the Roda folder (usually `C:\Roda`), as text that is not encrypted.
Without Roda on the PC, it is in `%LOCALAPPDATA%\Compitum`. Compitum moves the files from there when it finds Roda.


| File or folder | What it is |
|---|---|
| `sessions.json` | The list of your Claude Code and Antigravity sessions: title, folder, model and effort |
| Files with `damaged-` and a time in the name | A list that Compitum could not read. Compitum started with an empty list and kept this file. |
| `folders.txt` | The six folders that you used last, for **New session** |
| `compitum.lock` | Stops a second Compitum from using the same list. |
| `handover` | The notes from the roll-overs |
| `status` | For each Claude Code session: the last reading of context and quota, the last event, and the settings that ask for them. These settings are added to your own and do not change them. For each Antigravity session: its log. |

Compitum empties `status` each time it starts. It never deletes the other files. The conversations are not here: Claude Code keeps
them itself. A file `claude-settings.json` is from version 0.1.2 or older. You can delete it.

There is no button to take a session out of the list. To empty the list, close Compitum and delete `sessions.json`. This does not
delete the conversations in Claude Code, but you need the id of a session to find it again.
