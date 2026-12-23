# Stardew Valley Guard

*English · [Tiếng Việt](README.vi.md)*

> [!WARNING]
> **Back up your save first.** Once you turn a reaction on, this mod changes the shared save. It can take money back, remove items from chests, reset or wither crops, and with experimental options it can slow machines, stop crops growing, make animals unhappy or collect debt. Detection can be wrong, especially alongside other mods that change money, items or speed, so an honest player could lose progress.
>
> Start in report-only mode (the default) for a few sessions and check the log before turning reactions on. Experimental features are more likely to flag honest players.
>
> If the mod got it wrong, open the Log tab and press Undo, or run `svguard undo` in the SMAPI console. Some things can't be restored, such as a crop that was already harvested.

A SMAPI mod for multiplayer Stardew Valley 1.6. It runs on the host, notices when a farmhand is using cheats (CJB Cheats Menu and similar), tells you why, and can optionally undo part of what the cheat did to the shared farm.

Only the host needs it. It starts in report-only mode: every reaction is off until you turn it on, and it never kicks anyone by itself.

Source and releases: <https://github.com/xnhanh/svguard> · Nexus Mods: <https://www.nexusmods.com/stardewvalley/mods/57524>

> **Status:** this is a hobby project I work on in my spare time, so updates come whenever I can. Issues and pull requests are always welcome. I read every one, though replies may take a little while.

The menu, event log and messages are in English or Vietnamese: set it under Basics, Language (Auto, English or Vietnamese). Auto picks Vietnamese when Windows or the game uses Vietnamese, and English otherwise.

Some parts are still Vietnamese only: the `svguard doctor` and `svguard report` output, detailed log files, and code comments and rule ids.


<!-- Screenshots to add: images/menu.png (the ~ menu, tab Rules) and images/log.png (tab Log). Then show them here with ![The settings menu](images/menu.png) -->

## Install

Requires Stardew Valley 1.6 and [SMAPI](https://smapi.io) 4.x.

1. Download the mod from the [releases page](https://github.com/xnhanh/svguard/releases) and unzip it. If there is no release yet, see [Building from source](#building-from-source).
2. Put the mod folder in the game's `Mods` folder.
3. Start the game through SMAPI and host a multiplayer farm.

Use separate wallets if you can. With a shared wallet the mod can't tell whose money is whose, so it turns off the per-player money rules and only warns you when the shared money rises for no clear reason.

## Using it

The mod checks each farmhand every half second and gives them a suspicion score. Each suspicious event adds points, and points fade over time (halving about every 10 minutes). When someone reaches "medium" you get an alert on screen.

| Level | From |
| --- | --- |
| Low | 5 points |
| Medium | 15 points |
| High | 40 points |
| Very high | 100 points |

A score is a hint, not proof. Check the reasons before you blame anyone.

- Press `` ` `` or `~` to open the settings menu. It needs no other mod; Generic Mod Config Menu also works if you have it.
- Press F8 for the scoreboard.
- Type `svguard explain <name>` in the SMAPI console to see why someone got points.

Menu tabs:

| Tab | Contents |
| --- | --- |
| Basics | How and when you are alerted |
| Rules | What the mod watches for |
| Reactions | What the mod may do about it |
| Advanced | Fine-tuning |
| Log | What happened, with an Undo button |

Click a number to type a value, then press Save.

## What it can and can't do

The game trusts each player's computer with their money, backpack, skills and position. The host can see those things but can't reliably change them, because the player's game just writes the old value back. Crops, chests, machines and animals live on the host's side, so the mod can do more there.

| Cheat | Noticed? | Can be undone if you allow it? |
| --- | --- | --- |
| Money from nowhere | yes | often, with separate wallets |
| Items from nowhere | yes | only after they are put in a chest on the host's map |
| Crops growing mid-day | yes | yes, the crop is reset or withered |
| Qi Gems from nowhere | yes | no, log only |
| Speed, teleporting, walking through walls | yes | no, log only |
| Infinite energy | yes | no, log only |
| Sudden friendship with villagers | yes | no, log only |
| Skill levels that don't match experience | yes | no, log only |
| Extra Golden Walnuts | warns, can't tell who | no |
| Infinite health | no, the game doesn't send health to the host | no |

Splitting a cheat into many small amounts doesn't hide it; they are added up. For crops, the mod only names someone if they were alone there.

It also can't catch a cheating host (the host runs the world, so the mod trusts them), can't stop a cheat before it happens, and isn't always right. It can miss cheats and flag honest players, especially when other mods change money, items or speed. Mod lists come from each player's computer and can be faked.

The mod reads each player's SMAPI mod list and tells you if it sees a cheat mod. Tractor Mod and Stardew Valley Expanded are on the allowed-mods list, so related rules are skipped for people who use them. Add more with `svguard allow`.

Rules that are off by default: bigger backpack without paying Pierre, house upgrade without Robin, instant buildings, self-watering soil, instant tool upgrades, professions that don't match skill levels, and bursts of Iridium-quality items.

## Reactions

All off by default, in the Reactions tab. I suggest playing a few sessions in report-only mode first.

| To do this | Turn on | Effect |
| --- | --- | --- |
| Take back cheated money | Enable silent revert | After a short random delay the host removes the cheated amount |
| Take cheated items out of chests | Enable silent revert (and Take cheated items out of chests, on by default) | Flagged items that player just stored are removed |
| Undo crops grown by cheats | Enable silent revert and Also revert mid-day crop growth | The crop is reset to its earlier stage or withered, as chosen in How to revert crops |
| Slow the cheater's own machines | Slower machines | Only machines they placed |
| Stop the cheater's own crops growing some nights | Crops skip growing some nights | Only crops they planted |
| Make the cheater's own animals do worse | Animals do worse | Only animals they own |

- By default a reaction only runs once a player's score is high. You can lower or raise that level in the Reactions tab.
- Taking money back works on cheats that add money. If a cheat keeps locking the money at a fixed amount, the mod stops and says so in the log.
- If the cheated money was already spent, the rest becomes a debt plus 10%. It is taken from the player's wallet above 300g (switch Collect debt straight from the wallet, on by default) and from half of the money they earn later. It only runs when the money reaction or money fines are on. This is experimental; turn it off with Pay off debt gradually.
- Experimental, off by default: noticing machines that finish too fast, animals whose friendship jumps, and luck that changes mid-day; automatic fixing of those machines and animals; money fines.

If the mod got it wrong, open the Log tab, select the line and press Undo, then again to confirm. Some things can't be restored, such as a crop that was already harvested.

## Console commands

Type these in the SMAPI console on the host's computer. `svguard help` lists them all.

| Command | What it does |
| --- | --- |
| `svguard status` | Everyone's suspicion score |
| `svguard explain <name>` | Why a player got points |
| `svguard reset <name>` | Clear a score after a false alarm |
| `svguard kick <name>` | Kick a player (manual only) |
| `svguard log [count]` | Print recent events |
| `svguard undo [number]` | List what can be undone, or undo one |
| `svguard mods [name]` | Show players' SMAPI mods |
| `svguard allow` | Manage allowed mods, e.g. `svguard allow add <ModId> <group>` |
| `svguard menu open` | Open the settings menu |
| `svguard board` | Open the scoreboard |
| `svguard doctor` | Check that the mod itself is working |
| `svguard report` | Make a zip for a bug report |

## What has been tested

Tried in a real game, with a host and one farmhand using CJB Cheats Menu: money cheats and quietly taking the money back, movement speed, infinite energy, villager friendship, crops growing mid-day and withering them, kicking, the shipping bin, `svguard doctor`, and the log surviving a restart.

Only checked by automated tests so far: everything else. That includes the seven rules above that are off by default, the experimental machine and animal features, penalties on a cheater's own machines, crops and animals, taking items back from chests, and the allowed-mods list.

To try the off-by-default rules, turn them on in the Rules tab, or set these to `true` in the `Detection` block of `config.json`: `EnableBackpackRule`, `EnableHouseUpgradeRule`, `EnableFastBuildRule`, `EnableAutoWaterRule`, `EnableToolUpgradeRule`, `EnableProfessionRule`, `EnableIridiumRule`. Test them yourself before trusting the results.

## Configuration

`config.json` is created the first time you run the mod. The in-game menu is the easier way to change it. Detailed logs are in `Mods/<mod folder>/logs/`, named `guard-YYYYMMDD.log`.

## Reporting a bug

1. On the host's computer, run `svguard report` in the SMAPI console. It creates `svguard-report-YYYYMMDD-HHMM.zip` in the mod folder.
2. Upload your `SMAPI-latest.txt` at [smapi.io/log](https://smapi.io/log) and copy the link.
3. [Open an issue](https://github.com/xnhanh/svguard/issues) with the zip, the link, and what happened.

The zip has no save files. Folder paths, your computer's name and email addresses are hidden. Character names, player IDs and mod lists are kept because they help find the problem. It contains the `svguard doctor` result, a summary (versions, host or farmhand, wallet type, players online, installed mods, caught errors), `config.json`, `event-feed.json`, `pending-reverts.json` and the 3 most recent logs. You can open it and look before sending it.

## Building from source

You need the .NET 6 SDK, Stardew Valley and SMAPI.

```powershell
dotnet test tests/StardewValleyGuard.Tests
dotnet build src/StardewValleyGuard.Mod -p:GamePath="<Stardew Valley install folder>"
```

The build copies the mod into the game's `Mods` folder. `StardewValleyGuard.Core` is plain C# and needs no game, so the tests run without it.

Code comments, test names and rule IDs (such as `tui-do` and `nang-nha`) are in Vietnamese; class and method names are in English. Translations: the English texts live next to the Vietnamese ones in the code (`Loc.T(vi, en)`) and in `OptionTexts.cs` for the settings rows; adding another language means extending those.

## Inspiration

The idea of comparing what the host can see, scoring suspicion and checking SMAPI mod lists was inspired by [Stardew Anti-Cheat](https://www.nexusmods.com/stardewvalley/mods/51372) by Olwtelet on Nexus. Thank you to the author. The code in this project was written independently and is not based on that mod's code.

## Support

The mod is free and will stay free. If it saved your farm and you'd like to chip in, there's [Ko-fi](https://ko-fi.com/xnhanh). It's optional; bug reports and feedback help just as much.

## License

Copyright (C) 2026 Nhanh. Licensed under the [GPL-3.0](LICENSE), with an additional permission under section 7 of GPL-3.0: you may link this mod with, load it into the same process as, and run it alongside Stardew Valley and SMAPI (closed or differently licensed software) without violating the GPL. All of this project's code remains under GPL-3.0, and the exception grants no extra rights to the game or SMAPI. The English text at the end of [LICENSE](LICENSE) is the authoritative one.

Stardew Valley and SMAPI belong to their respective owners. This project does not redistribute game code or assets.
