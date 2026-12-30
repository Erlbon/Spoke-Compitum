Not released yet:

- **Antigravity:** its sessions stay in the list and continue the same conversation, and **Model** lists its models. The effort is part of each model's name.
- **Send waits:** when a tool may be asking you something, **Send** asks first.
- **Dark and Light:** an open terminal changes all its text.
- **Smaller screens:** the window fits the screen.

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

New in 0.1.2:

- **Choose the folder:** New session shows the folders that you used and the tools in one panel.
- **Longer messages:** the message box grows to eight lines. Shift+Enter makes a new line, and a paste keeps every line.

New in 0.1.1:

- **A question before it closes:** Compitum asks first when a session works or needs you, or when you have used a tool that cannot be continued later. Before, it stopped everything at once.
- **Quota in Struo and Roda:** a Claude Code session in Compitum now also passes the quota on to Spoke-Struo, if you have it. Before, its reading could stay unknown.
- **Continue a session:** `--continue "session id"` opens a Claude Code session that ran in this folder, such as a background job of Spoke-Struo.
- **Terminal:** a touchpad scrolls smoothly, Chinese, Japanese and emoji characters get their full background, and AltGr types characters such as @ and {.

New in 0.1.0:

- **One window for the AI tools:** a list of sessions, the conversation, and a side pane. A session is a real command-line program, Claude Code or any other you have installed, running in a terminal drawn in Roda's look.
- **Metal Light and Dark:** the terminal's screen, text, cursor and standard colours follow the theme, and the typeface is Atkinson Hyperlegible Mono.
- **Client, model and effort:** buttons on the conversation's title strip. For Claude Code the model is opus, sonnet or haiku, and the effort is low to max.
- **Four marks:** a session needing you, working, done, or rolled over, each its own shape. For now Compitum guesses them from the screen.
- **A message box** under the conversation, and **About** with this list.
- **Light and dark icon:** the window's icon follows Windows' own setting.
- **Sessions that rest:** Claude Code sessions are kept when you close Compitum and cost no memory until you open them; opening one picks it up where it left off.
- **Context and quotas:** the conversation's title strip shows how full the session is, and the list shows the 5 hour and weekly quota with when each resets. Both come from Claude Code's own status-line feed, so a quota shows once a session is running and is never guessed.
- **Roll-over:** when you press Roll over, the session writes a hand-over note and a fresh session starts from it. The list shows when a session is nearly full (80 percent).
- **Session tree:** a rolled-over session stays in the list, folded under the one that carries on from it. A session never reports to the one it came from, so only a session that needs you lights up.
- **A safe list:** Compitum saves the list of sessions so that a stop halfway does not damage it. If the list is damaged, Compitum still starts, keeps the damaged file and tells you where it is.
- **One window:** a second start brings the open window to the front, and new sessions use the folder of that start. Two windows can no longer replace each other's list.

Not built yet: quotas and context for Antigravity and Codex, the web, changes and files tabs, and showing an old session's conversation. A client switch starts a new session without carrying the conversation over.
