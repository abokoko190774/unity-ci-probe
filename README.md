# Abokoko Football

A football game for Android, built in Unity 6 and packaged as a signed APK entirely in
the cloud (GitHub Actions). No Unity Editor is needed on any machine with a screen:
`Assets/Editor/BuildScript.cs` creates the scene, and every object in the game is built
in code at runtime by `GameBootstrap`.

It is meant to be published and sold, not kept as a prototype. That makes two things
requirements rather than preferences: it has to run on phones that are not the owner's
(a Dimensity 7300 is the reference device, mid-range phones two or three years old are
the real target), and every asset in it has to be clear for commercial use, which is
recorded in [LICENCES.md](LICENCES.md).

## What the game is

Eleven a side, Arabic interface, landscape, touch controls: a joystick on the left and
pass, shoot, skill and press on the right. One match, a score, a clock, a keeper who
dives, a net that physically stops the ball.

**Where it is right now.** The APK that has been delivered is seven a side in a 40 by 28
metre cage with walls, and that is what `main` builds. The eleven-a-side work - team size
eleven, keeper slot ten, the spawn tables for eleven, and the roster and HUD fixes that
stop an out-of-range slot being silently painted as a goalkeeper - is commit `d0b7921`.
It was reverted to seven a side in `07c0e58` only to measure the fourteen-man frame cost
on the same emulator as the twenty-two. Nothing of the pitch work below has been written
yet.

**Where it is going, and this is agreed rather than proposed.** A real football pitch of
80 by 50 metres with real markings - touchlines, goal lines, centre circle, penalty areas
and six-yard boxes, penalty spots, corner arcs - and goals that stay the real 7.32 m by
2.44 m. The cage walls and the fence come out, so the boundary is a line rather than a
wall, and the ball leaving the pitch becomes a rule: a throw-in from the touchline, and
on the goal line a goal kick if the attacking side put it out, a corner if the defending
side did.

The camera follows instead of showing the whole pitch, at a fixed height and a fixed
field of view, with a clamp that translates and never pulls back, so a man stays the same
size on screen wherever he is. The zoom is one named value rather than baked into the
rig. The ball is allowed to leave the frame; the minimap carries it.

Framing, measured rather than argued: at `CameraBack = 17` and height 16 the frame was 29
metres wide and a man was 46 px tall, which on a 50 metre pitch showed two or three men
and no shape. At `CameraBack = 24` and height 21 the frame is 41 metres wide and a man is
34 px. If 34 px turns out to read as too small, the middle ground is about 40 px at 35
metres wide, which is `CameraBack = 20` and height 18 - and it is a two-number change,
`CameraBack` and `CameraPos.y`, nothing else.

## How to build

- `runs-on: ubuntu-22.04` (the 26.04 image lacks `libxml2.so.2`, which the Editor needs).
- Unity CLI installs `6000.0.64f1` with the Android module.
- The Unity Personal licence is activated headlessly by the licensing client:
  `Unity.Licensing.Client --activate-all --include-personal --username <email> --password <pw>`
  from the `UNITY_EMAIL` / `UNITY_PASSWORD` secrets. No `.ulf`, no Unity Hub, no screen.
- `BuildScript.Build` builds IL2CPP for **ARM64 + x86_64** into `build/football.apk`. The
  ARM64 slice is what a phone installs; the x86_64 slice is what lets the same APK run on
  an Android emulator, so a build can be tested without a physical device.
- Push to `main` under `Assets/`, `Packages/`, `ProjectSettings/`, `ci/` or the workflow
  files and the build runs. Anything under `armageddon/` belongs to a different project in
  this repository and has its own workflow.

Measured timings (same runner): editor and Android module install 7-12 min, licence 7 s,
player build ~6.5 min, whole build job ~15 min.

## Evidence, and what counts as proof

Nothing is called working because it compiled. Every claim comes from the packaged APK
running on an Android emulator: the game's own log lines (`GAME_BOOT`, `DIAG`, `KICK`,
`GOAL`, `BALL_RESTED_IN_NET`, `ROBOT_*`, `PERF_*`) plus the frames the run captured.

The `android-test` workflow takes an existing APK artifact and a script from `ci/`, so a
single build can be interrogated several ways without rebuilding:

- `ci/emu_test.sh` - the full sweep: menu, controls, play, shootout, corners.
- `ci/run_frames.sh` - the running lens: three consecutive frames of one man running.
- `ci/perf_check.sh` - what the current team size costs: frame rate and a census of
  renderers, skinned meshes and triangles.
- `ci/screen_sweep.sh`, `ci/aim_check.sh`, `ci/kickoff_check.sh` - targeted checks.

A build also carries a frame rate behind a launch extra: `adb shell am start -n
com.abokoko.footballtrial/com.unity3d.player.UnityPlayerGameActivity --ez fps true` draws
the number top-left and logs `FPS now/low/high` every second, which is how a real phone's
frame rate gets read rather than inferred from an emulator.

The `android-test` job attached to the build is not reliable on its own: it has been
failing the same fifteen late-section checks on builds whose earlier sections pass, so
read the driver's own log rather than the job's colour.

## Where the decisions live

- `LICENCES.md` - what every asset is, where it came from and what its licence allows.
- The commit messages - each change says what it changed and why, in the order it was
  decided.
- `ci/` - what is checked, and the comments say which failure each check was written for.
