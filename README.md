# Abokoko Football - Unity trial (3 v 3)

A head-to-head football trial built in Unity 6 and packaged as a signed Android APK
entirely in the cloud (GitHub Actions). No Unity Editor is needed on any machine with a
screen: `Assets/Editor/BuildScript.cs` creates the scene, and every object in the game is
built in code at runtime by `GameBootstrap`.

## What the trial contains

- **Ball**: a `Rigidbody` with a `SphereCollider` and a `PhysicMaterial` (rolling friction
  0.42, bounciness 0.55), gravity from `Physics.gravity`, continuous collision detection,
  and no hand-written collision code.
- **Goal**: two posts and a crossbar as colliders, plus back / both side / roof net panels.
  Each net panel is a `BoxCollider` with a dead `PhysicMaterial` (bounciness 0.02, friction
  0.95) and a visible strand grid built from thin boxes.
- **Goal detection**: a trigger volume whose front face sits one ball radius behind the
  goal line, so a goal only counts once the whole ball has crossed between the posts and
  under the bar.
- **Controls**: on-screen left / right / kick / jump, drawn with IMGUI and hit-tested by
  hand against `Input.touches`, so the same code path works on a phone and in an emulator.
  Landscape only.
- **Opponent and teammates**: three a side. The human controls whichever of his three is nearest the ball; the other two hold formation, and the three opponents chase and shoot.
- **Scale**: one human height (1.8 m) drives every player dimension, and the goal is the real 7.32 m x 2.44 m with 2 m of depth behind the line.
- **Score and clock**: 2 minute match, then full time and an automatic restart.

## Pipeline

- `runs-on: ubuntu-22.04` (the 26.04 image lacks `libxml2.so.2`, which the Editor needs).
- Unity CLI installs `6000.0.64f1` with the Android module.
- The Unity Personal licence is activated headlessly by the licensing client:
  `Unity.Licensing.Client --activate-all --include-personal --username <email> --password <pw>`
  from the `UNITY_EMAIL` / `UNITY_PASSWORD` secrets. No `.ulf`, no Unity Hub, no screen.
- `BuildScript.Build` builds IL2CPP for **ARM64 + x86_64** into `build/football.apk`. The
  ARM64 slice is what a phone installs; the x86_64 slice is what lets the same APK run on
  an Android emulator so the build can be tested without a physical device.
- A second job (`android-test`) boots an Android 13 x86_64 emulator, installs that APK,
  drives the on-screen buttons with real `adb` touches, and uploads the screenshots and
  the logcat trace.

Measured timings (probe project, same runner): editor + Android module install 7-12 min,
licence 7 s, player build ~6.5 min, whole build job ~15 min.

## Test evidence

The `android-test` job uploads `frames/` and `logcat.txt`. The log carries `GAME_BOOT`,
`KICK`, `TOUCH_BUTTON`, `GOAL`, `DIAG_NET` and `BALL_RESTED_IN_NET` lines emitted by the
packaged build itself.
