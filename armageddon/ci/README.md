# ARMAGEDDON (Unity)

Android first-person shooter, Unity 6000.0.64f1, built in the cloud by GitHub Actions.

## Layout

- `Assets/Scripts/` - all gameplay, assembled at runtime by `Bootstrap` from an empty scene.
  - `Bootstrap.cs` - scene assembly: camera, sun, ambient, fog, ground, player, city, enemies, HUD, menu.
  - `ArtPass.cs` - sky, cool grade, vignette, dust.
  - `TouchPlayer.cs` - look and move, jump, sprint, gravity.
  - `TouchUI.cs` - left stick, FIRE, JUMP.
  - `Weapon.cs` - raycast fire, recoil, muzzle flash, reload, ammo.
  - `EnemyAI.cs` - wander, chase, shoot, stuck recovery, respawn on death.
  - `CityScatter.cs` - the 360 x 800 m map: bimodal skyline (30% low, 50% mid, 20% tall), boundary wall, props.
  - `Hud.cs` - health, ammo, stage, score, crosshair, hit and damage feedback.
  - `MenuUI.cs` - design C menu: baked night plate, centred title, red rule, TACTICAL ASSAULT, BEST STAGE / BEST SCORE, PLAY / SETTINGS / EXIT.
  - `GameState.cs` - best stage and best score in PlayerPrefs.
- `Assets/Resources/models/` - 38 glTF models carried over from the Godot build.
- `Assets/Resources/tex/` - textures, including the baked menu plate and the facade set.
- `Assets/Resources/audio/` - 9 sounds.
- `Assets/Resources/fonts/` - Rajdhani Bold and Medium.
- `Assets/Editor/BuildScript.cs` - invoked as `-executeMethod BuildScript.Build`; sets bundle id, IL2CPP, ARM64 + x86_64, landscape, version code from env, writes `build/armageddon.apk`.
- `ci/armageddon-build.yml` - the workflow. It must be copied to `.github/workflows/armageddon-build.yml` at the repo root.

## Build

Push anything under `armageddon/**` and the ARMAGEDDON workflow runs. Licence activation happens before package resolution; both are separate steps on purpose.

## Notes

- The scene is built at runtime, so there is no scene file to merge and the repo stays text-only.
- Models load through glTFast from `Resources`; if a model is missing the code falls back to a primitive so a build never dies on a missing asset.
