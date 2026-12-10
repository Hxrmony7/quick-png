# QuickPNG

A lightweight, sleek, always-on-top Windows clipboard & screenshot utility (~77 KB standalone `.exe`, zero external dependencies). Paste any `Win+Shift+S` screenshot and save, resize, convert, or drag it straight out as a real file—no Paint required.

## Features

- **Instant Paste & Drag-In (`Ctrl+V` / `Ctrl+Alt+V`):** Auto-loads clipboard screenshots on startup, or press `Ctrl+Alt+V` from any app (even from the system tray) to pop QuickPNG open with your latest snip ready.
- **Drag-Out as a Real File:** Drag the preview straight out into Discord, Chrome, Slack, or File Explorer as a real `.png`, `.jpg`, `.bmp`, or `.ico` file.
- **1-Click Quick Save (`Ctrl+S` / `Enter`):** Saves directly to your chosen folder (`Downloads` by default) with editable timestamped filenames, live extension badge, and estimated output file size.
- **Format & Resize:** Switch cleanly between **`PNG`**, **`JPG`** (with dynamic Quality slider), **`BMP`**, and multi-resolution Windows **`ICO`** (`16–256 px`). Resize with `100% / 75% / 50% / 25%` presets or aspect-locked `W × H` inputs.
- **Quick Edits with Undo (`Ctrl+Z`):** Interactive drag-to-crop (`C`), Auto-Trim solid/transparent borders, Rotate 90°, Flip Horizontal/Vertical, Copy resized image back to clipboard (`Ctrl+Shift+C`), and Copy as Base64 Data URI.
- **Toggleable Power Modes (`···` menu or tray):**
  - **Auto-Save Clipboard Snips:** Zero-polling Win32 clipboard listener that automatically saves every `Win+Shift+S` screenshot straight to your folder.
  - **Discord Fit (`< 8 MB`):** Automatically ensures saved/dragged images stay under Discord's upload limit.
  - **Batch Convert Multi-File Drop:** Drop multiple images onto QuickPNG to convert/resize all of them in one shot.

## Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+Alt+V` | Global Quick Paste (restores from tray & pastes clipboard image) |
| `Ctrl+V` | Paste image from clipboard |
| `Ctrl+S` / `Enter` | Quick Save to default folder |
| `Ctrl+Shift+C` | Copy resized/edited image back to clipboard |
| `C` | Toggle interactive Crop mode (`Esc` to cancel) |
| `Ctrl+Z` | Undo last edit |
| `1` – `4` | Switch format (`PNG`, `JPG`, `BMP`, `ICO`) |

## Installation

1. Download **`QuickPNG-Setup.exe`** from the latest Release.
2. Run the installer (per-user install, no admin rights required).
3. Launch **QuickPNG** from the Start Menu or Windows Search.

> **Note:** Because the installer is not signed with a commercial certificate, Windows SmartScreen may show a warning on first run. Click **More info → Run anyway** to proceed.

## Building from Source

Requires Windows 10/11 with the built-in .NET Framework 4.x C# compiler (`csc.exe`).

```powershell
# Build standalone QuickPNG.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Build QuickPNG-Setup.exe (requires Inno Setup 6)
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

## License

MIT
