# DIYChef FastInit

On-demand loading, caching, and chef-selection optimization for [Overcooked2-DIYChef](https://github.com/gua248/Overcooked2-DIYChef) in *Overcooked! 2*.

[中文说明](README_CN.md) · [Release Notes](docs/releases/) · [Authoring Guide](docs/authoring.md) · [Developer Docs](docs/development.md)

## Requirements

- *Overcooked! 2* (Windows Steam x86) with **BepInEx 5 x86**
- Optional integrations supported automatically when installed: **ModelTest** (any plugin whose ID contains `modeltest`, case-insensitive — particle effects are reapplied after chef replacement without modifying the ModelTest DLL)

Existing `Resources`, `prefer.txt`, and BepInEx configuration (`dev.gua.overcooked.diychef.cfg`) remain fully compatible.

## Features

- **On-demand loading & memory budget**: Registers `INFO`, `BODY`, selection order, hats, and resource paths after loading a save, and loads OBJ geometry and textures only when a chef or hat is actually used. Active, pending, and referenced resources stay pinned while idle entries are reclaimed automatically under built-in memory and resident-chef budgets.
- **Appearance cache** under BepInEx/cache/DIYChefFastInit stores separate chef and hat packages. On first use, local textures appear at their original resolution while conversion runs. The model switches textures in place when ready. Packages use WebP Q95 at up to 2048 pixels on the longest edge. Smaller textures retain their size. Rendering uses DXT1 or DXT5 where supported, with a same-size RGBA32 fallback. Meshes use adaptive 16-bit quantization with a floating-point fallback. Source files stay unchanged.
- **Parallel chef selection grid & live previews**: Built on a `1920×1080` floating procedural rounded-vector board over a semi-transparent dark backdrop with a top-left Back button and tilted chef-hat banner, supporting 1–4 local players side by side (1P uses a split card wall + right elevated detail card configurable between Comfortable 9×6 and Compact 10×7; 2 / 3 / 4 players show equal-width elevated player cards with 4-row scrolling grids of 6 / 4 / 3 columns at a uniform `124×124` cell size across 1–4 players), backed by crisp 256×256 static thumbnails and a 512×512 live animated transparent preview per player (fixed body heading −21.64°, horizontal head aligned to body), player-colored scarf headers/highlights, and independent confirmation. Unselected thumbnails stay at full brightness, and locked official chefs remain visible in place with a teal lock overlay as unselectable `LOCKED` slots without loading portraits.
- **Per-player hats & multiplayer synchronization**: Each local player can choose a different hat on the same chef via their chop/interact key or panel controls; choices persist in `[PlayerHats]` without modifying `prefer.txt`. In multiplayer (with compatible protocol and resource formats), peers sync both slot overrides and `prefer.txt` resolutions for their active chef and online fallback official chef.
- **Custom default chefs & `prefer.txt` hot reload**: Allows placing a custom DIY chef first in `prefer.txt` as the automatic default while choosing the online fallback official chef separately. `prefer.txt` is checked every 5 seconds to refresh grid order and affected thumbnails automatically.
- **Arcade lobby & world map chef switching**: Opens the same grid from each local player's name menu (**CHANGE CHEF**) in the arcade lobby (standalone implementation with zero HostUtilities dependency) and from the game's pause-menu **CHANGE CHEF** button on the world map.
- **ModelTest particle compatibility**: Automatically reapplies ModelTest particle effects after chef swaps and isolates per-renderer materials so shared prefab particle materials are never destroyed.
- **12-language UI**: Warning dialogs, the chef selection grid, and the arcade lobby button follow the game's active language across all 12 supported *Overcooked! 2* languages.

## Installation, Upgrade & Rollback

### Install

1. Install **BepInEx 5 x86** for Windows Steam x86 *Overcooked! 2*: download the x86 release from [GitHub](https://github.com/BepInEx/BepInEx/releases) or [Baidu Netdisk](https://pan.baidu.com/s/1G81rpJNwVsJplJi6fD2jPA?pwd=lobe), extract it, and copy the three items below into the game root directory.

   ![](assets/bepinex.png)
   [View full image](assets/bepinex.png)

2. Download `DIYChefFastInit.dll` from [Releases](../../releases), create `BepInEx/plugins/OC2DIYChef/` in the game directory, and copy `DIYChefFastInit.dll` into it.

### Upgrade

1. Close *Overcooked! 2*.
2. Back up any existing `OC2DIYChef.dll` or `DIYChefFastInit.dll` **outside** `BepInEx/plugins/` (never leave two copies with the same plugin GUID inside `BepInEx/plugins/`).
3. Copy the new `DIYChefFastInit.dll` into `BepInEx/plugins/OC2DIYChef/`, keeping your existing `Resources/`, `prefer.txt`, and `official-all.txt` alongside it.

### Rollback & cache cleanup

Close the game and restore your backed-up DLL (or remove `DIYChefFastInit.dll`). Disk caches live in `BepInEx/cache/DIYChefFastInit/`; you may safely delete that folder while the game is closed to clear stale entries and rebuild caches on next use. Always keep your original chef files in `Resources/`.

## Usage

### Hiding, sorting & choosing default chefs (`prefer.txt`)

- Copy `OC2DIYChef/official-all.txt` to `OC2DIYChef/prefer.txt` (`prefer.txt.txt` is also accepted) and edit it to keep only the chefs you want, in the order you prefer. Lines starting with `#` or `//` are ignored.

  ![](assets/chef_name.png)
  [View full image](assets/chef_name.png)

  *Official chef name chart compiled by 糯米糍.*

- **Default chef vs. online fallback**:
  - The **first valid, available chef** in `prefer.txt` is your **default chef** (it may be a DIY chef) and is selected automatically when entering the game or adding a local player.
  - The **online fallback official chef** (shown to remote players who do not have your DIY chef installed) is the **first unlocked official chef** in `prefer.txt`. If the list contains no unlocked official chef, the mod shows **Invalid default chef** and uses `Chef_Snowman` as the online fallback without inserting it into a valid DIY-only selection list.
- **Locked chefs**: This mod does not unlock DLC or campaign chefs. Locked official chefs listed in `prefer.txt` keep their grid positions as `LOCKED` slots (unselectable, no portrait loaded). Other players' chefs still render normally even if you hid them.
- **Live refresh**: `prefer.txt` is polled every 5 seconds; editing the order or default hats updates the grid and regenerates only affected thumbnails.

### Adding DIY chefs & hats

- **DIY chefs**: Copy the chef resource folder into `OC2DIYChef/Resources/` and add its folder name to `prefer.txt`. DIY chefs not listed in `prefer.txt` are not loaded. Some AYCE chef packs are available on [Baidu Netdisk](https://pan.baidu.com/s/1EWneQ8k8-P0v49UKs5UpRg?pwd=iu9i).
- **Default hats (`HAT=xxx`)**: Append `HAT=<name>` after a chef name in `prefer.txt` (separated by spaces or tabs). Built-in values are `None`, `Santa` (alias `Festive`), `Fancy`, and `Baseballcap` (alias `Baseball`).
- **DIY hats**: Copy the hat folder into `OC2DIYChef/Resources/HATS/` and reference it by folder name.
- **Multiplayer display**:
  - **This test branch shares confirmed appearances automatically.** Compatible Steam lobby members try to match local content and fetch missing packages on entry and after confirmation. Browsing and cancelling keep previews local. If no provider is reachable, the official fallback remains visible. Live multiplayer verification is pending.
  - **First-run sharing agreement & privacy controls**: On first launch in the main menu after upgrading, a native-styled Appearance Sharing Guide dialog appears (with default sharing OFF) so you explicitly opt in and learn how to mark private items; no packages are ever uploaded before confirmation. Afterwards, toggle global package sharing anytime via `[Network] ShareAppearances` (in settings or the top bar of the chef grid), or mark individual DIY chefs and DIY hats as **private** directly from the chef grid detail panel (written in-place to `prefer.txt` as trailing `PRIVATE` on chef lines and `PRIVATE_HAT=<hat>` directives, also editable by hand with hot reload). Private items (and all items while global sharing is off) are never uploaded or relayed to other peers, while peers who already have the exact same local files can still match and display them.
  - **Everyone should upgrade.** Test builds using the older 1024 texture format cannot sync DIY chefs or hats with this version, even with identical local resources.
  - Downloaded packages and locally generated DXT textures share a 2 GiB budget. The least recently used DXT textures are evicted first. All uploads share [Network] MaxUploadKiBps, default 1024 and range 32 to 8192.
  - For hats (after receiving a compatible confirmed appearance): peers render hats from the sender's reported `prefer.txt` / slot choices rather than their own `prefer.txt`. If a peer lacks your DIY chef, they see your online fallback official chef wearing your `prefer.txt` hat for that fallback chef (ignoring your active slot override). If a synced slot hat is missing locally, it falls back to the peer's reported `prefer.txt` hat for that chef first, and then to the game's default hat state.

### Using the chef grid, hats & lobby/map switching

- **Navigation & confirmation**: Hover selects a tile and single-click confirms; on keyboard/gamepad, move independently and press Confirm (press Confirm again to re-edit your own choice). Click the dice button beside Confirm to roll a random chef immediately, or use the top bar to cycle automatic Random Chef mode (Off / On Launch / Every Level) and reopen the `?` sharing guide. Only **P1** can cancel with the top-left Back button or by releasing `Esc` / gamepad cancel, restoring every participating local player's starting chef and hat. Gamepad and split-keyboard prompts follow actual bindings; unsplit keyboard prompts show `Enter` / `Esc` while the hat-cycle prompt follows the actual binding.
- **Per-player hats**: Press the player's chop/interact binding (shown on the panel) or click the hat arrows to cycle hats; click the hat name to restore the `prefer.txt` default. Changes save to `[PlayerHats]` on confirm and revert on cancel.
- **Arcade lobby & world map**: In the arcade lobby setup/theme/matchmaking screens, open any local player's name menu and select **CHANGE CHEF** to edit all local players together. On the world-map pause screen, use the game's **CHANGE CHEF** button. Remote players are unaffected.
- **Legacy lobby up/down shortcut**: Adding `LOBBYSWITCHCHEF=TRUE` in `prefer.txt` enables up/down chef switching in the lobby whenever the chef grid is closed (paused automatically while the grid is open or closing).

### Warning messages

| Dialog message | Cause |
| --- | --- |
| `Invalid default chef` | `prefer.txt` has no unlocked official chef to use as the online fallback; `Chef_Snowman` is used instead. |
| `Missing INFO file: <folder>` | The DIY chef folder in `Resources/` is missing its `INFO` file. |
| `Missing main texture: <folder>` | The DIY chef folder is missing `t_Head.png` or `m_Head.txt`. |
| Name conflict | A folder shadows a game avatar. Rename the folder and update the preference entry. |
| `Invalid hat: <hat>` | A `HAT=` value in `prefer.txt` does not match any built-in or installed DIY hat (cleared to default). |

## Configuration

Settings live in `BepInEx/config/dev.gua.overcooked.diychef.cfg`. Public options support 12-language localization in **OC2ModSettings** and **BepInEx ConfigurationManager (F1)**.

| Section / Option | Default | Description |
| --- | --- | --- |
| `[ChefSelection] GridEnabled` | `true` | Enable the parallel horizontal chef grid (and arcade lobby / world map grid entry). Set to `false` to restore the original carousel. |
| `[ChefSelection] SinglePlayerDensity` | `Comfortable` | Single-player chef grid density: `Comfortable` (9×6, uniform 124px cells) or `Compact` (10×7, more chefs per page). |
| `[ChefSelection] RandomChefMode` | `Off` | Automatic random chef mode: `Off`, `OnStartup` (once per game launch), or `PerLevel` (every new kitchen level); picks from available chefs while avoiding local duplicates and keeping hats. Also toggleable from the chef grid header. |
| `[Network] ShareAppearances` | `false` | Global toggle (confirmed via first-run main-menu dialog): share public DIY chef and hat packages with lobby members when enabled; disable to stop uploading or relaying packages (`PRIVATE` items are never uploaded; peers with identical local files still see them). Also toggleable from the chef grid header. |
| `[Network] MaxUploadKiBps` | `1024` (`32–8192`) | Shared appearance upload limit in KiB/s across all multiplayer uploads. Takes effect on the next room session. |
| `[Loading] Diagnostics` | `false` | (Hidden from settings UI; edit `.cfg` directly) Log frame P95/max times, Windows process memory, cache stats, and first camera-render latency. |
| `[PlayerHats] Player<N>Split<S>` | `@default` | (Hidden from settings UI; managed automatically) Saved hat override per local input slot (`@default` follows `prefer.txt`, `None` removes the hat, or any built-in/DIY hat name). |

## Known Limits & Troubleshooting

- **First-use cache build & manual cleanup**: The first time a DIY chef, hat, or thumbnail is used, the plugin parses/decodes assets and writes disk caches (followed by background LZ4HC compression). Old cache files from removed or renamed resources are not automatically pruned; delete `BepInEx/cache/DIYChefFastInit/` while the game is closed to reclaim space cleanly.
- **Test branch** supports more than 255 DIY chefs. Steam lobby members match installed content, including disabled folders. Older and unmodified clients see the official fallback. Third-party managers may still reject repeated IDs.
- **Sticky load failures**: If a DIY chef or hat fails to import or an unhandled grid error falls back to the native menu, fix the underlying file and restart the game to retry.
- **Reporting issues**: Attach `BepInEx/LogOutput.log`. For performance or memory issues, temporarily enable `[Loading] Diagnostics = true` before reproducing.

## Documentation & Disclaimer

- [Authoring Guide](docs/authoring.md) — Creating custom DIY chefs and DIY hats (models, textures, materials, `INFO`, IDs)
- [Release Notes](docs/releases/) — Multi-language per-version release notes
- [Third-Party Notices](THIRD_PARTY_NOTICES.md) — Embedded LZ4 1.9.4 attribution and checksums
- Developer documentation (Chinese): [Development](docs/development.md) · [Architecture](docs/architecture.md) · [Diagnostics](docs/diagnostics.md) · [Tests](tests/README.md)

Based on [Overcooked2-DIYChef by gua248](https://github.com/gua248/Overcooked2-DIYChef). Unofficial community mod, not affiliated with Team17.
