# Kerb.Igni

A planet mod for Kerbal Space Program 1.12.5: a small scorching world between Kerbol and Moho. One side is lava seas around
a giant volcano, the other is cold black rock, and between them lies a narrow twilight belt where you can live.

**English** | [Русский](README.ru.md). All in-game texts are in 10 languages: English, Russian, Polish, German, French,
Spanish, Italian, Portuguese, Japanese and Chinese.

**[The mod page](https://sergiuszpi.github.io/KerbIgni/)**: pictures from the game and what to expect there.

## The planet

| Parameter | Value |
|---|---|
| Orbit | between Kerbol and Moho, half of Moho's distance; eccentricity 0.09, inclination 10° |
| Year | about 36 Kerbin days |
| Radius | 180 km |
| Surface gravity | 0.275 g, about the same as Moho |
| Rotation | always turns the same face to Kerbol, rocking slightly |
| Atmosphere | sulfuric, 20 km high, 0.25 kPa at the surface; no oxygen, and too thin for helicopters |
| Biomes | 10, from the volcano crater to the frozen lava of the night side |

## What is there

- **Lava.** Seas of flowing crust that glow in the dark and are visible from orbit. A part that touches lava is destroyed,
  with splashes and fire.
- **Volcanism.** A volcano with a lava lake in its crater, lava fountains, bubbling shores, sulfur vents with steam and
  hissing.
- **Eruption season.** Once a year, when Igni is closest to Kerbol, the tides squeeze it harder, and for three Kerbin days a
  plume of gas and ash 40 km high stands over the giant volcano. The ground shakes, red-hot boulders fall from the sky, and
  fresh ash can be studied only then. The mod's window tells you in advance when it starts.
- **The black wall.** Sometimes the plume collapses, and a cloud of scorching gas rolls down the slopes. You cannot drive
  away from it, only take off. Beyond 100 km from the volcano it is safe.
- **The wandering sun.** The planet rocks, so for half a year Kerbol stands over one half of the twilight belt and for half a
  year over the other. The window shows when it will rise over your base.
- **Rocks and crystals.** Boulders, slabs, sulfur crystals and tall spires around your craft. The large ones are solid.
- **Heat.** A kerbal outside on the day side overheats: about 4 minutes with Kerbol overhead, 15 minutes when it is low.
  A cabin cools them down.
- **Science.** Reports and samples from 10 biomes. With the Breaking Ground expansion, a rover arm can study eight kinds of
  objects, from a boulder to the lava itself. Fresh lava bombs, fresh ash and a crew report on the eruption are available
  only during the eruption season.
- **Its own window.** The planet's history, an eruption forecast, survival tips and sliders for its look: atmosphere glow, ground color, eruptions,
  crystals and fountains. The sliders appear when debugging is on: the gear in the window title, "Debugging". The
  "General" tab there sets where the window appears.

## Getting there

Igni is harder to reach than Moho. In the best launch window of the year:

| Leg | Delta-v, m/s |
|---|---|
| Low Kerbin orbit to low Igni orbit | about 8,500 |
| Landing and ascent | about 1,600 |
| Whole trip there and back, with a landing | about 15,300 |

A flyby of Eve saves about 1,200 m/s on the way out. Igni is rich in ore, 5-20 %, and up to 30 % in the Ore
Craters and the Great Rift, so you can refuel on the spot. The safest
place to land is the twilight belt.

**Recommended: [Kerb.Navigator](https://github.com/SergiuszPi/KerbNavigator)**, a mod by the same author. It calculates the
route and the launch window. Kerb.Igni works without it.

## Requirements

Kerbal Space Program 1.12.5 on Windows. The lava shaders are built for Windows only.

| Mod | Needed? | What for |
|---|---|---|
| [Kopernicus](https://github.com/Kopernicus/Kopernicus) | required | adds the planet to the game; install it with everything it requires itself |
| [ModuleManager](https://github.com/sarbian/ModuleManager) | required | applies the planet's configs |
| [HarmonyKSP](https://github.com/KSPModdingLibs/HarmonyKSP) | required | lava splashes instead of water |
| [Deferred](https://github.com/LGhassen/Deferred) | required | sharp ground color up close and the ash after the black wall; install it with Shabby, which it requires |
| [Scatterer](https://github.com/LGhassen/Scatterer) | required | yellow haze and atmosphere glow; it also needs planet configs: StockScattererConfigs or a visual pack that has them |
| Breaking Ground (official expansion) | optional | studying objects with a rover arm |

## Installation

Get the mod only from this repository's [Releases](https://github.com/SergiuszPi/KerbIgni/releases) or from CKAN: a copy from
anywhere else may contain code the author never saw.

**First, back up your `saves` folder.** A new planet shifts the internal numbers of planet pack bodies, so accepted contracts
for those bodies may point to the wrong one. Vessels and the stock bodies are not affected.

On the first launch the mod also copies the saves of your five latest games to `before_KerbIgni.sfs` in each game folder.
To go back to such a copy, delete `GameData/KerbIgni` first, then load it. A copy of the whole folder is still safer.

**With CKAN.** Find Kerb.Igni and install it: CKAN installs the required mods itself and offers Kerb.Navigator.

**By hand.**

1. Install the required mods from the table above.
2. Download `KerbIgni-<version>.zip` from Releases. The release description has the archive's SHA-256 to check your download.
3. Unpack the `GameData` folder from the archive into the game folder. You should get `GameData/KerbIgni`.

When updating, delete the old `GameData/KerbIgni` folder first. Save your own files from `PluginData` beforehand and put
them back afterwards: the `_tuned.txt` files (slider settings and the switches on the forecast tab), `settings.txt` (where
the window appears) and `feedback.txt` (without it the mod forgets your answer to the rating question).

Before removing the mod, bring your vessels home from Igni: without the planet the game has nowhere to put them.

Planet settings you save with the sliders are stored in `GameData/KerbIgni/PluginData`, in files ending with `_tuned.txt`.
Delete them to return to the original look. `feedback.txt` there only remembers how many times the game was started,
whether you have flown to Igni and what you answered to the rating question.

## Feedback

"Report a problem" and "Rate the mod", at the bottom of the help page ("?" in the mod window), open a page inside that
window. **The mod goes online only when you press "Send" there**, over HTTPS, to the author's Google Form:

- a problem report: your description, the mod and game versions, the game language and, if the box is ticked, the lines of
  this mod and the exceptions (those of other mods too) from the end of `KSP.log`, with the Windows user name removed from
  paths. The author also gets it by e-mail;
- a review: your star rating and text, the mod version and the game language. The author gets it by e-mail too.

As with any website, Google sees your IP address; the form does not show it to the author. The mod collects no statistics.
The Kerb.Navigator and "Buy the author a coffee" buttons only open a page in your browser. "Rate the mod" on the
mod page opens a Google review form in the page language in your browser, with the mod version filled in.

Problem reports are kept for a year at most, then deleted, e-mail copies included. To have yours deleted earlier, open an
issue on GitHub with the date and time you sent it; do not repeat the text there.

## Building from source

You need the .NET SDK and an installed KSP 1.12.5 with HarmonyKSP. The plugin is C# 7.3, net472.

```bash
# path to the game: the KSPRoot property (plugin/Directory.Build.props) or a KSP.local.props file
dotnet build plugin/src/KerbIgni.Plugin -c Release   # the plugin: bin/Release/net472/KerbIgni.dll
dotnet run --project tools/Checks                    # file checks, without the game
```

Copy `mod/KerbIgni` into `GameData`, and `KerbIgni.dll` into `GameData/KerbIgni/Plugins`.

The planet's maps are drawn by `tools/MapGen` from numbers, not by hand. The specification is in `DEVELOPMENT.md` and the
project rules are in `AGENTS.md` (both in Russian).

## Support

Report bugs with "Report a problem" at the bottom of the help page ("?") in the mod window, or report bugs and ideas in
[Issues](https://github.com/SergiuszPi/KerbIgni/issues): attach the `[KerbIgni]` lines from `KSP.log` in the game folder and a
list of your mods. Security holes: see [SECURITY.md](SECURITY.md).

The mod is free. If you enjoy it, you can say thanks to the author: [Buy Me a Coffee](https://buymeacoffee.com/sergiuszpi).

## License

[GNU GPL v3.0](LICENSE). Kerbal Space Program is a trademark of its owner; Kerb.Igni is an unofficial fan mod and is not
affiliated with Squad, Intercept Games or Take-Two.
