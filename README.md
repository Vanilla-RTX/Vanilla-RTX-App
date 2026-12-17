# Vanilla RTX App
Everything you need to play Minecraft with ray tracing at its best and unlock its full potential, in one place.

Install and update the Vanilla RTX resource packs, give ordinary texture packs RTX support with RTX Reactor, tune any ray-traced pack to your taste, install shader mods like Supervanilla RTX and BetterRTX, swap DLSS versions, launch the game with ray tracing already switched on, and much more...  
The Vanilla RTX App ensures ray tracing is accessible and frictionless to new and experienced players.

<!-- Microsoft Store badge -->
<p align="center">
  <a href="https://apps.microsoft.com/detail/9N6PCRZ5V9DJ?referrer=appbadge&mode=direct">
    <img src="https://get.microsoft.com/images/en-us%20dark.svg" width="400"/>
  </a>
</p>

<!-- Cover image -->
<p align="center">
  <img alt="vanilla-rtx-app-cover-render" src=".github/assets/vanilla-rtx-app-cover-render.jpg" />
</p>

<!-- Badges -->
<p align="center">
  <a href="https://discord.gg/A4wv4wwYud">
    <img src="https://img.shields.io/discord/721377277480402985?style=flat-square&logo=discord&logoColor=F4E9D3&label=Discord&color=F4E9D3&cacheSeconds=86400"/>
  </a>
  <a href="https://ko-fi.com/cubeir">
    <img src="https://img.shields.io/badge/-support%20my%20work-F4E9D3?style=flat-square&logo=ko-fi&logoColor=F4E9D3&labelColor=555555"/>
  </a>
  <img src="https://img.shields.io/github/repo-size/vanilla-rtx/Vanilla-RTX-App?style=flat-square&color=F4E9D3&label=Repo%20Size&cacheSeconds=86400"/>
  <img src="https://img.shields.io/github/last-commit/vanilla-rtx/Vanilla-RTX-App?style=flat-square&color=F4E9D3&label=Last%20Commit&cacheSeconds=86400"/>
</p>

## Table of Contents

- [Quick start](#quick-start)
- [Overview](#overview--main-menu-features)
- [Get latest RTX packs](#get-latest-rtx-packs)
- [Select other packs](#select-other-packs)
- [Tuning packs](#tuning-packs)
- [RTX Reactor](#rtx-reactor)
- [Shader mod manager](#shader-mod-manager)
- [DLSS swapper](#dlss-swapper)
- [RTX LUT manager](#rtx-lut-manager)
- [Launch Minecraft RTX](#launch-minecraft-rtx)
- [Opening files with the app](#opening-files-with-the-app)
- [Settings](#settings)
- [Troubleshooting](#troubleshooting)

<!-- Second Cover Image -->
<p align="center">
  <img alt="vanilla-rtx-app-cover" src="https://github.com/user-attachments/assets/64882d50-a751-4e6b-a46d-5becb9fe190a" />
</p>

# Quick start

For anyone who just wants to quickly get ray tracing working:

1. Install the Vanilla RTX App from the [Microsoft Store](https://apps.microsoft.com/detail/9N6PCRZ5V9DJ).
2. Open it and click **Get latest RTX packs**, then **Install** Vanilla RTX (or one of its variants).
3. Once it finishes, click **Launch Minecraft RTX**.
4. In Minecraft, go to **Settings -> Global Resources** and activate the Vanilla RTX pack you installed.
5. Enter a world. That's it.

You now have ray tracing set up properly, with the latest [Vanilla RTX](https://github.com/vanilla-rtx/Vanilla-RTX) for your version of Minecraft and [fixes](https://vanillartx.net/enhancements) for as many of the game's RTX issues as possible.

> *The rest of this page is the full documentation, for when you take things further or whenever you get stuck.*

# Overview & main menu features

Features fall into two groups by what they touch:

- **Your packs and user data** - installing Vanilla RTX, choosing and tuning packs, RTX Reactor, and launching the game. These work on the resource packs in Minecraft's user data folder.
- **Your game installations** - the shader mod manager, the RTX LUT manager and the DLSS swapper. These replace files inside Minecraft itself, and each keeps a backup of your original files so you can always go back.

> The app finds both Minecraft installations and their user data on its own. If it can't, see [Troubleshooting](#troubleshooting), or set them yourself in [Settings](#settings).

<img alt="Vanilla RTX App UI Images" src="https://github.com/user-attachments/assets/fe39284b-4275-4fb6-9339-26dec8057e5b" />

## Title bar

Three buttons sit next to the app's name. Each opens a page:

- **Settings** - everything that configures the app itself. See [Settings](#settings).
- **Help** - this page, readable while using the app.
- **Bugs** - an up-to-date [list of known Minecraft RTX bugs](https://github.com/vanilla-rtx/Minecraft-RTX-Bug-Tracking) and their status on Mojang's tracker.

> Help and Bugs open on top of any feature, and closing them puts you back where you were. Both can be searched (**Ctrl+F**) and are saved for offline reading.

> While a feature is open, a **return button** beside the window controls closes it, as does **Esc**. Some features add their own buttons to the title bar, like the pack list's refresh button.

> Settings is unavailable while a feature is open or the app is busy, since changing where Minecraft is installed mid-task would break that task.

## Preview

The **Preview** toggle points the whole app at Minecraft Preview instead of the regular release - installs, tuning, launching, shader mods, LUTs and DLSS. The two games' files and backups are kept separate. While Preview is on, the lamp in the title bar rests dark, so you can tell at a glance which game the app is pointed at.

## Log area, the lamp and the preview images

- The **log** on the left says what the app is doing, warns you when something needs attention, and shows occasional announcements and tips.
- The **lamp** next to the app's title is a status light: it blinks while something long is running and flashes when things finish. Shift-click it to open [PBR Alchemist](http://vanillartx.net/pbr-alchemist), a PBR texturing studio for editing individual blocks in your installed PBR packs. Ctrl+Alt-click it for a ray-traced [chess](https://vanillartx.net/chess) minigame.
- Hover over almost anything in the main menu and a small piece of pixel art in the bottom-left shows what it does. Sliders, for example, show how they'll change the game's look.
- Info cards throughout the app hold news, warnings and tips. Some can be dismissed for good, some for a while, and important ones stay pinned.

# Get latest RTX packs

Installs, updates and reinstalls the three Vanilla RTX packs and their add-ons, straight from the latest releases of the [Vanilla RTX](https://github.com/vanilla-rtx/Vanilla-RTX) and [Vanilla RTX Extras](https://github.com/Vanilla-RTX/Vanilla-RTX-Extras) repositories.

<img alt="Vanilla RTX App UI Images" src="https://github.com/user-attachments/assets/a5aa871a-468e-4bfc-9c58-d7283e25b58e" />

- **[Vanilla RTX](https://www.curseforge.com/minecraft-bedrock/texture-packs/vanilla-rtx)** - the default ray-traced look, covering everything, uses 16x heightmaps.
- **[Vanilla RTX Normals](https://www.curseforge.com/minecraft-bedrock/texture-packs/truly-vanilla-rtx)** - features handcrafted 16x normal maps instead, which simulate curvature by defining the direction each pixel in the texture is facing.
- **[Vanilla RTX Opus](https://www.curseforge.com/minecraft-bedrock/texture-packs/vanilla-rtx-opus)** - this variant is the two above combined together. You can find details of their differences on their respective CurseForge download pages.

Each pack shows its **Installed** and **Available** version, and one button:

- **Install** - not installed yet.
- **Update** - a newer version is available.
- **Reinstall** - you're up to date. Use it to put a pack back to its original state, for example after tuning.

The button shows the download size whenever pressing it will download.

Below them, **Vanilla RTX Extras** lists every add-on and extension from the Extras repository - Glowing Ores, Clear Water, Clear Glass, Perfect Mirrors, Chemistry RTX, Creative RTX, Everwinter and the rest - with the same versions and button. **Get all** installs everything you don't have and updates everything that's behind. Activate extras **above** one of the three main packs in-game.

The **refresh** button in the title bar checks for new versions right away, instead of waiting for the app to notice.

> - An update replaces your installed copy and clears any older ones.
> - Downloads are kept, so reinstalling is instant until a newer version comes out. The **Get latest RTX packs** icon in the main menu shows a sync symbol when a click can install from what's already downloaded, and a cloud when it will download.
> - The cards at the bottom link to each family of extras' download pages.
> - An install keeps running if you close this page, unlike most features.

# Select other packs

Your full list of installed resource packs, where you pick packs for tuning, exporting, deleting or RTX Reactor, and import new ones.

Each pack shows its icon, name, description, version, and tags:

| Tag | Meaning |
|---|---|
| Ray Traced | An RTX pack. The Tuner can tune it. |
| Vibrant Visuals | Declares Vibrant Visuals support. The Tuner can tune it too, but results may vary. |
| Incompatible with Tuner | Neither of the above. The Tuner skips it, but you can still export, delete, or run it through RTX Reactor. |
| RTX Reactor Candidate | Looks like a good fit for [RTX Reactor](#rtx-reactor) to add RTX support to! |
| Chemistry | Uses Education Edition chemistry content. Doesn't change how the app treats the pack. |
| Unknown Capability | Declares a feature the app doesn't recognize. Doesn't change how the app treats the pack. |

- Click packs to select them, then **Confirm selection** to return with them selected.
- The **select** menu selects all packs with a given tag, selects everything, or clears the selection.
- **Import texture packs**: click to browse, or drag files onto the page. It accepts `.mcpack`, `.zip`, `.mcaddon` and folders of packs. If a pack is already installed, you're asked whether to replace it.
  - **Behavior packs**, from an add-on for instance, can be imported into the game's behavior packs folder, so a whole add-on installs in one go. They don't appear in this list.
  - Anything that isn't a resource or behavior pack asks whether to import it anyway.
- The **refresh** button in the title bar rescans your packs and shows how much disk space each one takes.

> If the app can't find your user data, this button becomes a highlighted **Locate user data** button until you point it to the right folder. See [Troubleshooting](#troubleshooting).

# Tuning packs

The Tuner adjusts the look of Vanilla RTX, or any other ray-traced or Vibrant Visuals resource pack, to your preferences. Every option is built to keep a texture's original composition intact, so it nudges a pack in your direction rather than wrecking its look or inventing new materials.

**Tuning changes a pack's files permanently, and each pass stacks on the one before.** For Vanilla RTX, going back is one click: Reinstall it from [Get latest RTX packs](#get-latest-rtx-packs). For anything else, export it first so you have a copy to re-import.

<img alt="Vanilla RTX UI Screenshots" src="https://github.com/user-attachments/assets/3daab14b-12f5-4a14-8a5a-34c8dc8d2aad" />

## Choosing what to tune

- **Vanilla RTX, Vanilla RTX Normals, Vanilla RTX Opus** - a checkbox for each in the main menu. A checkbox you can't tick means that pack isn't installed; install it from Get latest RTX packs.
- **Select other packs** - opens your full pack list to pick any other pack. See [Select other packs](#select-other-packs). Packs tagged `Incompatible with Tuner` can't be tuned.

## The options

| Option | Range | What it does |
|---|---|---|
| Fog density multiplier | 0 to 10 | Scales all air fog: `0.5` halves it, `3` triples it, `0` effectively removes it. Fog that is already at zero gets a small value derived from the multiplier instead (e.g. `5` becomes `0.5`), and anything past maximum density scatters more light through the air. Underwater fog changes much more gently, so underwater visibility and colors stay as the artist intended. |
| Emissive strength multiplier | 0.2 to 16 | Makes glowing blocks brighter or dimmer while keeping their relative brightness and look intact, even at extreme values. |
| Increase ambient lighting | on/off | Adds a small, even glow to every surface, like ambient light. Its strength follows the emissive multiplier. Too much gives a night-vision look. [1] |
| Surface 3D effect intensity | 0 to 900% | How strong normal maps (including POM) and heightmaps are. `0%` flattens surfaces, values above `100%` deepen them, while keeping each texture's own composition intact. |
| Material grain offset | 0 to 64 | Adds a fine layer of noise to materials, up to the given amount. Emissive parts are touched less, and the pattern stays the same across animation frames and block variants, so a lit and unlit redstone lamp still match. It resembles the grain in Vibrant Visuals' own textures. |
| Roughness control | -16 to 48 | Positive values make surfaces rougher, glossy ones most, and slightly lower metalness to match. Negative values do the opposite: surfaces get glossier, rough ones most, with metalness raised to match. Doesn't invent materials. |
| Lazify surface normals | 0 to 255 | Blends the pack's normal maps and heightmaps toward a version derived from its color textures, making them less refined. `0` changes nothing, `255` is fully "lazy", and the overall strength is kept. A small value like `1-10` adds subtle organic detail. Only works when the normal map matches the color texture's resolution, so it has no effect on Vanilla RTX Opus. |

> **[1] Increase ambient lighting marks a pack.** On every later pass, the emissive multiplier only scales the ambient light, not the pack's regular glow, so repeated passes can't compound into a blown-out pack. Use it sparingly, ideally as your last step. A warning icon next to the toggle reminds you of this.

> If you use Vanilla RTX with BetterRTX installed, fog looks quite different than in unmodded RTX. A fog multiplier of `0.5-0.7` compensates.

![fog-panel](https://github.com/user-attachments/assets/a013dc6a-bd46-41f1-b980-0620f0514588)

![street-default-vanilla-rtx](https://github.com/user-attachments/assets/19e802e9-42c6-4e70-a931-6474f5e10716)
![street-3x-emissivity-tuned-vanilla-rtx](https://github.com/user-attachments/assets/90e7d2a4-afdc-4250-9ecf-d5cc15fd9dc7)

![ambient-lighting](https://github.com/user-attachments/assets/e44fe5f8-06d0-4d43-978c-fc954f5d83e8)

## The action buttons

- **Tune selection** - applies the options above to every selected pack. While it runs it becomes **Abort tuning operation**: textures already finished keep their changes, and aborting right after an accidental click usually means nothing was changed. Close Minecraft while tuning, or reload your world afterwards.
- **Export** - saves each selected pack as a `.mcpack` file. Good for backups before tuning, or for sharing your tuned pack.
- **Delete** (the bin icon) - permanently deletes the selected packs.
- **Clear selection** - unticks every selected pack.
- **Reset** - puts every tuning option back to its default. It doesn't undo tuning already done to a pack.

These tools are powerful on the right pack: Vanilla RTX, for instance, can be tuned to closely match the style of most other vanilla-style PBR packs, or even Mojang's own Vibrant Visuals.

# RTX Reactor

RTX Reactor gives ordinary texture packs RTX support. It takes a pack's regular textures and generates a full set of materials for it - how metallic, emissive, rough, etc. each surface is, plus normal maps or heightmaps for added depth - along with adjustments for water and translucent textures, optional atmospheric fog, and everything else a pack needs to work well with ray tracing.  
Results may vary, but after over 3 years of development, the algorithms responsible for this take it much further than you'd expect, and you'll likely enjoy it!

**Your installed pack is never touched.** RTX Reactor works on a copy and installs the result as a new pack beside it, with a new icon and an **- RTX** suffix. If anything goes wrong or you abort, the unfinished copy is cleaned up.

<p align="center">
  <img alt="RTX Reactor UI Image" src="https://github.com/user-attachments/assets/8f8c2ea2-d2a5-4ef5-9746-a6be78ea461b" />
</p>

### Getting started

1. Select one or more packs from the [Select other packs](#select-other-packs) menu. Packs tagged **RTX Reactor Candidate** likely work best.
2. Click **RTX Reactor**.
3. The first time, and after app updates that change it, you're asked to accept RTX Reactor's license (see below).
4. Choose your options and press the giant reactor button to generate.

When it's done, activate the new pack in-game in place of the original.

### The queue

The packs you selected wait in a queue at the top and move across as they're worked on. Click a waiting pack to take it out of the queue. If a pack isn't a candidate, or already declares its own RTX or Vibrant Visuals support, you're asked about it first:

- **Not a candidate** - it may have too few block textures to work with. You can **Generate anyway**; there's nothing to lose, but the result may not be worthwhile.
- **Already declares RTX or Vibrant Visuals** - RTX Reactor can **remove and regenerate** all of its PBR textures. Worth it for packs that claim RTX or VV support but ship little or none of it.

### Options

- **Secondary PBR texture** - how surface depth is generated:
  - **Automatic** (default) - heightmaps for low-resolution packs (below 32x), normal maps for everything else.
  - **Normal map** - works at any resolution.
  - **Heightmap** - best for low-resolution packs. Packs above 64x get normal maps anyway, because the game's heightmap effect becomes too thin to see.
  - **None (flat)** - no depth, only the metalness, emissive, roughness and subsurface scattering materials.
- **Add per-biome RTX atmospheric configs** (on by default) - adds Vanilla RTX's per-biome fog. Recommended for most packs: without it there's likely no fog, light shafts, or per-biome variation like different water colors. It may replace a pack's own biome fog settings.
- **Uninstall the original pack** (off by default) - deletes each original pack once its RTX version is finished. Nothing is deleted if generation fails or is stopped.

### The license

RTX Reactor used to be an independent premium project, but it is now free to use. Its output is covered by its own license: **you can use it yourself and share it for free, but you can't sell it** or put it behind any paywall (e.g. Marketplace, ad-gated downloads, paid communities). For commercial use, contact Cubeir first. You must accept the license before using RTX Reactor, and it's always in the [repository](https://github.com/vanilla-rtx/Vanilla-RTX-App/blob/main/src/Modules/Alchitex/ALCHITEX_LICENSE.txt) to read.

# Shader mod manager

Installs shader mods - replacements for Minecraft RTX's own shaders that change how ray tracing looks. It offers two: **Supervanilla RTX**, and presets of [BetterRTX](https://bedrock.graphics), an unofficial third-party mod. The first time you open it you'll see a notice about where these files come from; accept it to continue.

<img alt="Vanilla RTX App UI Images" src="https://github.com/user-attachments/assets/022acfe7-6b5e-4135-a11d-acfaea4d9f11" />

The list has three sections:

- **Default** - **Default RTX**, a backup of your game's own shader files. Click it to roll back to the unmodded look at any time.
- **Supervanilla RTX** - **Get latest Supervanilla RTX** downloads the newest build for the game you're targeting (Release or Preview), ready to install. When a newer build comes out, the button comes back offering it. Builds you import are listed here too. Only builds for the targeted game are shown.
- **BetterRTX** - an up-to-date list of presets from the BetterRTX website, followed by any you imported. Click a preset to download it, then click again to install it.

The installed preset is highlighted. Along the bottom:

- **Import manually (.rtpack)** - import `.rtpack` files by browsing, dragging them onto the button, or opening them from File Explorer. A preset named Supervanilla RTX (or SVRTX) goes under Supervanilla RTX, anything else under BetterRTX. Imported presets and Supervanilla RTX builds can be deleted with the bin icon beside them.
- **Download Supervanilla RTX manually** - opens the Supervanilla RTX downloads page in the app. Download a build and click **Done** to import it. Rarely needed: Get latest already fetches the newest build.
- **Customize a BetterRTX preset** - opens the BetterRTX preset creator in the app. Export your preset as `.rtpack`, click **Done**, and it's imported.
- **Refresh** (title bar) - clears downloaded and imported presets and fetches both lists again. Default RTX is never cleared.

The app makes sure you don't install stale files:

- **When Minecraft updates**, Default RTX is re-taken from the new game, and that game's Supervanilla RTX builds are cleared so you fetch ones made for it.
- **A Release update** also clears BetterRTX presets. Download them again once BetterRTX has caught up.
- **When BetterRTX's presets change**, the downloaded ones are cleared. Use Refresh if the app hasn't noticed yet.

On **Minecraft Preview**, use Get latest Supervanilla RTX (Preview), a build made for Preview. BetterRTX works there too but isn't recommended: its presets are built for the regular release, and Preview can refuse to start with them. If that happens, roll back to **Default RTX (Preview)**.

### Presets made for an older game version

Minecraft updates often change how shader files are packaged, and a preset packaged for the old game then crashes Minecraft as soon as ray tracing turns on. So before installing, the app checks the preset against your game, and when only the packaging is out of date it **upgrades** it: your game's own shader files with the preset's shaders moved in. The preset itself is never changed, and the installed row says *Auto-upgraded for Minecraft ...*. Presets built for your exact game version install straight away.

The first check needs a one-time download of about 25 MB: Python and [lazurite](https://github.com/veka0/lazurite), the tool that reads Minecraft's shader files. The app keeps it up to date.

It's a safety net, not a guarantee:

- If the update changed **what the shaders receive** from the game, repackaging can't fix that. You're told the preset needs an update from its author, and it isn't installed unless you choose **Install anyway**.
- If the preset **can't be checked** - a brand-new game format, or you're offline the first time - you can install it as shipped.
- If an upgraded preset misbehaves, roll back to Default RTX.

# DLSS swapper

Keeps your collection of DLSS versions and swaps the one Minecraft uses.

- The version your game has now is added to the collection automatically, so you can always go back to it. It's highlighted in the list.
- Click any version to swap to it.
- **More versions from NVIDIA** - every DLSS version on NVIDIA's own update server that you don't have yet. Click one to download it; it's checked against NVIDIA's signature first.
- **Add DLSS files** - add `nvngx_dlss.dll` files, or `.zip` archives of them, by browsing or dragging onto the page. Versions older than 2.0 aren't supported.
- **Download more DLSS files** - for versions NVIDIA no longer offers, opens a DLSS download page in the app (TechPowerUp by default, changeable in [Settings](#settings)). Download what you want and click **Done** to import it.
- Versions you don't need can be deleted, except the one in use.

# RTX LUT manager

A simpler, more reliable way to change how RTX looks, and one that keeps working across game updates and on Preview. It replaces RTX's color look-up tables and a few related files (the sky, water ripples, and light patterns under water).

Pick a preset from the dropdown to see a preview, then click **Install**.

- **Default** - a backup of your game's own files. Always there to roll back to.
- **Default (MCPE-138222 Fix)** - same as the default look, with a corrected sky texture (Fixes [MCPE-138222](https://bugs.mojang.com/browse/MCPE/issues/MCPE-138222))
- **Gamescom 2019 Demo V2** - looks closer to Minecraft RTX's early public demos; an alternative default.
- **Gaming** - its own sky, water, underwater light and color grading.
- **Inverted Day-Night Cycle** - day becomes night, and night becomes day.
- **Matrix Fever** - based on [Matrix Fever](https://www.curseforge.com/minecraft-bedrock/texture-packs/matrix).
- **Night Night** - extremely dark nights, great for a horror feel.
- **RTX Beta 1.15 Era** - from the 1.15 RTX betas, an alternative to the default LUT.
- **Whimsical Bright** - the opposite of Night Night: colorful and bright.

Have an idea for a new preset? Suggest it!

# Launch Minecraft RTX

Starts Minecraft with ray tracing already switched on. Before launching, it writes a few game settings into every player profile's `options.txt`:

- `graphics_mode: 3` - ray tracing on.
- `graphics_mode_switch: 1` - lets you switch graphics modes in-game.
- `gfx_vsync: 0` - VSync off, which fixes a large ray tracing performance drop.

This works around several long-standing game bugs that make turning on ray tracing difficult, including:
- [MCPE-191513](https://bugs.mojang.com/browse/MCPE/issues/MCPE-191513) - ray tracing can't be enabled from the main menu.
- [MCPE-152158](https://bugs.mojang.com/browse/MCPE/issues/MCPE-152158) - PBR textures not loading after enabling ray tracing in a fresh launch.
- [MCPE-121850](https://bugs.mojang.com/browse/MCPE/issues/MCPE-121850) - performance starvation with VSync on.

Which settings it writes is up to you: see **Launch options** in [Settings](#settings). The file as it was before is kept beside it as `options.txt.backup`.

# Opening files with the app

The app opens two kinds of file straight from File Explorer (right-click -> **Import into Vanilla RTX App** or **Open with**, or set it as the default):

- **`.mcpack`** - installed into Minecraft as a resource pack, so it also appears in [Select other packs](#select-other-packs).
- **`.rtpack`** - imported into the [Shader mod manager](#shader-mod-manager), under Supervanilla RTX or BetterRTX, ready to install.

If the app isn't running, it starts. Some imports ask for your confirmation.

## Links and the command alias

Type **`vanillartx`** into Win+R or a terminal to start the app.

**`vanillartx://` links** open the app (or bring it forward) and can go straight to a screen:

| Link | Opens |
|---|---|
| `vanillartx://packupdater` | Get latest RTX packs |
| `vanillartx://packbrowser` | Select other packs |
| `vanillartx://rtxreactor` | RTX Reactor |
| `vanillartx://shadermods` | Shader mod manager (`vanillartx://betterrtx` still works too) |
| `vanillartx://dlss` | DLSS swapper |
| `vanillartx://lut` | RTX LUT manager |
| `vanillartx://settings` | Settings |
| `vanillartx://help` | This page - add a section to jump to it, e.g. `vanillartx://help/rtx-reactor` |
| `vanillartx://bugs` | The Minecraft RTX bug list |

Names aren't case-sensitive. A link only ever opens a screen - it can't install, tune or delete anything - and only when clicking that button yourself would work.

Two links launch the game without opening the app, handy as desktop shortcuts:

| Link | Does |
|---|---|
| `vanillartx://launchminecraftrtx` | Launches Minecraft with your launch options, like [Launch Minecraft RTX](#launch-minecraft-rtx). |
| `vanillartx://launchminecraftrtxpreview` | The same, for Minecraft Preview. |

If something goes wrong - the game's user data can't be found, say - the app opens to tell you why.

# Settings

Opened with the gear in the title bar. Changes are saved automatically, and hovering a setting explains what it does.

#### Appearance

- **App theme** - Light, Dark, or Auto to follow Windows.
- **Disable UI Visual Effects** - turns off the app's animations and effects: fades, the lamp, the log's typing effect, the pixel art, RTX Reactor's effects. Recommended if flashing bothers you; it also makes the app start faster.

#### Game installations and Game user data

Where Minecraft and Minecraft Preview are installed, and where each keeps your worlds, settings and packs. The app finds all four on its own; set one here if it's missing or wrong. Click a path to open it in File Explorer, or **Select** / **Change** to pick another. A folder that isn't the right one is rejected, with the reason shown under it.

#### Launch options

The `options.txt` settings written before [Launch Minecraft RTX](#launch-minecraft-rtx) starts the game. Edit a value, **Add option** for any other setting, or remove a row to leave that setting as the game has it. **Defaults** puts the original three back. **Try to close the game if already open** closes the game first, for when it keeps running after you close it and won't launch again.
> For example, add `raytracing_viewdistance` to go past the 24 chunk ray tracing view distance cap. Minecraft sometimes reverts its settings, so launching through the app makes sure yours are applied every time.

**Activate packs on launch** (off by default) activates a list of packs in every account each time the game is launched. It starts with the three Vanilla RTX packs. **Add pack** adds any installed pack at the top, and dragging rows (or the arrows) sets the order - the top pack takes priority. Only the highest Vanilla RTX pack you have installed is activated, since they don't stack, so you can keep all three listed. Faded rows won't be activated, and say why. For a pack with subpacks you can pick which one activates; add-ons like Glowing Ores can **Match base pack** to follow the Vanilla RTX pack being activated. Packs you activated yourself stay active, beneath the list - or above it, with **Place above already-activated packs** turned off.

#### Maintenance

- **Copy debug logs** - copies a diagnostic report to paste into a bug report.
- **Wipe all app data** - deletes everything the app has stored and restarts it as if freshly installed. It first restores your game's original shader and LUT files, which may show several admin prompts. **Approve every one**, or the app's backups of those files are lost and fixing that means reinstalling Minecraft.

#### Advanced

**Show advanced settings** takes three clicks, on purpose: nothing in here is needed to use the app.

- **Content sources** - the addresses behind Help, Bugs, the DLSS download page and the BetterRTX preset creator. Change one and that feature uses yours instead; emptying a box goes back to the built-in one. Help and Bugs need `.md` files.
- **Internal values** - numbers the app normally decides for itself, mostly RTX Reactor's generation dials, plus a few timeouts. They can make generated packs worse, so change one at a time and compare. The arrow beside a value, or **Put every internal value back**, restores the built-in ones.

At the very bottom are links to **[this repo](https://github.com/vanilla-rtx/Vanilla-RTX-App/)**, **[Discord](https://discord.gg/A4wv4wwYud)**, **Ko-fi** and the **[official website](https://vanillartx.net)**, and the list of Vanilla RTX Insiders - the supporters who make this project possible. **[Please consider joining them!](https://ko-fi.com/cubeir)**

# Troubleshooting

### Minecraft or its user data isn't found

For almost everyone the app finds both on its own. If it doesn't, it guides you when you use a feature that needs them:

**The game:** the app searches for Minecraft across every drive. If it still can't find it, it asks you to pick the folder containing `Minecraft.Windows.exe`, or the folder above it. You can also set it in Settings, under **Game installations**. The shader mod manager, LUT manager and DLSS swapper need this.

**User data:** this folder only exists once you've played the game at least once. If it can't be found, the **Select other packs** button turns into a highlighted **Locate user data** button. Click it and pick the `Minecraft Bedrock` folder (or `Minecraft Bedrock Preview`), the one with a `Users` folder inside, usually under `%appdata%`. If it isn't there, an unofficial launcher may keep it elsewhere. You can also set it in Settings, under **Game user data**. Pack selection, tuning, installing, importing, exporting, RTX Reactor and launching all need this.

### The game doesn't start after Launch Minecraft RTX

Your computer may be missing the link Minecraft uses to be launched. Start the game yourself - the settings were most likely already written, which is the part that matters.

### Minecraft crashes after installing a shader preset

Roll back to **Default RTX** in the Shader mod manager. Shader mods sometimes take a while to catch up with Minecraft updates - the app [upgrades presets made for an older game](#presets-made-for-an-older-game-version) where it safely can, but not every update can be bridged that way. Meanwhile, the [RTX LUT manager](#rtx-lut-manager) changes the look of Minecraft RTX reliably without depending on updates. Keep an eye on the in-app announcements, where I usually say whether the current version of BetterRTX supports the latest game version.

### Known limitations

- The app doesn't ship any font files. If you see boxes instead of icons, your Windows is missing the Segoe Fluent Icons font. Install it from Microsoft: [Segoe Fluent Icons](https://aka.ms/SegoeFluentIcons) (or [Segoe MDL2](http://aka.ms/SegoeMDL2) on Windows 10).
- Only English is supported, and other system languages haven't been tested.
- Windows accessibility settings aren't fully accounted for in the app's appearance, including high contrast themes.

### Getting help, reporting bugs, suggestions

Open an issue [on GitHub](https://github.com/vanilla-rtx/Vanilla-RTX-App/issues), post in the forum channel of the [Vanilla RTX Discord](https://discord.gg/A4wv4wwYud), or mention @cubeir on the [Minecraft RTX Community Discord](https://discord.gg/eKVKD3c). Anything works!

When reporting a bug, reproduce it first, then use **Settings -> Copy debug logs** and paste the result into your report. It helps a lot.

# Disclaimer

Vanilla RTX App (formerly Vanilla RTX Tuner) is not associated or affiliated with Mojang Studios or NVIDIA.
