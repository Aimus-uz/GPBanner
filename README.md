# GPBanner

CounterStrikeSharp plugin: a banner (an image) in the centre of the screen for dead players and spectators.

## Install

Download `GPBanner.zip` from the releases, unpack into `csgo/` (it puts
`addons/counterstrikesharp/plugins/GPBanner/GPBanner.dll`), restart the server. The config is created at
`addons/counterstrikesharp/configs/plugins/GPBanner/GPBanner.json`. The archive has no config: an update never
overwrites your settings; new settings are added to the file by the plugin itself, your values stay.

## Config (`GPBanner.json`)

| Key | Default | What it does |
|---|---|---|
| `ConfigVersion` | `3` | settings version (the plugin changes it itself) |
| `ImageUrls` | `gamepoint_banner_v4_frost.svg` (1.3.0) | images; several — they rotate |
| `ImageWidth` / `ImageHeight` | `800` / `200` (1.3.0; 600 / 150 in 1.2.0) | **1.2.0:** the size on the screen |
| `HtmlTemplate` | `<img src='{url}' width='{width}' height='{height}'>` | the HTML; `{url}`, `{width}`, `{height}` are replaced |
| `ShowToDead` | `true` | show to dead players |
| `ShowToSpectators` | `true` | show to spectators |
| `RotateSeconds` | `15` | with several images: switch every N seconds |
| `PauseAfterRoundStart` | `8` | seconds without the banner after the round start |
| `RespectGpCheck` | `true` | **1.1.0:** no banner for players on a GP_Check check (below); `false` — as in 1.0.x |

### Images for CS2 (1.2.0)

- CS2 draws only simple SVG: paths with `M` / `L` / `C` / `Z`, plain fills. Quadratic curves (`Q`), gradients and
  filters are lost (letters with curves and the backing disappeared in 1.1.0's banner).
- CS2 caches an image by its link: a changed picture needs a **new file name** (`…_v2`, `…_v3`), never the old one.
- Images live in https://github.com/Aimus-uz/gamepoint-assets: `gamepoint_banner_v4_frost.svg` (1.3.0 default,
  600×150, CS2-safe), `gamepoint_banner_v2.svg` / `gamepoint_banner_v2.png` (1.2.0).
- The update changes only the old defaults (`banner_test_v5.png`, `<img src='{url}'>`); your own link, size and
  template stay (also the 1.2.0 lines with v2.svg and 600×150).

## GP_Check (check for cheats), since 1.1.0

If GP_Check (`gpcheck:api`) is on the server and `RespectGpCheck` is `true`, the banner is **not shown** to:

- a player on a check (his screen shows the check: the timer and how to send `!contact`);
- the admin running the check;
- both for 3 seconds after the check ends (the "check ended" text).

GP_Check is optional: without it the plugin works exactly as before, without errors. One line in the log at start:
`GP_Check found: …` or `GP_Check not found (…) — works as before`. The build has no reference to GP_Check's DLL (its API
is looked up by name), so the plugins can be installed and updated in any order.

## Build

`dotnet build GPBanner.csproj -c Release -o out`. Version — `ModuleVersion` in `GPBanner.cs`; a tag `v<version>` →
GitHub Actions builds `GPBanner.zip` and the release.
