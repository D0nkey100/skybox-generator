# Skybox Generator

Design a space sky with math, then export it as six still images (an inside-out cube) for use as a Minecraft skybox (title-screen panorama layout).

Written in C# (.NET 10, Avalonia for the window, OpenGL for the drawing). Runs offline.

## How to start it

Build it once (needs the .NET 10 SDK), then double-click `dist\SkyboxGenerator.exe`. The built exe needs nothing installed.

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist
```

For Linux use `-r linux-x64` instead (see "Assumed along the way").

## Using it

- **Preview**: drag to look around, scroll to change the field of view (starts at 70 degrees, like the game), double-click to go back to 70.
- **Top bar**: sky name, seed (number box and Random), Examples, Save preset, Load preset, export size (1024 or 2048), Export, Preview spin.
- **Side panel**: one section per layer (Background, Stars, Nebula 1 to 3, Sun, Planets and moons). The tick box in each header switches that layer on or off; click the header to open its settings.
- **Preview spin** slowly turns the sky around the vertical axis so you can judge the motion. It never changes the exported images.
- Same seed + same settings = the same sky, every time.

Yaw and pitch everywhere use the game's directions: yaw 0 = south, 90 = west, 180 = north, -90 = east; pitch up is positive.

## What Export writes

Export asks for a folder and creates a subfolder named after the sky:

| File | What it is |
|---|---|
| `panorama_0.png` to `panorama_5.png` | The six faces. Square, 1024 or 2048 px, sRGB, fully opaque. |
| `sky.json` | The complete preset: every setting, the seed and a format version. Load it with "Load preset" to change the sky later. |
| `test/panorama_0.png` to `test/panorama_5.png` | Same file names, but flat colours with big labels (SOUTH, WEST, NORTH, EAST, UP, DOWN) and an arrow marking the top of each image. Use these in game to confirm the face table below. |

"Save preset" writes the same `sky.json` without rendering.

## Face order and orientation

Minecraft title-screen panorama order, front = south. Minecraft axes: +X east, +Y up, +Z south.

For a pixel at (s, t), with s from -1 (left) to +1 (right) and t from -1 (bottom) to +1 (top), measured at pixel centres, the direction is `normalize(forward + s * right + t * up)`:

| File | Looks | forward | right | up |
|---|---|---|---|---|
| panorama_0 | south (front) | +Z | -X | +Y |
| panorama_1 | west (right) | -X | -Z | +Y |
| panorama_2 | north (back) | -Z | +X | +Y |
| panorama_3 | east (left) | +X | +Z | +Y |
| panorama_4 | up | +Y | -X | -Z |
| panorama_5 | down | -Y | -X | +Z |

This table lives in exactly one place: `src/Faces.cs` (`Faces.Table`). To flip or turn a face, edit its `right` / `up` there; the exporter, the test images and the self-test all read it.

**It has not been checked against the mod's lookup code.** Put the `test/` set in game first: every label should appear in its own direction with the arrow pointing up (for UP the arrow should point north, for DOWN south).

## Checking it works

```
dist\SkyboxGenerator.exe --selftest C:\some\folder
```

The window opens briefly, runs every automated check, writes `report.txt` plus some pictures into the folder, and closes. Exit code 0 means everything passed. It checks: no stretching and correct field of view, same seed gives identical stars and pixels, redraw time with 20,000 stars, fluidity changes smoothly, the lit side of planets faces the sun, rings pass in front of and behind the planet, the exported cube matches the live preview, no seams on any of the 12 cube edges, and save/load returns the exact same sky.

## Code map

| File | Job |
|---|---|
| `src/Faces.cs` | The face table and yaw/pitch maths |
| `src/SkyRenderer.cs` | `RenderView(forward, right, up, fov, target)`: the one render function used by both preview and export |
| `src/Shaders.cs` | The sky maths (noise, nebulae, stars, sun, planets, rings) |
| `src/Generators.cs` | Seeded star list, planet placement, the three example presets |
| `src/SkyPreset.cs` | All settings and `sky.json` reading/writing |
| `src/Exporter.cs` | PNG writing and the test set |
| `src/MainWindow.cs`, `src/SkyControl.cs` | Window, controls, preview |
| `src/SelfTest.cs` | The automated checks |

## Assumed along the way

- **Stack**: the spec recommended HTML + WebGL; C# was asked for instead. Avalonia + OpenGL was chosen because it runs offline, starts with one double-click, and the same code can run on Linux.
- **Linux is untested.** The code avoids Windows-only parts, but it has only been built and run on Windows.
- **Face table**: taken from the spec as written, not checked against the mod (see above).
- **Colours** are worked out directly in sRGB (what you pick is what lands in the PNG); no linear-light conversion.
- **Star size** is a radius in pixels at 1024 px per face, minimum 1, so a star never vanishes at 1024. In a zoomed-out preview, stars are kept at about one screen pixel and dimmed to match.
- **Field of view** is vertical, as in the game.
- **Fluidity** is one slider from 0 to 1 per nebula (0 = puffy, 1 = very swirly).
- **Galaxy band**: stars and each nebula have their own band, set by the direction of the band's axis (the band is the great circle around that axis) and a width in degrees.
- **Extra settings not in the spec**: star Brightness, nebula Strength, a "use a third colour" switch, and planet "Ring opening" (how far the ring leans toward you) next to Tilt.
- **Planets are lit from the sun's direction even when the sun layer is off**, so they are never unlit.
- **Rings** start at 1.35 planet radii; "Ring width" adds to that. The planet casts a shadow on its ring; the ring does not cast one on the planet.
- **Randomise planets** places the existing planets from the seed plus a layout counter (saved in the preset), so each press gives a new, repeatable arrangement. With no planets it first adds three. It also keeps them away from the sun.
- **Later planets draw over earlier ones** where they overlap.
- **Export into an existing folder overwrites** the files of the same name.
- **Images have no anti-aliasing beyond soft edges** on stars, planets, rings and the sun.
- **Redraw speed** was measured on a high-end graphics card only (about 3 ms per 1080p frame with 20,000 stars and three nebulae). A mid-range card was not available to test.
- **Not checked by hand**: the automated checks and a look at the window cover the rendering and layout, but nobody has yet clicked through every button, slider and file dialog.
