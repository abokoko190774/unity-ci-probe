# ARMAGEDDON Unity - state of play

## Pipeline
- Repo abokoko190774/unity-ci-probe, project at armageddon/, workflow .github/workflows/armageddon-build.yml, emulator test .github/workflows/armageddon-test.yml.
- I cannot push. Bundles go to the parent, who routes them to the football agent to commit. I cannot see runs or artifacts; frames come back through the parent.
- Unity 6000.0.64f1, IL2CPP, ARM64|x86_64, licence via the licensing client, Standard kept OUT of always-included (it times builds out); pulled in by ref materials instead.

## Current code (code19)
- Menu design C, real uGUI button path plus delayed hit-test fallback.
- City: 360x800 map, dense spawn block 12-24 m buildings, street grid with kerbs and pavements, 26 street props, lit windows parented to buildings, lamps, moon and facade fill lights.
- Weapon: dedicated viewmodel camera layer 8 at 45 deg, axis-aligned to +Z, three size candidates 24/28/32 cm cycled after PLAY.
- Enemies: notice, reaction roll, 4 s grace, 22 s no-damage window for the harness, LOS-gated shooting, range-based accuracy.
- Death screen, sound, best stage/score, DIAG/SCALE/UI_RECTS instrumentation.

## code27 (shadow mode + enemy photo)
- SHADOW FIX: the comb was shadow-map aliasing, proven by the A/B (teeth in 01_after_play, clean straight edges in 05b_window_noshadow). Cause of the teeth being hard and regular: enabled=HardOnly at quality level Medium, so the shadow pass ran unfiltered and every soft value was inert. Bootstrap now sets QualitySettings.shadows = ShadowQuality.All explicitly at boot, so the device's tier cannot override it. No bias value was touched.
- New intent extra shadowtight: shadows on, dist 35 instead of 70, res VeryHigh instead of High. Logs SHADOW_TIGHT on=True|False. Absent = nothing changes. This answers the "is High actually enough texels" question in the same run, no second build.
- New intent extra faceenemy (+ facehold, default 6 s): EnemyShot walks the player's view onto the nearest living enemy with clear line of sight, holds it, and logs FACE_ENEMY / FACE_ENEMY_DONE with name, distance, on-screen flag, screen position and hold time. A normal launch never adds the component.
- TouchPlayer.AimAt + aimLocked so the photo pass owns the look while it shoots.
- New FRAMES marker every DIAG tick: frames= since boot, secs= since PLAY, worstGap= longest frame in the window, fps=. The emulator's 1-2 fps meant "the frame loop ran" was true at one frame a second and could not fail; a harness can now require a frame count over real seconds.

## code29 (M1 close-out: damage numbers, pause, settings, an enemy that fights)
- Damage numbers: `Hud.PopDamage` was an empty stub, so a hit only blinked the
  crosshair. Every hit now prints the number it took off, pooled at 16, rising
  and fading in world space; a kill adds a gold +100. Logs `DAMAGE_NUM n= kill=`.
- Pause: a pause plate on the HUD (top right, clear of FIRE/JUMP and of the
  band the harness drags across) opens PAUSED / RESUME / SETTINGS / EXIT on its
  own canvas at sorting 30, and stops the clock rather than unloading. Logs
  `PAUSE_OPEN` / `PAUSE_RESUME` / `PAUSE_EXIT_TO_MENU`.
- SETTINGS was a dead button (`OnSettings` was empty). It now opens a real page
  with SHADOWS and MUSIC rows, both saved to PlayerPrefs and applied at boot.
- Enemy behaviour (defect D1): he charged from 23 m to under 1 m without ever
  stopping. He now holds a 9-26 m band, stops, fires bursts of 2-4 with a pause
  between them, shifts sideways between bursts, and backs off when the player
  closes inside 9 m. Logs `ENEMY_STATE name= state= dist=` and `ENEMY_BURST`.
- Enemies walked through buildings. A chest-height probe with a sideways slide
  keeps them in the streets.
- Harness: a FIRE burst during the FACE_ENEMY lock (a damage number is the one
  M1 item a frame can prove), and a separate launch that opens and resumes the
  pause page. UI_RECTS now also reports the pause plate.

## code30 (the rifle sat on top of the camera)
- The recoil lerp in `Weapon.Update` pulled the model toward `(0,0,-kick)`
  every frame, i.e. back onto the mount, undoing the mount offset that had just
  been computed. That is why the 28 cm frame (01c of run 51759623420) is a wall
  of gun across half the screen: half the rifle was between the lens and the
  mount. The lerp now targets the mount.
- The model is mounted with its stock end at the root and the barrel running
  away from the camera, and the mount offset is recomputed on every size change.
- Candidates are 34/46/40 cm now, and the run settles on 40 cm. Three frames
  per run still show three framings.

## code31 (is the soldier actually drawn?)
- A skinned glTF's `Renderer.bounds` is the animated bounds and can be wrong
  before the skeleton is posed. `EnemyAI.Spawn` measured the soldier with it, so
  an implausible answer scaled him to a centimetre: invisible, while his capsule
  still took shots - which is what the 20 m FACE_ENEMY frames show (a clear
  damage number, no soldier at the crosshair). Height now comes from
  `Renderer.localBounds`, is refused outside 5 cm - 20 m, and logs
  `ENEMY_MODEL name= renderers= local_h= k= skinned= height_now=`. With no
  renderers at all he gets a capsule body instead of being invisible.
- `FACE_ENEMY` now logs `wall=<distance>:<collider>` - what the aim meets on the
  way to the chest - so "no soldier in the frame" can be told apart from "aim
  through a wall".
- `SPAWN_FACE yaw= clear=`: the player is turned to the clearest of twelve
  directions at boot, so PLAY does not open on a facade.

## code32 (a soldier you can see)
- Two runs proved the mesh does not travel with the man: FACE_ENEMY at 18.4 m
  reports `wall=none` (the ray's first hit IS his capsule) and `onscreen=True`
  at screen centre, and the frame at the crosshair is empty - even boosted 2.6x
  for brightness there is no silhouette. `ENEMY_MODEL ... skinned=True
  height_now=1.80` rules out the scale.
- So the spawn now measures the mesh's own world bounds against the root: if the
  centre is more than 2.5 m from the soldier, the skeleton is not following the
  instance, the model is dropped and `BuildBody` gives him legs, torso and head
  from primitives under the existing helmet/shoulders/rifle kit. Logs
  `ENEMY_MESH offset=` and `ENEMY_FALLBACK reason=mesh_offset`.
- This is the M1 answer, not the art answer: a visible capsule that shoots at
  you is playable, an invisible enemy that takes damage is not.

## code36 (the physics and the picture were different worlds)
- THE ROOT CAUSE OF EVERYTHING SINCE code28. Buildings got a BoxCollider from
  the mesh's bounds, which is bigger than the facade and sits off its centre.
  Everything that asks the physics a question got the wrong answer: a spawn
  direction reported 120 m clear while the screen showed a wall 1.5 m away, an
  enemy walked into a building, and a ray to a soldier behind a facade reported
  clear - which is why the soldier could never be photographed and why he was
  killed by men he could not see. Buildings now get a MeshCollider on the same
  mesh (`BUILDING_COLLIDERS mesh= boxed=`), which cannot disagree with what is
  drawn. The box path stays as a fallback when there is no readable mesh.
- Spawn view: 16 directions at eye and chest height, longest clear line wins
  (`SPAWN_FACE yaw= clear=`), and the first soldier of the wave is placed 14 m
  down that line (`ENEMY_WATCH`) so the opening frame has an enemy in it.
- A deterministic soldier photo: launch with the extra `spawnenemy` and the same
  soldier stands 6 m in front of the player in the open (`SPAWN_ENEMY`), frame
  10_soldier.png. This settles "does an enemy draw at all" without the city in
  the way.
- Drag-to-look is now proved rather than assumed: the harness delivers the drag
  as DOWN/MOVE/MOVE/MOVE/MOVE/UP with a second between events so Unity samples
  it across frames, and checks the camera yaw before and after (`yaw=` in DIAG).
  A single `input swipe` is consumed between two frames at 1-2 fps, which is why
  no run ever proved the turn.

## code37 (light on the opening street, and a soldier that is really placed)
- `PlaceFirst` now walks the spot back toward the player until it is clear. With
  real building colliders a spot that looked open can be inside a wall.
- Night was too dark to see the depth that code36 gave the spawn: sun 0.95 ->
  1.25, ambient 1.25 -> 1.70, fog 0.006 -> 0.0045, and two lamps over the spawn
  street (`SpawnLamp0/1`). The first frame after PLAY is the frame the player
  judges the game by.
- The soldier photo takes two captures three seconds apart and says
  `SOLDIER_FRAME_STALE` if they are identical, because the first attempt
  photographed the pre-PLAY frame and proved nothing.

## code38 (three values, a low moon, and pools of light)
- The frame was not failing because it was dark; it was failing because the
  ground, the facades and the sky were the same value. Raising ambient would
  only have made a brighter flat field. So:
  - Three separated values: sky tint 0.42/0.50/0.66 at exposure 1.0, facades lit
    by the moon, ground at 0.60 of its texture (or 0.12 flat) and the darkest
    thing in the frame.
  - One low directional moon at 14 degrees, intensity 1.70, so two faces of the
    same untextured box are different values - the only thing that makes a
    primitive read as a building without textures. Ambient dropped to 0.75 and
    the camera-side fill from 0.55 to 0.18, because both were flattening faces.
  - Fog 0.15/0.18/0.23, a little lighter than the ground, so distance fades.
  - Five small warm point lights down the spawn street (range 17, no shadows)
    instead of two wide ones: pools of light on the ground leading away from
    him. No post-processing, no SSAO, no bloom.
  - Vignette 0.85 -> 0.45; it was crushing the edges into the same dark value.

## code39 (the spawn was inside a building)
- The opening frame kept coming back as one dark field with no horizon and no
  sky, and the lighting pass made it darker without making it readable. The
  reason is geometry, not light: the spawn point can be inside a building. The
  generator only guarantees a gap to the footprints it placed, and a building
  can still sit over the road, so the player opens inside a wall - no sky, no
  horizon, no street, and the watch soldier 14 m ahead is inside it too.
- `FindOpenSpawn` now scans a 2 m grid 40 m around the intended spawn and takes
  the best spot that is clear at chest height AND has open sky above it, scored
  by the longest clear line minus distance from the intended spawn. Logs
  `SPAWN_OPEN pos= moved= sky=True`. The watch soldier is then placed down that
  line from the new position.

## code40 (soldiers and buildings: the two art gaps he will judge)
- The soldier's head was a pale tan ball, which read as a bright yellow helmet
  at 14 m - the "Atari" tell more than the shapes are. It is dark olive now.
- `nobody` intent: skips the primitive body so a run photographs the glTF
  soldier alone (`11_gltf.png`). We still do not know whether the model draws;
  every visible soldier so far has been the primitive body.
- Buildings: the carried-over models have dome roofs, which read as a village.
  Every building now gets a flat roof cap and a parapet at its own top, which
  hides the dome and gives a flat city skyline, and buildings over 24 m get a
  rooftop unit for silhouette variety. Spawn-block heights are 18-34 m instead
  of 12-24 m. Roofs use the concrete texture, so they are not flat colour.

## code42 (the soldier is the carried-over military model)
- `character_male_a` is a cartoon civilian (red vest, cap, T-pose). It draws,
  which is why the box body had been hiding a working model, but it is not a
  soldier. `enemy_h.glb` is: one skinned mesh, a camouflage/plate-carrier/boot
  texture atlas, and run and walk clips. That is the enemy now.
- A rigged model binds in a T-pose, which reads as a scarecrow, so he gets a
  walk clip if one is reachable and has his arms rotated down if it is not;
  `ENEMY_ANIM clips=... playing=...` says which happened.
- `BuildBody` is the fallback for a model that fails, and it is now a soldier:
  boots, two legs, torso, plate carrier, two arms, pack, face, helmet and brim
  in uniform olive with a faint self-lit tone so a backlit man is not a cut-out.
  The scene lighting is untouched.

## code43 (a soldier that stands still, and a clip that actually plays)
- code42 logged `clips=run,walk playing=posed arms=0`: the clips were found and
  added, but glTFast clips are not legacy clips, so `Animation.AddClip` took
  none of them and no state ever existed. Each clip is now cloned and marked
  legacy before it is added, and the log carries `added=` and `states=` so a
  clip that cannot play says so instead of being reported as if it did.
- The bone fallback now matches any bone with "arm" in its name, excluding
  forearm/hand/wrist, and rotates it about the character's own forward axis -
  the rotation that takes a T-pose to a stance whatever the rig calls its bones.
  The log prints the first few bone names so the next build can pose exactly if
  this is wrong.
- `freeze` intent: the enemy stands still. The 6 m soldier photo has been a
  lottery because the AI walks the man toward or away from the camera between
  the spawn and the capture; frozen, the distance in the frame is the distance
  in the log.

## code44 (the rifle and the light on him)
- code43 played the walk clip (`added=2 states=run,walk playing=walk`), and the
  6 m frame finally shows a man: helmet, shoulders, arms down, boots. Two things
  were still wrong in that frame. The rifle stood upright in front of him like a
  staff, because nothing had looked at which axis the model's barrel runs along;
  it is now measured and laid along his front. And the camo was invisible in a
  night street - he was a black silhouette - so the self-lit uniform is lifted to
  about twice what it was. The scene lighting is still untouched.

## code46 (the rifle is built, not loaded)
- Two attempts to lay the carried-over rifle model along the soldier's front
  produced a pale pole standing beside him: the model imports about eight metres
  long and its bounding box does not describe its barrel, so any axis found from
  the box is a guess. The enemy's rifle is now four boxes - body, barrel,
  magazine, stock - 0.66 m long, angled ten degrees down, in his hands. At 4.5 m
  that is what reads as a weapon, and it cannot be wrong about which way it
  points.
- The 4.5 m frozen photograph is the soldier frame from now on: at 10 m the
  rifle could not be judged at all.

## code48 (a rifle that reads as a weapon)
- The box rifle was steel grey and read as a pale plank hanging off his side.
  It is dark now, sits closer to his centre line, and is turned eighteen degrees
  across his body so it reads as held rather than parked beside him.
- code47 turned the frozen soldier to face the player, which is also where he
  would be looking in a fight; the photograph was of his back before that.

## code49 (the rifle across the chest)
- Pointed at the camera, a box rifle is a grey wedge and reads as nothing. It
  is held across the chest now - yaw ninety, muzzle dipped - so what shows is
  the horizontal line of the weapon with the barrel past his shoulder. The
  barrel is longer and darker than code48's.

## code50 (prove the clip drives the bones, and a rifle that reads as one)
- The soldier stood in an A-pose while `playing=walk` was in the log. glTFast
  puts an Animator on the model, and an Animator with no controller still holds
  the bind pose and overrides a legacy Animation every frame. The Animator is
  disabled before the legacy Animation is used.
- `ENEMY_BONE bone=<name> clip=<name> moved_deg=<n> moved=<bool>`: a bone sampled
  twice 1.5 s apart. This is the line that says whether a clip drives the
  skeleton, as opposed to saying a clip was found and a component was added.
- The rifle is five parts, not four boxes: receiver, barrel past the hand,
  magazine under it, stock behind, grip. Held diagonally across the chest with
  the muzzle up, 0.78 m end to end, so the silhouette is a line rather than a
  bar across the waist.

## code51 (the arms are posed, not hoped for)
- Disabling the model's Animator did not change the pose: the man still stands
  in the A-pose. The clip is added, told to play, and drives nothing. So the
  arms are posed directly - every bone with arm/shoulder/clavicle in its name,
  rotated 62 degrees down about the character's own forward axis - and swung
  with a sine in Update. That cannot silently do nothing: `ENEMY_POSE arms=<n>`
  is the count of bones it found, and `bones=` prints the names it saw.
- `ENEMY_ANIMATOR has= controller=` says whether the model carries an Animator
  and a controller, which is what a proper fix would need.
- The photograph keeps 3.4 m of distance now: walking the soldier back toward
  the player until his spot was clear put him 1.5 m from the camera.

## code52 (Armature is not an arm)
- code51's arm matcher also matched the skeleton's root node, "Armature",
  because it contains "arm". Rotating it rotated the whole skeleton and the
  soldier's mesh collapsed into the street - the frame showed a floating rifle
  and no man. "Armature" is excluded now.
- The arms come down 40 degrees rather than 62: this rig binds in an A-pose, so
  62 would have put them through his body.

## code53 (the clip plays through Playables)
- `ENEMY_ANIMATOR has=True controller=none` is the actual fault: a model carrying
  an Animator with no controller holds the bind pose, and a bare glTFast clip
  cannot be assigned to that Animator or played by the legacy Animation
  component. It is played with `AnimationPlayableUtilities.PlayClip(animator,
  clip, out graph)` and `graph.Play()`, which is the route that plays a clip on
  an Animator with no AnimatorController.
- `ENEMY_PLAYABLES on=<bool> clip=<name>` says whether that route worked.
- `ENEMY_BONE moved=<bool> moved_deg=<n> graph=<bool>` samples a bone: if the
  clip is driving the skeleton the pose is left alone, and only if it provably
  is not does the arm pose apply (`ENEMY_POSE applied=True`). A posed soldier is
  not a walk cycle and the log says which one shipped.

## code54 (which way the arms come down)
- The code52 frame has the man in it with the rifle across his chest, but the
  arms went UP toward his head rather than down: this rig's arm axis runs the
  other way from the assumption, and 40 degrees was too much on top of it. The
  fallback rotation is -26 degrees now.
- The fallback only runs when `ENEMY_BONE moved=False`; if the Playables route in
  code53 drives the skeleton it never applies.

## code55 (his four complaints, from the 0.1.76 play test)
- "الدنيا ضلمة بزيادة": the night was a blackout on a phone screen. Ambient is
  up (intensity 0.75 to 1.35, lighter sky/equator/ground), the moon key 1.7 to
  2.6, the fill 0.18 to 0.40, the moon itself 0.15 to 0.35, fog thinner and
  lighter, the camera background lighter. On top of that a weapon light: a 62
  degree spot riding the camera, 3.4 intensity, 55 m, so what he points at is
  lit and the street is still a night street. WEAPON_LIGHT logs it.
- "بضرب ف الجندي مبيأثرش فيه حاجة": the shot was a single-pixel ray and the hit
  had no visible consequence. It is a 0.22 m sphere cast now, the soldier flashes
  red for half a second when hit, the damage numbers are bigger (36/46), and
  ENEMY_HURT logs the damage and the health left.
- "مفيش غير جندي واحد": the wave spawned in a ring 18 to 60 m around the WORLD
  ORIGIN while the player is moved to an open street up to 20 m away, so most of
  the wave sat behind buildings in the dark. The ring is 12 to 26 m around the
  player now, and ENEMY_COUNT logs how many and how near the closest is.
- "بيخش ف الحيطة وانا بتشل": an enemy that walks into the player can wedge him
  against a wall. Enemy colliders ignore the player collider now - they still
  take shots, they just cannot push him. PLAYER_MOVE logs the position and the
  distance walked, so "I cannot move" is measurable instead of argued about.

## Open defects / next
1. code18 frames not yet seen. If the barrel assert passes but the stock still grows, the axis detection picked the wrong axis: WEAPON_AXIS size= says which.
2. Density pass (not built; gated on the parent seeing code20's windows). Order is fixed by the parent: ground and the street-level band first, then facades, then skyline last. Skyline before the near band just moves the emptiness further away. Band one is 5-15 m from spawn only: sandbag rows on the pavement edges, crate and pallet stacks in the gaps, barrels, hesco blocks, a couple of burnt vehicle shapes from primitives. It has to hold up when the player stands still looking at a wall.
3. Known gaps: no reload button, enemies walk through walls, character models static below the shoulders.

## Bundle policy (learned the hard way)
- NEVER ship ci/emu_armageddon.sh or ci/armageddon-test.yml in a bundle. The repo owns the harness; the pusher maintains the capture loop. My local copies are stale and shipping them would roll the harness back.
- A bundle carries only: Assets/Scripts, Assets/Editor, Packages, ProjectSettings, README.md, STATE.md, ci/lint_identifiers.py, ci/check_markers.py.
- Run ci/lint_identifiers.py and ci/check_markers.py before every bundle.

## Rules that came out of failures
- Never fire from Input.GetMouseButton on Android; it is true for any touch.
- Any shader found at runtime must be in the build; Standard is pulled in by a material, not the always-included list.
- Instrument what the frames cannot show (eye height, nearest heights, barrel direction, footprint gap, window counts).
- Run ci/lint_identifiers.py before every bundle; it catches out-of-scope identifiers like the WEAPON_FIT k.
