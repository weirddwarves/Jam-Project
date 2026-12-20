# PSX Skyboxes & Atmosphere
152 unique PS1-style skies and 38 colour variants of them (190 sky sets in all). Every sky is a 512 px cubemap (six faces plus a 3 x 2 cubemap sheet) and a 512 x 256 equirect, with a ready Godot 4 Environment, a scene preset and an animated version.

## Folders
- `psx_skyboxes/skies/<id>/`: `<id>.tres` (Environment), `<id>_animated.tres`, `<id>_preset.tscn` (Environment plus a DirectionalLight3D that points at the sun or moon), `cubemap_3x2.png`, `cube_px/nx/py/ny/pz/nz.png`, `equirect.png`.
- `psx_skyboxes/shaders/`: `psx_cube_sky.gdshader` (samples the cubemap, nearest filter, no pole pinch) and `psx_animated_sky.gdshader` (scrolling clouds, twinkling stars, lightning).
- `contents.csv`: id, category, kind (strict-unique or variant), subject, light kind and fog density for every set. `manifest.json`: the same with light directions.
- `godot_test.json`: the headless Godot 4.7.2-stable (official) test result, 190 of 190 sets passed.
- `project.godot`, `main.tscn`, `main.gd`, `psx_textures/`: a small demo project (see below).

Strict-unique skies by category:
- alien: 8
- aurora: 7
- city: 7
- day: 9
- dream: 8
- dusk-dawn: 16
- eclipse: 5
- fog: 9
- hell: 6
- horizon: 23
- liminal: 8
- night: 13
- overcast: 13
- storm: 15
- underwater: 5

## Using a sky in Godot 4
Copy `psx_skyboxes/` into your project. Assign `skies/<id>/<id>.tres` to a WorldEnvironment, or instance `<id>_preset.tscn`. Use `<id>_animated.tres` for moving clouds, twinkling stars and lightning. The main Environment uses a small sky shader instead of PanoramaSkyMaterial, so there is no pinching at the poles. The cubemaps are meant for nearest filtering, which the shader sets. The equirect is included for other engines and tools; its +Z-centred layout matches Godot.

## Demo project
Open the folder as a Godot 4 project and run it. It shows a small low-poly road scene at 640 x 360 (scaled up with nearest filtering) with a sky switcher: Left and right (or Q and E) change the sky, A toggles the animated version, Space starts an automatic tour, and Z and X turn the camera. The scene has houses, a fence, pylons, lamps and trees as props.

## Demo textures
The 41 PNG files in `psx_textures/` are 128 px textures from our PSX Textures pack. They are included only so the demo runs. They may not be reused or redistributed outside the demo. The full pack is on https://hopefulsham.itch.io/.

## Licence
Use the skies in commercial and non-commercial games, apps and videos. No resale or sharing of the files themselves, original or modified. Made with procedural Python code (numpy and Pillow) written with AI assistance. No image or 3D generation models were used. See `LICENSE.txt` and `CREDITS.txt`.
