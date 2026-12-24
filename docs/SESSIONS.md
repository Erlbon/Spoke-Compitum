# Sessions in Compitum

Back to the [README](../README.md).

## Close and continue

> [!WARNING]
> Wait until the tools are quiet before you close Compitum. Closing stops every session at once and does not ask you first.
> A tool that is changing files stops in the middle. Compitum cannot undo what it has done.

| Session | After you close Compitum |
|---|---|
| Claude Code | It stays in the list. Click it to continue the same conversation. |
| Antigravity, Codex and PowerShell | It is gone from the list. |

A session in the list that is not open uses no memory. Compitum starts it again only when you click it.

Use one Compitum window at a time. Two windows save the same list, and the last one to save replaces the list of the other.

## Change the tool, the model or the effort

The buttons are above the conversation.

- **The tool:** starts a new session in the same folder. The conversation does not go with it. The old session continues to run.
- **The model** and **the effort:** Compitum sends `/model` or `/effort` to Claude Code. Do this when Claude Code is not asking
  you a question.

## Roll over to a new session

A Claude Code session can hold only so much text. A roll-over starts a new session with a note about the work so far.

It starts in two ways:

- You press **Roll over**.
- The session is 80 percent full and nothing has changed on its screen for 30 seconds. Compitum then starts it without a
  question. You cannot turn this off.

> [!WARNING]
> Answer Claude Code's questions, and finish long commands, before the session is 80 percent full. A roll-over stops the old
> session at once, with a question or a command that is still open. The new session then starts to work by itself.

What Compitum does:

1. It stops the old session.
2. It asks Claude Code for a note about the work. Claude Code reads the whole conversation again, which uses some of your quota.
3. It starts a new session in the same folder, with the same model and effort. The new session gets the note.

This can take up to ten minutes. If the note fails, the old session stays in the list. Click it to continue it.

The old session stays under the new one. Click **earlier session** to see it. Compitum cannot open its conversation again, but
Claude Code still has it:

1. Click the old session. In the **Session** tab, find its **Id**.
2. Open a terminal in the folder of the session.
3. Type `claude --resume` and the id, then press **Enter**. This needs `claude.exe` in a folder on your PATH.

## What Compitum saves

Everything is in `%LOCALAPPDATA%\Compitum`, as text that is not encrypted:

| File or folder | What it is |
|---|---|
| `sessions.json` | The list of your Claude Code sessions: title, folder, model and effort |
| `handover` | The notes from the roll-overs |
| `status` | The last reading of context and quota from each session |
| `claude-settings.json` | Asks Claude Code for that reading. Your own Claude Code settings do not change. |

Compitum never deletes these files. The conversations are not here: Claude Code keeps them itself.

There is no button to take a session out of the list. To empty the list, close Compitum and delete `sessions.json`. This does not
delete the conversations in Claude Code, but you need the id of a session to find it again.
