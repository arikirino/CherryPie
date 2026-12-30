# Cherry Pie

A fast, customizable radial and grid hotbar plugin for Final Fantasy XIV (Dalamud).

## Install in Dalamud
1. In-game, run `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, add:
   ```text
   https://raw.githubusercontent.com/arikirino/Noirons/main/repo.json
   ```
3. Click **+**, then **Save and Close**.
4. Open `/xlplugins` and install **Cherry Pie**.

## Features
- **Radial & Grid layouts:** Use classic radial rings or the floating **Grid (Dropdown)** button layout beside your cursor.
- **Hold or Toggle modes:** Hold a keybind and release to quick-cast (or left-click while held to trigger without closing), or toggle a hotbar open and press `Esc` to close.
- **Flexible slots:** Bind Actions, Items, Gear Sets, Macros, Emotes, Commands (with slash-command autocomplete), or nested rings.
- **Import from TPie:** One-click **Import from TPie** in **Settings > Rings** (Merge Rings or Replace All), auto-detecting TPie's `Settings.json`.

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
