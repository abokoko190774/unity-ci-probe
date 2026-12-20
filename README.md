# Unity CI probe

Minimal Unity 6 project proving that an Android APK can be built in the cloud from an
account that has never had the Unity Editor installed on a machine with a screen.

Result on 2026-12-20: a real, signed 13.8 MB APK, built end to end on GitHub Actions.

## How it works

- `Assets/Editor/BuildScript.cs` creates the scene (camera, light, rotating cube), saves it
  and runs `BuildPipeline.BuildPlayer` for Android/ARM64/IL2CPP. No Editor needed locally.
- `.github/workflows/build.yml`:
  1. `ubuntu-22.04` (not `ubuntu-latest`: the 26.04 image lacks `libxml2.so.2`, which the
     Editor needs).
  2. Install the official Unity CLI and `unity install 6000.0.64f1 --module android --child-modules`.
  3. Activate the Unity Personal licence with the licensing client:
     `Unity.Licensing.Client --activate-all --include-personal --username <email> --password <pw>`.
     This is the whole trick: it needs no `.ulf`, no Unity Hub, and no screen.
  4. Run the Editor headless with `-executeMethod BuildScript.Build`.
  5. Upload `build/` as an artifact.

## Secrets

`UNITY_EMAIL`, `UNITY_PASSWORD` (the Unity account). Nothing else.

`UNITY_LICENSE` is not used: manual activation of Personal licences was retired in 2023 and
the 2026 licensing system never produces a `.ulf`. Licences are bound to the machine that
activated them, so a licence file copied from elsewhere is rejected
("code 400: The license file is not valid in the current context").

## Timings measured on ubuntu-22.04 (4 vCPU / 16 GB)

- Editor + Android module install: 7 min 37 s warm CDN, 12 min 20 s on the first run
  (~6.4 GB download, ~11 GB installed, fits the 14 GB runner disk).
- Licence activation: 7 s.
- Player build (IL2CPP, ARM64): 6 min 28 s.
- Whole job: 14 min 44 s.

The APK is signed with Unity's Android debug keystore. A Play Store upload needs a release
keystore instead.
