#!/usr/bin/env bash
# Installs the ARMAGEDDON APK and drives it on the emulator: menu, PLAY, walk,
# fire, then a short soak. Saves frames and logcat as evidence.
set +e

PKG=com.abokoko.armageddon
APK=$(find apk -name "*.apk" | head -1)
echo "APK=$APK"
[ -z "$APK" ] && { echo "NO_APK"; exit 1; }
mkdir -p frames

adb devices
adb wait-for-device
adb shell settings put system accelerometer_rotation 0 || true
adb shell settings put system user_rotation 1 || true
adb shell wm size 1280x720 || true
adb shell wm density 320 || true
adb shell input keyevent KEYCODE_WAKEUP || true
adb shell wm dismiss-keyguard || true
adb shell settings put global window_animation_scale 0 || true
adb shell settings put global transition_animation_scale 0 || true
adb shell settings put global animator_duration_scale 0 || true
adb shell settings put secure immersive_mode_confirmations confirmed || true

# wm size/density/rotation make Android reconfigure the display a second or two
# later, which destroys the activity of whatever is in front. Wait until the
# display config stops changing, so the app is never launched into that.
PREV=""
for i in $(seq 1 20); do
  CUR=$(adb shell dumpsys window displays 2>/dev/null | grep -m1 -E 'init=|cur=' || true)
  if [ -n "$CUR" ] && [ "$CUR" = "$PREV" ]; then echo "DISPLAY_STABLE after $((i*2))s"; break; fi
  PREV="$CUR"
  sleep 2
done
sleep 3

adb uninstall "$PKG" >/dev/null 2>&1 || true
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
adb logcat -c || true
adb shell dumpsys package "$PKG" | grep -E "versionCode|versionName" | head -4 || true

# If the activity is destroyed mid-run every frame after it is a lie, so the
# harness notices and relaunches rather than screenshotting the launcher.
ensure_alive() {
  adb shell pidof "$PKG" >/dev/null 2>&1 && return 0
  echo "APP_NOT_RUNNING relaunching"
  adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || true
  for i in $(seq 1 20); do
    sleep 1
    adb shell pidof "$PKG" >/dev/null 2>&1 && { echo "RELAUNCHED after ${i}s"; return 0; }
  done
  echo "RELAUNCH_FAILED"
  return 1
}

# A frame that is byte-identical to the one before it proves nothing. The
# emulator renders at about 2 fps, so a capture taken too soon after a gesture
# can be the previous picture, and the run then reports evidence it does not
# have. Every capture goes through shot(), which waits for the screen to change
# and says so when it never does. A stuck capture fails the run.
SHOT_FAILS=0
PREV_MD5=""
shot() { # shot <name> [tries]
  local name="$1" tries="${2:-6}" i md5
  for i in $(seq 1 "$tries"); do
    adb exec-out screencap -p > "frames/$name.png"
    md5=$(md5sum "frames/$name.png" | cut -d" " -f1)
    if [ "$md5" != "$PREV_MD5" ]; then
      PREV_MD5="$md5"
      echo "SHOT $name md5=$md5 try=$i"
      return 0
    fi
    echo "SHOT_SAME $name try=$i same picture as the last one, settling"
    sleep 2
  done
  echo "SHOT_STUCK $name never changed after $tries captures"
  SHOT_FAILS=$((SHOT_FAILS+1))
  return 1
}

adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 || true

BOOTED=0
for i in $(seq 1 60); do
  sleep 2
  if adb logcat -d | grep -q "GAME_BOOT"; then BOOTED=1; echo "BOOTED after $((i*2))s"; break; fi
  if [ $((i % 4)) -eq 0 ] && adb shell dumpsys window 2>/dev/null | grep -q "ImmersiveModeConfirmation"; then
    adb shell input tap 854 402 || true
  fi
done
[ "$BOOTED" = "0" ] && echo "NO_BOOT_LOG"
adb logcat -d | grep -E "GAME_BOOT|MENU_SHOWN|EVENTSYSTEM_READY|CITY |CITY_LIGHT|CITY_GROUND|SPAWN_CLEAR|WEAPON_FIT|WEAPON_AXIS|VIEWMODEL_CAM|SCALE_EYE" | head -14
ensure_alive || echo "APP_DIED_ON_START"
adb logcat -d | grep -c "APP_CMD_DESTROY" | sed -e "s/^/APP_CMD_DESTROY_COUNT=/"

# The menu needs a drawn frame, not just the boot log, before a tap means anything.
MENU=0
for i in $(seq 1 30); do
  sleep 2
  if adb logcat -d | grep -q "MENU_SHOWN open=True"; then MENU=1; echo "MENU_READY after $((i*2))s"; break; fi
done
[ "$MENU" = "0" ] && echo "NO_MENU_LOG"

# Plate centres come from the game itself (UI_RECTS), so a layout change cannot
# silently turn this test into taps on empty screen.
# Ignore any line whose plates were not actually drawn (0,0) and keep polling.
RECTS=""
for i in $(seq 1 20); do
  LINE=$(adb logcat -d | grep "UI_RECTS" | tail -1)
  case "$LINE" in
    *"play=0,0"*) echo "RECTS_NOT_READY yet: $LINE"; sleep 2 ;;
    *"play="*) RECTS="$LINE"; break ;;
    *) echo "RECTS_MISSING yet"; sleep 2 ;;
  esac
done
echo "RECTS: $RECTS"
PLAY=$(echo "$RECTS" | grep -o "play=[0-9]*,[0-9]*" | cut -d= -f2)
FIRE=$(echo "$RECTS" | grep -o "fire=[0-9]*,[0-9]*" | cut -d= -f2)
STICK=$(echo "$RECTS" | grep -o "stick=[0-9]*,[0-9]*" | cut -d= -f2)
[ -z "$PLAY" ] && PLAY="333,587"
[ -z "$FIRE" ] && FIRE="1145,605"
[ -z "$STICK" ] && STICK="179,562"
PX=${PLAY%,*}; PY=${PLAY#*,}
FX=${FIRE%,*}; FY=${FIRE#*,}
SX=${STICK%,*}; SY=${STICK#*,}
echo "TAP play=$PX,$PY fire=$FX,$FY stick=$SX,$SY"

shot 00_menu
adb shell input tap "$PX" "$PY"
PLAYED=0
for i in $(seq 1 10); do
  sleep 1
  if adb logcat -d | grep -q "PLAY_STARTED"; then PLAYED=1; echo "PLAY_STARTED after ${i}s"; break; fi
done
[ "$PLAYED" = "0" ] && echo "PLAY_DID_NOT_START"
adb logcat -d | grep -c "APP_CMD_DESTROY" | sed -e "s/^/APP_CMD_DESTROY_COUNT_AFTER_TAP=/"
adb logcat -d | grep -oE "MENU_CLICK_BUTTON|MENU_TAP_FALLBACK [0-9]+" | head -3 | sed -e "s/^/MENU_PATH=/"
# PLAY_STARTED is logged the moment the tap lands, but the menu is still on the
# screen and fading out. At 1 fps the next frame is a whole second old, so the
# capture has to wait for the menu to go rather than for the frame to differ:
# the last menu frame and the first game frame are different pictures, and the
# menu can still be up in both.
sleep 3
shot 01_after_play

# three weapon candidates are cycled at roughly +2s, +7s, +12s after PLAY
sleep 3
shot 01b_gun24
sleep 6
shot 01c_gun28
sleep 6
shot 01d_gun32

# Turn the view with a drag delivered as separate events, so Unity samples it
# across frames. A single `input swipe` is consumed between two frames at 1-2
# fps and the turn silently never happens, which is why no emulator run has ever
# proved that drag-to-look works.
YAW0=$(adb logcat -d | grep -o "yaw=[-0-9.]*" | tail -1 | cut -d= -f2)
adb shell input motionevent DOWN 1150 200
sleep 1
adb shell input motionevent MOVE 1030 200
sleep 1
adb shell input motionevent MOVE 910 200
sleep 1
adb shell input motionevent MOVE 790 200
sleep 1
adb shell input motionevent MOVE 700 200
sleep 1
adb shell input motionevent UP 700 200
sleep 2
YAW1=$(adb logcat -d | grep -o "yaw=[-0-9.]*" | tail -1 | cut -d= -f2)
echo "LOOK yaw0=$YAW0 yaw1=$YAW1" | tee -a frames/extras.txt
shot 02_turn90 4 || true

# walk and fire
if adb logcat -d | grep -q "DEATH_SCREEN"; then echo "DEAD_BEFORE_WALK"; else
  adb shell input swipe "$SX" "$SY" "$SX" "$((SY - 120))" 700
fi
sleep 2
shot 03_walk

# The same walk, but through the real touch layer: a finger held on the stick
# and moved in steps, so Unity samples it across frames at one frame per second.
# The single swipe above can be consumed between two frames, which is why no run
# has ever proved the stick moves the player. His report was "I cannot move", so
# this is the one that has to be proved rather than assumed.
TP0=$(adb logcat -d | grep -o "pos=[0-9.,-]*" | tail -1)
adb shell input motionevent DOWN "$SX" "$SY"
sleep 1
adb shell input motionevent MOVE "$SX" "$((SY - 40))"
sleep 1
adb shell input motionevent MOVE "$SX" "$((SY - 80))"
sleep 1
adb shell input motionevent MOVE "$SX" "$((SY - 110))"
sleep 2
adb shell input motionevent UP "$SX" "$((SY - 110))"
sleep 1
TP1=$(adb logcat -d | grep -o "pos=[0-9.,-]*" | tail -1)
echo "TOUCH_WALK from=$TP0 to=$TP1" | tee -a frames/extras.txt
shot 03c_walk_touch 2 || true

if adb logcat -d | grep -q "DEATH_SCREEN"; then echo "DEAD_BEFORE_FIRE"; else
  adb shell input swipe "$FX" "$FY" "$FX" "$FY" 900
fi
sleep 2
shot 03b_fire

# hold for the death screen: it is new, and a frame of it is evidence
DEAD=0
for i in $(seq 1 12); do
  if adb logcat -d | grep -q "DEATH_SCREEN"; then DEAD=1; echo "DEATH_SCREEN_SEEN after ${i}s"; break; fi
  sleep 1
done
[ "$DEAD" = "0" ] && echo "DEATH_SCREEN_NOT_SEEN"
sleep 14
shot 04_after_15s
adb shell pidof "$PKG" >/dev/null 2>&1 && echo "ALIVE_AFTER_SOAK" || echo "DEAD_AFTER_SOAK"

adb logcat -d | grep -c "SHOT mag=" | sed -e "s/^/SHOT_COUNT=/"
echo "=== AUDIO ==="
adb logcat -d | grep -cE "AudioTrack|AAudioStream|OpenSL|AudioFlinger" | sed -e "s/^/AUDIO_LINES=/"
adb logcat -d | grep -E "AAUDIO_OK|AAudioStream_requestStart|AudioTrack" | head -4

echo "--- scale ---"
adb logcat -d | grep -E "SCALE_EYE|SCALE_NEAREST|CITY_LIGHT|WEAPON_VARIANT|WEAPON_FIT|WEAPON_FRAME" | head -12
echo "--- DIAG ---"
adb logcat -d | grep -E "DIAG t=" | tail -8
echo "--- errors ---"
adb logcat -d | grep -E "FATAL|AndroidRuntime|Unity.*Exception|E/Unity" | tail -20
adb logcat -d > logcat.txt || true
ls -l frames

# The comb pattern on the window edges has survived two rounds of shadow
# settings, so the next question is whether it is shadows at all. This relaunches
# the game with the no-shadows extra and takes the same frame three seconds after
# PLAY. If the comb is still there with shadows off, shadows are not the cause and
# no bias value will ever fix it; if it is gone, the settings are not landing.
# It runs after logcat.txt is written so it cannot pollute the checks above.
echo "=== shadow A/B ==="
adb shell am force-stop "$PKG" || true
sleep 2
adb logcat -c || true
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" 2>/dev/null | tail -1 | tr -d "\r")
echo "AB_ACT=$ACT"
if [ -n "$ACT" ]; then
  adb shell am start -n "$ACT" --ez noshadows true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
  for i in $(seq 1 40); do
    if adb logcat -d | grep -q "MENU_SHOWN open=True"; then echo "AB_MENU_READY after $((i*2))s"; break; fi
    sleep 2
  done
  sleep 2
  adb shell input tap "$PX" "$PY"
  for i in $(seq 1 15); do
    if adb logcat -d | grep -q "PLAY_STARTED"; then echo "AB_PLAY_STARTED after ${i}s"; break; fi
    sleep 1
  done
  sleep 3
  adb exec-out screencap -p > frames/05b_window_noshadow.png
  adb logcat -d | grep -oE "SHADOWS off=[A-Za-z]+" | tail -1 | sed -e "s/^/AB_/"
  adb logcat -d > frames/logcat_ab.txt || true
  A=$(md5sum frames/01_after_play.png 2>/dev/null | cut -d" " -f1)
  B=$(md5sum frames/05b_window_noshadow.png 2>/dev/null | cut -d" " -f1)
  if [ -n "$A" ] && [ "$A" = "$B" ]; then
    echo "SHADOW_AB identical=True (the no-shadows run rendered the same picture)"
  else
    echo "SHADOW_AB identical=False"
  fi
else
  echo "SHADOW_AB skipped no activity resolved"
fi

# Two more launches against the same APK. The tighter shadow map answers the
# texel question without another build, and the enemy photograph answers the one
# thing no run has ever shown: what a soldier looks like. Each launch writes its
# markers to frames/extras.txt, because a check that greps a file cannot see
# logcat, and the football harness spent a whole red run learning that.
launch_extra() {
  local tag="$1"; shift
  adb shell am force-stop "$PKG" || true
  sleep 2
  adb logcat -c || true
  adb shell am start -n "$ACT" "$@" || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
  for i in $(seq 1 40); do
    if adb logcat -d | grep -q "MENU_SHOWN open=True"; then echo "EX_${tag}_MENU after $((i*2))s"; break; fi
    sleep 2
  done
  sleep 2
  adb shell input tap "$PX" "$PY"
  for i in $(seq 1 20); do
    if adb logcat -d | grep -q "PLAY_STARTED"; then echo "EX_${tag}_PLAY after ${i}s"; break; fi
    sleep 1
  done
}

: > frames/extras.txt
echo "=== shadowtight launch ==="
launch_extra tight --ez shadowtight true | tee -a frames/extras.txt
sleep 3
adb exec-out screencap -p > frames/06_shadowtight.png
adb logcat -d | grep -oE "SHADOW_TIGHT on=[A-Za-z]+ dist=[0-9]+ cascades=[0-9]+ res=[A-Za-z]+" | tail -1 | tee -a frames/extras.txt
adb logcat -d | grep -oE "SHADOWS bias=[^\"]*" | tail -1 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_tight.txt || true

echo "=== faceenemy launch ==="
launch_extra face --ez faceenemy true | tee -a frames/extras.txt
# The lock happens at 2.5 s and the enemy walks straight at the player, closing
# from 7.7 m to 0.9 m in six seconds, so a frame taken a fixed three seconds
# after PLAY is either before the lock or a wall of torso. Wait for the FACE_ENEMY
# line and photograph on it.
for i in $(seq 1 40); do
  if adb logcat -d | grep -q "FACE_ENEMY name="; then break; fi
  sleep 0.5
done
# A burst, not one frame: the emulator renders at two to three frames a second,
# so a single screencap taken the moment the lock reports can still return the
# view from before the camera turned - which is exactly what the last run did.
adb exec-out screencap -p > frames/07_enemy.png
for b in 1 2 3 4 5 6; do
  sleep 0.4
  adb exec-out screencap -p > "frames/07_enemy_b$b.png"
done
# The damage number is the one item on the M1 bar a frame can prove, and the
# lock is the only moment the gun is pointed at a soldier. Hold FIRE for a
# burst and photograph it: 26 off a 100 hp soldier is four hits to the kill.
adb shell input swipe "$FX" "$FY" "$FX" "$FY" 800
sleep 1
adb exec-out screencap -p > frames/07c_enemy_fired.png
adb logcat -d | grep -oE "DAMAGE_NUM n=[0-9]+ kill=[A-Za-z]+" | head -8 | tee -a frames/extras.txt
adb logcat -d | grep -c "DAMAGE_NUM" | sed -e "s/^/DAMAGE_NUM_COUNT=/"
for i in $(seq 1 20); do
  if adb logcat -d | grep -q "FACE_ENEMY_DONE"; then break; fi
  sleep 0.5
done
adb exec-out screencap -p > frames/07b_enemy.png
adb logcat -d | grep -oE "FACE_ENEMY[A-Z_]* name=[^ ]* dist=[^ ]* onscreen=[A-Za-z]+ screen=[^ ]* pos=[^ ]* held=[0-9.]+" | tail -3 | tee -a frames/extras.txt
adb logcat -d | grep -oE "FRAMES frames=[0-9]+ secs=[0-9.]+ worstGap=[0-9.]+ fps=[0-9.]+" | tail -1 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_face.txt || true

# A soldier six metres in front of the player, in the open, nothing between
# them. This settles the question every other run has dodged: does an enemy
# draw at all.
echo "=== soldier at 6 m ==="
launch_extra soldier --ez spawnenemy true --ez freeze true | tee -a frames/extras.txt
# At 1-2 fps a screencap taken a few seconds after PLAY can still be the frame
# from before it, which is exactly how the first attempt at this photo produced
# a picture of the menu and proved nothing. Two captures three seconds apart,
# and the second is only trusted if the picture moved.
sleep 4
adb exec-out screencap -p > frames/10a_soldier.png
sleep 3
adb exec-out screencap -p > frames/10_soldier.png
if cmp -s frames/10a_soldier.png frames/10_soldier.png; then
  echo "SOLDIER_FRAME_STALE first pair identical" | tee -a frames/extras.txt
  sleep 3
  adb exec-out screencap -p > frames/10_soldier.png
  cmp -s frames/10a_soldier.png frames/10_soldier.png && echo "SOLDIER_FRAME_STALE still identical" | tee -a frames/extras.txt
fi
adb logcat -d | grep -oE "SPAWN_ENEMY[^\"]*|ENEMY_WATCH[^\"]*" | tail -3 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_soldier.txt || true

# The glTF soldier on his own, with the primitive body switched off, so the
# answer to "does the model draw at all" is a frame and not a guess.
echo "=== glTF soldier only ==="
launch_extra gltf --ez spawnenemy true --ez nobody true --ez freeze true | tee -a frames/extras.txt
sleep 4
adb exec-out screencap -p > frames/11a_gltf.png
sleep 3
adb exec-out screencap -p > frames/11_gltf.png
cmp -s frames/11a_gltf.png frames/11_gltf.png && echo "GLTF_FRAME_STALE" | tee -a frames/extras.txt
adb logcat -d | grep -oE "ENEMY_BODY[^\"]*|ENEMY_MODEL[^\"]*|ENEMY_ANIM[^\"]*|ENEMY_POSE[^\"]*|ENEMY_ANIMATOR[^\"]*|ENEMY_RIFLE[^\"]*" | tail -10 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_gltf.txt || true

# One soldier six metres ahead, frozen, one shot fired at him. Two captures a
# second apart: the flash lasts half a second and the number three quarters, so
# at one to two frames per second one of these two has to catch it.
echo "=== a shot lands ==="
launch_extra hit --ez spawnenemy true --ez freeze true --ez holdflash true --ez hitprobe true | tee -a frames/extras.txt
sleep 3
adb shell input tap "$FX" "$FY"
# Wait for the game to say the flash is on before photographing it: a fixed
# sleep at one frame per second can photograph the frame before the shot.
for i in $(seq 1 10); do
  adb logcat -d | grep -q "ENEMY_FLASH_ON" && { echo "FLASH_ON after ${i}s"; break; }
  sleep 1
done
sleep 1
adb exec-out screencap -p > frames/12a_hit.png
sleep 1
adb exec-out screencap -p > frames/12b_hit.png
adb logcat -d | grep -oE "ENEMY_FLASH[^\"]*|PIXEL_PROBE[^\"]*|ENEMY_RENDERER[^\"]*" | tail -20 | tee -a frames/extras.txt
adb logcat -d | grep -oE "SHOT mag=[0-9]+|ENEMY_HURT[^\"]*|DAMAGE_NUM n=[0-9]+ kill=[A-Za-z]+" | tail -6 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_hit.txt || true

# The player walking, driven from inside the game so a slow emulator cannot
# swallow the gesture. This is the "I am stuck" report answered with a distance.
echo "=== player walks ==="
launch_extra walk --ez walktest true | tee -a frames/extras.txt
sleep 10
adb exec-out screencap -p > frames/13_walktest.png
adb logcat -d | grep -oE "PLAYER_WALKTEST[^\"]*|PLAYER_MOVE[^\"]*" | tail -4 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_walk.txt || true

# Pause gets its own launch: the face run ends with the player possibly dead,
# and a pause tap on a death screen would prove nothing. This launch is fresh,
# so the HUD is live and the pause plate is where UI_RECTS said it is.
echo "=== pause ==="
launch_extra pause | tee -a frames/extras.txt
sleep 2
PAUSE=$(adb logcat -d | grep -o "pause=[0-9]*,[0-9]*" | tail -1 | cut -d= -f2)
[ -z "$PAUSE" ] && PAUSE="1220,120"
echo "PAUSE_TAP=$PAUSE"
adb shell input tap "${PAUSE%,*}" "${PAUSE#*,}"
PAUSED=0
for i in $(seq 1 12); do
  if adb logcat -d | grep -q "PAUSE_OPEN"; then PAUSED=1; echo "PAUSE_OPEN_SEEN after ${i}s"; break; fi
  sleep 1
done
[ "$PAUSED" = "0" ] && echo "PAUSE_NOT_OPENED"
sleep 1
adb exec-out screencap -p > frames/08_paused.png
# RESUME is the first button on the pause page: half the width, a third of the
# way up the screen.
adb shell input tap 640 482
RESUMED=0
for i in $(seq 1 12); do
  if adb logcat -d | grep -q "PAUSE_RESUME"; then RESUMED=1; echo "PAUSE_RESUME_SEEN after ${i}s"; break; fi
  sleep 1
done
[ "$RESUMED" = "0" ] && echo "PAUSE_NOT_RESUMED"
sleep 1
adb exec-out screencap -p > frames/09_resumed.png
adb logcat -d | grep -oE "PAUSE_[A-Z_]+|SETTINGS_[A-Z_]+" | tail -8 | tee -a frames/extras.txt
adb logcat -d > frames/logcat_pause.txt || true

# A test that can pass without exercising the game is not evidence, so the run
# states what it actually proved. Any FAIL here means the frames prove nothing.
echo "=== CHECKS ==="
# Every launch writes its own logcat, so a check that reads one file sees one
# launch. They are concatenated first; that is why the hit and walk checks
# reported nothing while the logs plainly held the lines.
cat logcat.txt frames/logcat_*.txt > /tmp/all_logs.txt 2>/dev/null || true
FAILS=0
check() { if [ "$1" = "1" ]; then echo "PASS $2"; else echo "FAIL $2"; FAILS=$((FAILS+1)); fi; }
grep -q "GAME_BOOT" logcat.txt && B=1 || B=0
grep -q "MENU_SHOWN open=True" logcat.txt && M=1 || M=0
grep -q "PLAY_STARTED" logcat.txt && P=1 || P=0
grep -q "SCALE_NEAREST" logcat.txt && SC=1 || SC=0
OUTSIDE=$(grep -o "outside=[0-9]*" logcat.txt | tail -1 | cut -d= -f2)
grep -q "CITY_GROUND" logcat.txt && GR=1 || GR=0
SPAWN=$(grep -o "min_footprint_gap=[0-9.]*" logcat.txt | tail -1 | cut -d= -f2)
[ -n "$SPAWN" ] && python3 -c "import sys;sys.exit(0 if float('$SPAWN')>=10 else 1)" && SP=1 || SP=0
BARREL=$(grep -o "barrel=[-0-9.,]*" logcat.txt | tail -1 | cut -d= -f2)
BZ=$(echo "$BARREL" | cut -d, -f3)
[ -n "$BZ" ] && python3 -c "import sys;sys.exit(0 if float('$BZ')>0.7 else 1)" && BA=1 || BA=0
NEARH=$(grep -o "SCALE_NEAREST \[d=[0-9.]* h=[0-9.]*\]" logcat.txt | head -1 | sed 's/.*h=//;s/\]//')
[ -n "$NEARH" ] && python3 -c "import sys;sys.exit(0 if float('$NEARH')>=8 else 1)" && NH=1 || NH=0
[ "$OUTSIDE" = "0" ] && OU=1 || OU=0
FIRST=$(grep "DIAG t=" logcat.txt | head -1)
LAST=$(grep "DIAG t=" logcat.txt | tail -1)
echo "first DIAG: $FIRST"
echo "last DIAG:  $LAST"
ENEMIES=$(echo "$LAST" | grep -o "enemies=[0-9]*" | cut -d= -f2)
FPS=$(echo "$LAST" | grep -o "fps=[0-9]*" | cut -d= -f2)
A0=$(echo "$FIRST" | grep -o "ammo=[0-9-]*" | cut -d= -f2)
A1=$(echo "$LAST" | grep -o "ammo=[0-9-]*" | cut -d= -f2)
PLAYING=$(echo "$LAST" | grep -o "playing=[A-Za-z]*" | cut -d= -f2)
[ -n "$ENEMIES" ] && [ "$ENEMIES" -gt 0 ] && E=1 || E=0
[ -n "$FPS" ] && [ "$FPS" -gt 0 ] && F=1 || F=0
[ -n "$A0" ] && [ -n "$A1" ] && [ "$A1" != "$A0" ] && A=1 || A=0
[ "$PLAYING" = "True" ] && PG=1 || PG=0
check "$B" "game booted"
check "$M" "menu was drawn"
check "$P" "PLAY actually started the game"
check "$PG" "game was still in play mode at the end"
check "$E" "enemies were alive (enemies=$ENEMIES)"
check "$F" "frame loop ran (fps=$FPS)"
check "$A" "firing consumed ammo ($A0 -> $A1)"
check "$SC" "scale diagnostics logged"
check "$OU" "no window ended up outside its building (outside=$OUTSIDE)"
check "$GR" "streets and street-level geometry were built"
check "$NH" "nearest building is building-sized (h=$NEARH m, want >=8)"
check "$SP" "spawn has at least 10 m clear of any footprint (gap=$SPAWN)"
check "$BA" "barrel points forward (dir=$BARREL, z>0.7)"
[ "$SHOT_FAILS" = "0" ] && SF=1 || SF=0
check "$SF" "every frame changed after its gesture (stuck=$SHOT_FAILS)"
grep -q "SHADOW_TIGHT on=True" frames/extras.txt && ST=1 || ST=0
grep -q "onscreen=True" frames/extras.txt && FE=1 || FE=0
grep -q "FRAMES frames=" frames/extras.txt && FR=1 || FR=0
check "$ST" "the tight-shadow launch took (SHADOW_TIGHT on=True)"
check "$FE" "the enemy was on screen when it was photographed (onscreen=True)"
check "$FR" "the frame counter reported over real seconds (FRAMES frames=)"
LOOK=0
if [ -n "$YAW0" ] && [ -n "$YAW1" ]; then
  LOOK=$(python3 -c "print(1 if abs(float('$YAW1')-float('$YAW0'))>5 else 0)")
fi
check "$LOOK" "the drag moved the view (yaw $YAW0 -> $YAW1)"
COUNT=$(grep -o "ENEMY_COUNT spawned=[0-9]* near=[0-9.]* far=[0-9.]*" /tmp/all_logs.txt | tail -1)
CN=$(echo "$COUNT" | grep -o "spawned=[0-9]*" | cut -d= -f2)
CNEAR=$(echo "$COUNT" | grep -o "near=[0-9.]*" | cut -d= -f2)
echo "enemy count: $COUNT"
[ -n "$CN" ] && python3 -c "import sys;sys.exit(0 if int('$CN')>=8 else 1)" && EC=1 || EC=0
[ -n "$CNEAR" ] && python3 -c "import sys;sys.exit(0 if float('$CNEAR')<=26 else 1)" && EN=1 || EN=0
check "$EC" "a wave of at least eight soldiers exists (spawned=$CN)"
check "$EN" "the nearest soldier is within 26 m of the player (near=$CNEAR)"
HURT=$(grep -o "ENEMY_HURT[^\"]*health=[0-9-]*" /tmp/all_logs.txt | tail -1)
HHP=$(echo "$HURT" | grep -o "health=[0-9-]*" | cut -d= -f2)
echo "hit: $HURT"
[ -n "$HHP" ] && python3 -c "import sys;sys.exit(0 if float('$HHP')<100 else 1)" && HH=1 || HH=0
check "$HH" "a shot took health off a soldier (health=$HHP)"
grep -q "WEAPON_LIGHT on=True" /tmp/all_logs.txt && WL=1 || WL=0
check "$WL" "the weapon light is on"
# "He cannot tell he is holding a weapon" is a claim about pixels, so the rifle
# measures itself: its box on screen, whether it is inside the frame, and
# whether the FIRE plate covers it. A sliver at the corner passes none of these.
WFR=$(grep -h "WEAPON_FRAME" /tmp/all_logs.txt frames/logcat_*.txt 2>/dev/null | tail -1)
WCLR=$(echo "$WFR" | grep -o "clear=[A-Za-z]*" | cut -d= -f2)
WINS=$(echo "$WFR" | grep -o "inside=[A-Za-z]*" | cut -d= -f2)
WW=$(echo "$WFR" | grep -o " w=[0-9]*" | tr -d ' w=')
echo "weapon frame: $WFR"
# A diagonal rifle has a tall box and a narrow one, so the measure is the box
# diagonal rather than its width: 200 px of rifle across the frame is a rifle
# the player can see he is holding.
WH=$(echo "$WFR" | grep -o " h=[0-9]*" | tr -d ' h=')
WDIAG=$(python3 -c "print(int((${WW:-0}**2+${WH:-0}**2)**0.5))" 2>/dev/null || echo 0)
[ "$WCLR" = "True" ] && [ "$WINS" = "True" ] && python3 -c "import sys;sys.exit(0 if $WDIAG>=200 else 1)" && WF=1 || WF=0
check "$WF" "the rifle is in the frame and clear of the FIRE plate (diag=${WDIAG}px clear=$WCLR inside=$WINS)"
# The hit flash: the marker says how many of the soldier's materials actually
# carry a colour property, so a flash on a shader that ignores it cannot pass.
# What a hit shows is the number over the soldier, not a material effect: the
# material effect has never survived to a frame, so the check is the number.
DN=$(grep -ho "DAMAGE_NUM n=[0-9]*" /tmp/all_logs.txt frames/logcat_*.txt 2>/dev/null | tail -1 | grep -o "[0-9]*")
echo "hit number: DAMAGE_NUM n=$DN"
[ -n "$DN" ] && [ "$DN" -gt 0 ] && FF=1 || FF=0
check "$FF" "a damage number was shown at the hit (n=$DN)"
# The hit flash, proved from the game's own read-back of the frame at the
# soldier's chest rather than from a screencap that lags a slow emulator.
PRER=$(grep -ho "PIXEL_PROBE tag=pre_swap[^\"]*r=[0-9.]*" /tmp/all_logs.txt frames/logcat_*.txt 2>/dev/null | grep -o "r=[0-9.]*" | tail -1 | cut -d= -f2)
POSTR=$(grep -ho "PIXEL_PROBE tag=post_swap[^\"]*r=[0-9.]*" /tmp/all_logs.txt frames/logcat_*.txt 2>/dev/null | grep -o "r=[0-9.]*" | tail -1 | cut -d= -f2)
echo "hit pixels: pre_r=$PRER post_r=$POSTR"
[ -n "$PRER" ] && [ -n "$POSTR" ] && python3 -c "import sys;sys.exit(0 if float('$POSTR')-float('$PRER')>0.2 else 1)" && HF=1 || HF=0
check "$HF" "the soldier turned red on screen (chest red $PRER -> $POSTR)"
WALKED=$(grep -o "PLAYER_WALKTEST walked=[0-9.]*" /tmp/all_logs.txt | tail -1 | cut -d= -f2)
echo "walked: $WALKED"
[ -n "$WALKED" ] && python3 -c "import sys;sys.exit(0 if float('$WALKED')>2 else 1)" && WK=1 || WK=0
check "$WK" "the player can walk (walked=$WALKED m)"
# The touch layer: MOVE_PROBE prints the stick value it received and the
# position it is at. A line with a non-zero stick is proof the touch reached the
# player, and the spread of positions across those lines is proof he moved.
# The touch layer: TOUCH_STICK is only printed when a real touch is on the
# stick, and the position span comes from the probes, so neither number depends
# on a screenshot or on a swipe being sampled between two frames.
TSN=$(grep -ch "TOUCH_STICK" /tmp/all_logs.txt frames/logcat_*.txt 2>/dev/null | awk '{s+=$1} END{print s+0}')
POSL=$(grep -h "MOVE_PROBE" /tmp/all_logs.txt frames/logcat_*.txt 2>/dev/null | grep -o "pos=[-0-9.]*,[-0-9.]*" | cut -d= -f2)
SPAN=$(echo "$POSL" | awk -F, 'NF==2{if(!n){x0=$1;y0=$2;n=1} x=$1;y=$2} END{dx=x-x0;dy=y-y0; printf "%.2f", sqrt(dx*dx+dy*dy)}')
echo "touch stick: touch_stick_lines=$TSN position_span=$SPAN"
[ -n "$TSN" ] && [ "$TSN" -gt 0 ] && TS=1 || TS=0
check "$TS" "a real touch reached the movement stick (TOUCH_STICK lines=$TSN)"
[ -n "$SPAN" ] && python3 -c "import sys;sys.exit(0 if float('$SPAN')>0.5 else 1)" && TM=1 || TM=0
check "$TM" "the player moved during the run (span=$SPAN m)"
echo "CHECKS_FAILED=$FAILS"
