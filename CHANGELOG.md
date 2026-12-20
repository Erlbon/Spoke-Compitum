New in 0.1.0:

- **One window for the AI tools:** a list of sessions, the conversation, and a side pane. A session is a real command-line program, Claude Code or any other you have installed, running in a terminal drawn in Roda's look.
- **Metal Light and Dark:** the terminal's screen, text, cursor and standard colours follow the theme, and the typeface is Atkinson Hyperlegible Mono.
- **Client, model and effort:** buttons on the conversation's title strip. For Claude Code the model is opus, sonnet or haiku, and the effort is low to max.
- **Four marks:** a session needing you, working, done, or rolled over, each its own shape. For now Compitum guesses them from the screen.
- **A message box** under the conversation, and **About** with this list.
- **Light and dark icon:** the window's icon follows Windows' own setting.
- **Sessions that rest:** Claude Code sessions are kept when you close Compitum and cost no memory until you open them; opening one picks it up where it left off.
- **Context and quotas:** the conversation's title strip shows how full the session is, and the list shows the 5 hour and weekly quota with when each resets. Both come from Claude Code's own status-line feed, so a quota shows once a session is running and is never guessed.
- **Roll-over:** when a session is nearly full (80 percent) and quiet, or when you press Roll over, the session writes a hand-over note and a fresh session starts from it.
- **Session tree:** a rolled-over session stays in the list, folded under the one that carries on from it. A session never reports to the one it came from, so only a session that needs you lights up.

Not built yet: quotas and context for Antigravity and Codex, the web, changes and files tabs, and showing an old session's conversation. A client switch starts a new session without carrying the conversation over.
