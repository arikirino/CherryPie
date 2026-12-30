# Cherry Pie

A fork of [Tischel's TPie](https://github.com/Tischel/TPie) with a full performance pass, a new floating **Grid (Dropdown)** layout, a redesigned Menus & Appearance UI (drag-to-reorder, custom fonts/styling, hover-only text), slash-command autocomplete, multiline macros, smoother animations, and one-click TPie import. Lets you summon customizable radial and grid hotbars in Final Fantasy XIV (Dalamud) for Actions, Items, Gear Sets, Macros, Emotes, Commands, and nested menus.

## What's changed from TPie (TL;DR)
- **Performance overhaul:** Zero idle P/Invoke overhead, lazy game-sheet loading, async config saves, and fewer draw calls.
- **Grid (Dropdown) layout:** Summon a floating button grid beside (or centered on) your cursor in addition to classic radial rings, with Hold quick-cast or Toggle modes.
- **Redesigned UI & styling:** Drag-to-reorder menu preview, Appearance tab with custom fonts and colors, hover-only labels, and smooth eased fade/pulse animations.
- **Quality of life:** Slash-command autocomplete, multiline macros, cursor stays in place on nested menus, and one-click **Import from TPie** (`Settings > Menus`).

## Install in Dalamud
1. In-game, run `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, add:
   ```text
   https://raw.githubusercontent.com/arikirino/Noirons/main/repo.json
   ```
3. Click **+**, then **Save and Close**.
4. Open `/xlplugins` and install **Cherry Pie**.

## Features
- **Radial & Grid layouts:** Use classic radial rings or the floating **Grid (Dropdown)** button layout beside or centered on your cursor.
- **Hold or Toggle modes:** Hold a keybind and release to quick-cast (or left-click while held to trigger without closing), or toggle a hotbar open and press `Esc` to close.
- **Flexible slots:** Bind Actions, Items, Gear Sets, Macros (including multiline), Emotes, Commands (with slash-command autocomplete), or nested menus.
- **Import from TPie:** One-click **Import from TPie** in **Settings > Menus** (Merge or Replace All), auto-detecting TPie's `Settings.json`.

## Commands
| Command | What it does |
|---|---|
| `/cherrypie` or `/cpie` | Open Cherry Pie settings |

## Build from source
Requires [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Dalamud API 15.

```bat
build.bat
```

Then point **Dalamud Settings > Experimental > Dev Plugin Locations** to `CherryPie.dll`.

## Credits
Originally based on [TPie](https://github.com/Tischel/TPie) by Tischel, licensed under GNU AGPL-3.0.
