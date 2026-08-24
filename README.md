<div align="center">

# 📊 ClaudeUsageHUD

**A tiny floating widget that shows your Claude Code rate-limit usage.**

Sits quietly on the desktop and shows your 5-hour and 7-day usage percentage, so you know how close you are to a rate limit before you hit it.

[![Download](https://img.shields.io/github/v/release/mrkanber/ClaudeUsageHUD?label=Download&style=for-the-badge)](https://github.com/mrkanber/ClaudeUsageHUD/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg?style=for-the-badge)](LICENSE)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-11-0078D6?style=for-the-badge)

</div>

---

## Why this exists

Claude Code doesn't show live usage anywhere in its own UI. This widget reads the same access token Claude Code already has on disk and calls the (undocumented) usage endpoint the CLI itself uses, so you get a always-visible session/week percentage without switching windows.

## Features

- **Borderless HUD** — account name, session (5h) and week (7d) usage percentage, color-coded (green → orange → red)
- **Auto-refresh** — polls every 3 minutes, no manual action needed
- **Drag anywhere** — left-click and drag to reposition
- **Launch at startup** — optional, toggleable from the right-click menu
- **Tray icon** — manual refresh / exit even if the HUD is dragged off-screen

## How it works

This app **reads** two files Claude Code already writes to your machine:

- `~/.claude/.credentials.json` — for the current OAuth access token
- `~/.claude.json` — for the account/org name shown in the widget

It sends that token to `https://api.anthropic.com/api/oauth/usage` (the same endpoint Claude Code's own CLI calls) and displays the result. **It never writes the token anywhere, never refreshes it, and never sends it anywhere except that one Anthropic endpoint.** The only thing this app persists to disk is the widget's screen position (`%AppData%\ClaudeUsageHUD\config.json`).

Because it depends on an undocumented endpoint, it may break if Anthropic changes it — there's no official API for this today.

If your token has expired and Claude Code hasn't been run recently to refresh it, the widget will show "Oturum süresi dolmuş" — just run `claude` once and it'll pick up the fresh token on the next poll.

## Download

Grab the latest build from the [**Releases**](https://github.com/mrkanber/ClaudeUsageHUD/releases/latest) page — no installer, just run the executable.

## Build from source

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download) on Windows.

```
git clone git@github.com:mrkanber/ClaudeUsageHUD.git
cd ClaudeUsageHUD
dotnet build
dotnet run
```

## Configuration

Settings live at `%AppData%\ClaudeUsageHUD\config.json` — just the widget's screen position.

## Quitting

Right-click the widget → **Çıkış**.

## Contributing

Issues and PRs are welcome. This is a small hobby project, so keep changes focused and simple.

## License

[MIT](LICENSE)
