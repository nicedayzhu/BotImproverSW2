# CS2-Bot-Improver – Copilot Instructions

## What this repo is

A Counter-Strike 2 mod that improves bot AI, movement, buying, cosmetics, and game rules. It ships as a collection of **CounterStrikeSharp plugins** (C# / .NET 8) plus **CS2 config files** and **bot-profile data files**.

---

## Build

Each plugin is a separate `.csproj` and must be built individually with `dotnet`:

```bash
dotnet build addons/counterstrikesharp/plugins/<PluginName>/<PluginName>.csproj
```

**BotAI** (Windows) depends on `Common.dll`. Build that shared library first:

```bash
dotnet build addons/counterstrikesharp/plugins/BotAI/Common.csproj
dotnet build addons/counterstrikesharp/plugins/BotAI/BotAI.csproj
```

All projects target **net8.0** and enable `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>` and nullable reference types.

There are no automated tests or lint scripts.

---

## Architecture

### Plugins (`addons/counterstrikesharp/plugins/`)

| Plugin | Purpose |
|---|---|
| **BotAI** (Windows) / **BotAI_for_Linux** | Core AI improvements via runtime binary memory patching of `server.dll` |
| **BotAimImprover** | Hooks `OnPlayerTakeDamagePre`; converts non-headshot bullet damage to generic to simulate more consistent bot aim |
| **BotRandomizer** | Assigns each bot a random agent model (per-team pool) and music kit that persist across respawns |
| **BotBuy** | Overhauls bot economy: tracks per-bot inventory history and enables broader buy options |
| **BotState** | Largest plugin; handles stuck detection, anti-flash, door interactions, smoke spam, movement fixes, and more via `OnTick` |
| **CS2_ExecAfter** | Utility: executes console commands after map start, map end, round start, or a timer delay |

### Config layer (`cfg/`)

`my_bot_normal_config.cfg` is the primary config. It is auto-exec'd via `gamemode_competitive_offline.cfg`. It defines:
- ConVar tuning (bot difficulty, vision, nav, economy)
- Aliases for aim style (`bot_aim_head` / `bot_aim_body` / `bot_aim_mixed`)
- Weapon loadout aliases (`ak47`, `awp`, etc.) using `bot_loadout`
- The `scouts` Flying Scoutsman mode alias
- The `\` key binding to spawn all knife variants

The `_rules_unchanged` variants of configs are for dedicated servers where game rules should not be modified.

### Difficulty system (`overrides/`)

Three difficulty tiers each hold a `botprofile.db`:

```
overrides/Low/botprofile.db
overrides/Medium/botprofile.db   ← default (HLTV-stats-based)
overrides/High/botprofile.db
```

To change difficulty the user copies the appropriate `botprofile.vpk` into `game/csgo/overrides/`.

### Localizations (`overrides/localizations/`)

Localized string files (`csgo_english.txt`, `csgo_schinese.txt`, etc.) for in-game text overrides.

---

## Key conventions

### Memory patching (BotAI)

Each patch entry in `_patchDefinitions` follows this structure:
```csharp
["PatchName"] = (
    signature:        "hex bytes to scan for in server.dll",
    patch:            "replacement bytes",
    expectedOriginal: "bytes expected at the patch site (validated before writing)",
    patchOffset:      N  // byte offset from the signature match to the actual write target
)
```
- Use `NativeAPI.FindSignature` to locate the address; never hardcode absolute addresses.
- Always validate `expectedOriginal` before writing. If the bytes don't match, the patch is skipped (not applied forcefully).
- All patches are stored in `_appliedPatches` and **must be restored** in `Unload()`.
- `MemoryPatch.SetMemAccess()` is called before any write to make memory writable.
- Comment each patch entry with its purpose and the RVA/VA for future reference.

### Plugin skeleton

Every plugin follows this CounterStrikeSharp pattern:
```csharp
public class MyPlugin : BasePlugin
{
    public override string ModuleName    => "...";
    public override string ModuleVersion => "x.y.z";
    public override string ModuleAuthor  => "...";
    public override string ModuleDescription => "...";

    public override void Load(bool hotReload) { /* register events/listeners */ }
    public override void Unload(bool hotReload) { /* cleanup */ }
}
```

### Bot-only guards

Every event handler that touches a player must guard against non-bot players:
```csharp
if (player == null || !player.IsValid || !player.IsBot) return HookResult.Continue;
```

### `Server.NextFrame()` for model/state changes

Model assignments and `SetStateChanged` calls must be deferred to the next server frame:
```csharp
Server.NextFrame(() => {
    pawn.SetModel(model);
    Utilities.SetStateChanged(pawn, "CBaseEntity", "m_CBodyComponent");
});
```

### Per-bot state storage

Per-bot runtime state is stored in `Dictionary<int, T>` keyed by `player.Slot`. Clear on map start or disconnect.

### Adding a new pro team

Teams are added only in `Commands.txt` as one-liner console commands:
```
bot_add_ct "Name1";...;mp_teamlogo_1 <tag>;mp_teamname_1 <TeamName>
bot_add_t  "Name1";...;mp_teamlogo_2 <tag>;mp_teamname_2 <TeamName>
```
Team logo tags must match CS2's built-in team logo identifiers.
