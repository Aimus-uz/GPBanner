# GPBanner — handoff

New entries on top.

## 1.2.0 (2026-12-03): CS2-safe banner, size in the config

**Done.**
- In game the 1.1.0-era SVG looked broken: CS2 does not draw `Q` curves, gradients, filters. New assets in
  gamepoint-assets (new names because CS2 caches by link; old files kept): `gamepoint_banner_v2.svg` (owner's
  `gamepoint_banner_cs2.svg`: only M/L/C/Z + rect/ellipse, 600×150) and `gamepoint_banner_v2.png` — the SVG rendered
  at 1200×300 with headless Edge, transparent (the owner's `gamepoint_banner_1200x300.png` was not found; the PNGs in
  Downloads were the old 400×100 design with a gradient).
- Config: `ImageWidth` 600 / `ImageHeight` 150, `{width}` / `{height}` in `HtmlTemplate`; default link
  `gamepoint_banner_v2.svg`. `ConfigVersion` 2 → 3: only the old defaults change (`[banner_test_v5.png]` → v2.svg,
  `<img src='{url}'>` → the template with the size); the owner's own values stay (checked with a throwaway console
  run, both cases).

**Check in game:** dead / spectating — the banner 600×150, letters with curves and the dark backing are there. If the
SVG still looks bad: `ImageUrls` → `gamepoint_banner_v2.png` (same size in the config).

**Not checked** in game. Rollback: `v1.1.0` (or put the old link back in `ImageUrls`).

## 1.1.0 (2026-12-03): GP_Check

**Done.**
- Conflict: a player on a GP_Check check and the admin running it are spectators, so the banner (`PrintToCenterHtml`
  every tick) overwrote GP_Check's centre text (timer, "write !contact") and its "check ended". Now `Refresh` skips them
  (`IsUnderCheck` / `IsCheckingAdmin` / the admin known from the check's start) and both for 3 s after the check ends;
  at the start of a check they are taken off the list at once (`UnderCheckChanged`).
- Soft dependency: `GpCheckLink.cs` finds `GP_Check.Api.IGpCheckApi` by name among the loaded assemblies (reflection,
  no DLL reference). No GP_Check / turned off → as before, one info line in the log. `CheckGuard.cs` — who GP_Check is
  busy with. Both files are copies from GP_TeamLimit (tests are there).
- Config: `RespectGpCheck: true`, `ConfigVersion` 1 → 2; `ConfigFill.AddMissing` adds only missing keys, the owner's
  values stay.

**Check in game** (GP_Check 0.2.3+): call a player to a check while he is dead / spectating — no banner for him and the
admin, the check's panel / centre text is visible; "Clean" — "check ended" stays 3 s, then the banner comes back for a
dead player. Other spectators still see the banner. Without GP_Check: the log says `GP_Check not found … works as before`.

**Not checked** in game. Rollback: 1.0.4 = commit 23cf503 (it had no tag), or `"RespectGpCheck": false`.

## 1.0.4 and before

Banner for dead players and spectators, rotation, pause after round start (see git log).
