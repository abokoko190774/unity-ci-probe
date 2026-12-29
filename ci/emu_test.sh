#!/usr/bin/env bash
# Installs the APK that the build job produced and drives it on the emulator:
# real touches on the joystick and the action plates, then screenshots plus
# logcat evidence. The script reads the game's own DIAG lines to steer towards
# the ball, so the run is a genuine "play with the controls" test rather than a
# fixed tap pattern.
set -uo pipefail

PKG=com.abokoko.footballtrial
APP_LABEL="${APP_LABEL:-عركة}"
# Everything this script prints also goes to frames/run.log. The checks at the
# end read it: a marker the script prints and nobody reads is how a run with no
# play in it reports success.
mkdir -p frames
RUNLOG=frames/run.log
: > "$RUNLOG"
exec > >(tee -a "$RUNLOG") 2>&1
APK=$(ls apk/*.apk 2>/dev/null | head -1)
echo "== apk: $APK"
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
adb shell settings put global hide_error_dialogs 1 || true
adb shell settings put secure anr_show_background 0 || true
# stop the "Viewing full screen / GOT IT" overlay from grabbing focus over the game
adb shell settings put secure immersive_mode_confirmations confirmed || true

# A capture of the launcher is worse than no capture: the run looks green and
# the frame proves nothing. monkey launches the app without guaranteeing it has
# focus - the 4:12pm run booted the game, logged GAME_BOOT, and the launcher
# held focus for the whole play section, so four frames were the home screen and
# the run still reported success. Focus is now asserted, and lost focus is
# recovered before anything is photographed.
FOCUS_LOG=frames/focus.txt
focus_pkg() { adb shell dumpsys window 2>/dev/null | grep -m1 "mCurrentFocus" | grep -q "$PKG"; }
focus_say() { echo "$1"; echo "$1" >> "$FOCUS_LOG"; }
ensure_focus() {
  local tag="$1"
  mkdir -p frames
  if focus_pkg; then focus_say "FOCUS_OK $tag"; return 0; fi
  focus_say "FOCUS_LOST $tag relaunching"
  adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || true
  for i in $(seq 1 15); do
    sleep 2
    if focus_pkg; then focus_say "FOCUS_REGAINED $tag after $((i * 2))s"; return 0; fi
  done
  focus_say "FOCUS_UNRECOVERED $tag"
  return 1
}

echo "== signature"
APKSIGNER=$(ls ${ANDROID_HOME:-$HOME/android-sdk}/build-tools/*/apksigner 2>/dev/null | tail -1)
if [ -n "$APKSIGNER" ]; then
  "$APKSIGNER" verify --print-certs "$APK" 2>/dev/null | grep -iE "Signer #1 certificate (DN|SHA-256)" || echo "SIGNATURE_UNREADABLE"
else
  echo "NO_APKSIGNER"
fi

echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }

# The launcher, not the APK. An icon is the one thing that can be perfect in the
# resources and still be wrong on the phone, because the launcher decides how it
# masks and crops it. Photographed before the game is ever started.
echo "== launcher icon"
# The app list, not the home screen. A freshly installed app is not pinned to the
# home screen, so a HOME capture shows the wallpaper and the stock icons and
# proves nothing about ours - the first run of this check photographed exactly
# that. KEYCODE_ALL_APPS is a no-op on this launcher: the first run of this check sent
# it, photographed the home screen, and the dump came back holding Camera and
# Phone. The app list is opened by swiping up from the bottom of the workspace on
# Launcher3, so that is the first attempt and the keyevent is the second. Which
# one worked is logged, and so is whether the dump is still the home screen.
drawer_dump() {
  adb shell uiautomator dump /sdcard/ui.xml >/dev/null 2>&1 || true
  adb shell cat /sdcard/ui.xml 2>/dev/null > frames/launcher_ui.xml || true
  grep -c -F "$APP_LABEL" frames/launcher_ui.xml 2>/dev/null || true
}
adb shell input keyevent KEYCODE_HOME || true
sleep 2
# The swipe has to start above the navigation bar. The first attempt began at
# y=700 on a 720-tall screen, which is inside the nav bar, so the system took it
# as a gesture and the workspace never saw it - the dump came back on the home
# screen. y=600 is workspace, and the nav bar's home button sits at y=671.
adb shell input swipe 640 600 640 120 250 || true
sleep 3
adb exec-out screencap -p > frames/00_launcher.png
DRAWER_HIT=$(drawer_dump)
DRAWER_BY=swipe
if [ "${DRAWER_HIT:-0}" = "0" ]; then
  adb shell input keyevent 284 || true
  sleep 3
  adb exec-out screencap -p > frames/00_launcher.png
  DRAWER_HIT=$(drawer_dump)
  DRAWER_BY=keyevent
fi
HOME_STILL=$(grep -c -E 'text="(Camera|Phone|Messaging)"' frames/launcher_ui.xml 2>/dev/null || true)
echo "DRAWER_LABEL_HITS=${DRAWER_HIT:-0} APP_LABEL=$APP_LABEL DRAWER_BY=$DRAWER_BY HOME_STILL=${HOME_STILL:-0}"
adb shell input keyevent KEYCODE_BACK || true
sleep 1
adb shell dumpsys package "$PKG" 2>/dev/null | grep -iE "versionName|icon" | head -4 || true
adb logcat -c || true
# One continuous logcat stream into a file, and every read below reads that
# file. `cat "$LCF"` on this emulator hands back a buffer that lags the app by
# up to a minute and a half: the shootout reached 5-5 and sudden death while the
# dump taken after it still ended at the third penalty, and a first launch was
# called a four-minute hang when it had booted. A stream does not lag.
LCF=frames/logcat_live.txt
: > "$LCF"
# grep -q on a pipe fails under pipefail: grep exits on the first match, cat takes
# SIGPIPE, and the pipeline returns 141, so a line that is in the log reads as missing.
# That is how the abandon confirmation was reported missing on a run that photographed it.
hasq() { grep -q "$1" "$LCF" 2>/dev/null; }
# A plain redirect buffers four kilobytes at a time, which is what put the file
# eighty seconds behind the app and made three checks fail on evidence that had
# happened but not been written yet. One read at a time, appended at once, and
# the file tracks the app.
start_stream() {
  : > "$LCF"
  adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
  LOGCAT_STREAM=$!
  sleep 1
}
# Clearing the device buffer under a running stream desyncs it: the app's first
# lines, the ones that say the records were read off disk, were lost that way.
# Clear first, then start the stream again.
restart_stream() {
  pkill -f "adb logcat" 2>/dev/null || true
  adb logcat -c || true
  start_stream
}
start_stream
mkdir -p frames
adb shell dumpsys package "$PKG" | grep -E "versionCode|versionName|firstInstallTime|lastUpdateTime" | head -6 || true

# The first launch is measured, not assumed. A phone that has never run this
# build is his first impression of it, and a first launch that sits on a black
# screen is worse than any bug in the game. The app's data is cleared so this is
# genuinely first launch, and three moments are timed from the launch: the
# first line of the game's own log, the menu existing (records read off disk),
# and the first drawn frame.
echo "== cold boot timing"
adb shell am force-stop "$PKG" || true
adb shell pm clear "$PKG" || true
restart_stream
T0=$(date +%s)
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
BOOT_S=""; MENU_S=""; FRAME_S=""
# Forty-five seconds, not two minutes. The cold launch is either a few seconds
# or it is the multi-minute stall, and waiting the full two minutes on a stalled
# launch costs the whole open-play section for no extra information - the retry
# below boots in seconds and the number is still recorded.
for i in $(seq 1 90); do
  L=$(cat "$LCF" 2>/dev/null)
  if [ -z "$BOOT_S" ] && printf '%s' "$L" | grep -q "GAME_BOOT"; then BOOT_S=$(( $(date +%s) - T0 )); fi
  if [ -z "$MENU_S" ] && printf '%s' "$L" | grep -q "PROGRESS_LOADED"; then MENU_S=$(( $(date +%s) - T0 )); fi
  if [ -z "$FRAME_S" ] && printf '%s' "$L" | grep -q "DIAG t="; then FRAME_S=$(( $(date +%s) - T0 )); break; fi
  sleep 0.5
done
echo "COLD_BOOT_S=${BOOT_S:-none} COLD_MENU_S=${MENU_S:-none} COLD_FRAME_S=${FRAME_S:-none}"

for i in $(seq 1 60); do
  if hasq "GAME_BOOT"; then echo "BOOTED after $((i * 2))s"; break; fi
  if [ $((i % 3)) -eq 0 ] && adb shell dumpsys window 2>/dev/null | grep -q "ImmersiveModeConfirmation"; then
    echo "== dismissing immersive mode confirmation"
    adb shell input tap 854 402 || true
  fi
  sleep 2
done
# A cold emulator sometimes gives the first launch nothing at all: the app holds
# focus, logs nothing, and the whole play section is then a photograph of a
# screen that never started. One relaunch, recorded, before the run is called
# dead - if the app is actually broken the retry fails too and the run stays red.
if ! hasq "GAME_BOOT"; then
  echo "BOOT_RETRY the first launch logged nothing"
  adb shell am force-stop "$PKG" || true
  sleep 3
  restart_stream
  adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
  for i in $(seq 1 60); do
    if hasq "GAME_BOOT"; then echo "BOOTED_ON_RETRY after $((i * 2))s"; break; fi
    sleep 2
  done
fi
cat "$LCF" | grep -E "GAME_BOOT|BALL_READY" || echo "NO_BOOT_LOG"

# Wait for the first simulated frame (DIAG is logged from Update every 0.5 s).
FRAMES=0
for i in $(seq 1 60); do
  if hasq "DIAG t="; then FRAMES=1; echo "FIRST_FRAME after $((i * 2))s"; break; fi
  sleep 2
done
[ "$FRAMES" -eq 0 ] && echo "NO_FIRST_FRAME"
adb shell dumpsys window 2>/dev/null | grep -m2 -E "mCurrentFocus|mFocusedApp" || true
sleep 6

LAST=$(cat "$LCF" | grep "DIAG t=" | tail -1)
[ -z "$LAST" ] && LAST=$(cat "$LCF" | grep -m1 "GAME_BOOT")
SW=$(printf '%s' "$LAST" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\1/p')
SH=$(printf '%s' "$LAST" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\2/p')
SW=${SW:-1280}
SH=${SH:-720}
ensure_focus launch
echo "== screen ${SW}x${SH}"

# The controls: a floating joystick bottom left, an arc of plates around the
# right thumb, and the pause button in the top right corner. These are the
# positions the HUD lays out in Hud.cs (quoted at 720p and scaled by height).
# The design is quoted in pixels at 720p, so scale by SH/720 rather than by a
# fraction of the screen: 486 means 486 px at 720, not 0.486 of the height.
J_X=$((SH * 162 / 720)); J_Y=$((SH * 548 / 720)); JR=$((SH * 54 / 720))
SH_X=$((SW - SH * 130 / 720)); SH_Y=$((SH * 588 / 720))
PA_X=$((SW - SH * 288 / 720)); PA_Y=$((SH * 624 / 720))
SK_X=$((SW - SH * 248 / 720)); SK_Y=$((SH * 486 / 720))
P_X=$((SW - SH * 51 / 720))
P_Y=$((SH * 51 / 720))
echo "== joystick $J_X,$J_Y r=$JR shoot $SH_X,$SH_Y pass $PA_X,$PA_Y skill $SK_X,$SK_Y pause $P_X,$P_Y"

tap() { adb shell input swipe "$1" "$2" "$1" "$2" 110; }

# The live log is a stream that can lag the app by a second or two under load, and a
# fixed sleep after a tap sometimes read the file before the game had written the line:
# three menu checks failed that way on a build whose log had the line 2.7 seconds later.
# Every check that waits for a line the game writes waits for the line, not for a clock.
waitlog() {
  local pat=$1 secs=${2:-12} i=0
  while [ "$i" -lt "$secs" ]; do
    grep -q "$pat" "$LCF" 2>/dev/null && return 0
    sleep 1; i=$((i + 1))
  done
  return 1
}

# A screenshot taken on a fixed sleep loses the race whenever the game takes longer
# than that sleep to draw the screen. Three frames in the 23:58 run came out
# byte-identical to the kickoff frame because the pause card drew 0.7s after the shot,
# so the run had no picture of the pause card or of the settings screen at all.
# shot_after waits for a line the game writes AFTER the tap, then photographs.
shot_after() {
  local pat=$1 file=$2 secs=${3:-12} n0 now i=0
  n0=$(grep -c "$pat" "$LCF" 2>/dev/null || true); n0=${n0:-0}
  while [ "$i" -lt $((secs * 4)) ]; do
    now=$(grep -c "$pat" "$LCF" 2>/dev/null || true); now=${now:-0}
    if [ "$now" -gt "$n0" ]; then
      sleep 1
      adb exec-out screencap -p > "$file"
      echo "SHOT_AFTER $pat -> $file"
      return 0
    fi
    sleep 0.25; i=$((i + 1))
  done
  adb exec-out screencap -p > "$file"
  echo "SHOT_TIMEOUT $pat -> $file"
  return 1
}

# Menu controls are tapped at the centre of the rect the game logged, not at a
# fraction of the screen remembered from an earlier build. The old fractions were
# right for one layout: when the menu rows were restacked the run tapped empty card
# and reported ten broken checks against a game that was fine. The rect comes from
# the last MENU_RECT line for that id, so a moved row is followed automatically.
tap_rect() {
  local id=$1 line x y w h
  line=$(grep "MENU_RECT" "$LCF" 2>/dev/null | grep " id=$id " | tail -1)
  if [ -z "$line" ]; then echo "NO_RECT $id"; return 1; fi
  x=$(printf '%s' "$line" | sed -n 's/.* x=\([0-9]*\).*/\1/p')
  y=$(printf '%s' "$line" | sed -n 's/.* y=\([0-9]*\).*/\1/p')
  w=$(printf '%s' "$line" | sed -n 's/.* w=\([0-9]*\).*/\1/p')
  h=$(printf '%s' "$line" | sed -n 's/.* h=\([0-9]*\).*/\1/p')
  echo "TAP_RECT $id $((x + w / 2)),$((y + h / 2))"
  tap $((x + w / 2)) $((y + h / 2))
}
steer() { adb shell input swipe "$J_X" "$J_Y" $((J_X + $1)) $((J_Y - $2)) "$3"; }
# Aiming is a drag on the pitch: from the middle of the frame toward a corner,
# released. dx/dy are percent of the screen, so drag_aim 14 10 is right and high.
drag_aim() { adb shell input swipe $((SW * 50 / 100)) $((SH * 58 / 100)) $((SW * (50 + $1) / 100)) $((SH * (58 - $2) / 100)) 450; }

echo "== start screen"
ensure_focus start_screen
adb exec-out screencap -p > frames/00_start.png
grep -q "MATCH_START" <(cat "$LCF") && echo "MATCH_ALREADY_STARTED" || echo "START_SCREEN_SHOWN"
# "the match had not started" is not the same claim as "the start screen drew", and a black
# screen satisfies the first. The menu logs its own rects, so the screen is proven by its
# rect being in the log.
hasq "MENU_RECT where=start " && echo "START_SCREEN_DRAWN" || echo "START_SCREEN_MISSING"
# PLAY opens the mode menu now, so the match starts on the first mode entry
# rather than on the PLAY tap. The coordinates are ModeRect(0) from Hud.cs.
tap $((SW / 2)) $((SH / 2))
sleep 1
adb exec-out screencap -p > frames/00b_modes.png
hasq "PROGRESS_LOADED" && echo "PROGRESS_READ" || echo "PROGRESS_NOT_READ"

# The settings screen is reachable from the mode menu as well as from the pause card, and
# the front-end entry had never been photographed at all. Back from here returns to the
# start screen, so the centre tap opens the mode menu again.
tap_rect msettings
shot_after "MENU_RECT where=settings " frames/00e_settings_main.png 25
tap_rect sback
sleep 1
adb exec-out screencap -p > frames/00f_back_to_start.png
tap $((SW / 2)) $((SH / 2))
sleep 1

# The tournament has to explain itself, so the run photographs the screen that
# does the explaining and asserts it drew: a mode nobody understands is a broken
# mode whatever the ladder behind it does.
tap_rect tournament
sleep 1
adb exec-out screencap -p > frames/00c_tournament.png
waitlog "TOURNAMENT_SCREEN" 10 && echo "TOURNAMENT_SHOWN" || echo "TOURNAMENT_NOT_SHOWN"
tap_rect tback
sleep 1
adb exec-out screencap -p > frames/00d_modes_again.png
tap_rect quick
sleep 2
waitlog "MATCH_START" 12 && echo "MATCH_STARTED_ON_TAP" || echo "MATCH_DID_NOT_START"
waitlog "MODE_START mode=quick" 12 && echo "MODE_QUICK_ENTERED" || echo "MODE_NOT_ENTERED"
adb exec-out screencap -p > frames/01_kickoff.png
cat "$LCF" | grep -E "UI_TEX|UI_FONT" || echo "NO_UI_ASSET_LOG"

# The stick in four directions, one after another, each held long enough for the
# one-a-second MIXAMO_ANIM line to land. The proof that the control is fixed is not
# that the man moved, it is that he moved the way the stick pointed: each direction
# prints the dot product of the world direction the stick produced and the direction
# he actually travelled in the last second. A reversed axis reads as a negative dot,
# so this is machine-checkable and does not need anyone's eye.
echo "== screen record"
adb shell screenrecord --time-limit 16 --bit-rate 3000000 /sdcard/turn.mp4 >/dev/null 2>&1 &
SRPID=$!

echo "== stick sweep"
: > frames/stick.txt
# Dragged well past the stick's 54 px radius, not just to it. input swipe interpolates
# the whole drag across its duration, so a 54 px drag only reaches full deflection at the
# very last event and the log never sees the stick pushed: the sweep has been measuring
# third-of-the-way pushes at 0.35 and 0.65. Dragging to two and a half radii saturates the
# stick once the finger crosses the radius, which is a second into the swipe, and it stays
# there for the rest of it. A parameter, not new logic.
JR=$((SW * 135 / 1280))
for DIR in up down left right; do
  case $DIR in
    up)    X2=$J_X; Y2=$((J_Y - JR)) ;;
    down)  X2=$J_X; Y2=$((J_Y + JR)) ;;
    left)  X2=$((J_X - JR)); Y2=$J_Y ;;
    right) X2=$((J_X + JR)); Y2=$J_Y ;;
  esac
  # The gesture runs in the foreground, and the measurement is the DISPLACEMENT across
  # the seconds the stick was actually pushed, not the one-second delta of a single
  # line. A single line taken near the start of a push carries the previous second's
  # travel with the new direction, which reads as a mirrored control when nothing is
  # mirrored: up came back -0.32 while every move= on those lines was correct.
  # The window is keyed to THIS push: the line count is taken before the gesture and
  # only lines logged after it are read, so a push can never see the previous push's
  # lines. Two different pushes came back byte for byte identical under a shared window.
  #
  # The displacement is measured from the first line of the window to the last, not
  # between lines whose stick is already pushed: the floating joystick ramps from centre
  # to full deflection over the swipe, so the stick only reads as pushed near the end and
  # a filter on it threw away the start of the very movement being measured.
  N0=$(grep -c 'MIXAMO_ANIM side=home' "$LCF" 2>/dev/null || echo 0)
  adb shell input swipe "$J_X" "$J_Y" "$X2" "$Y2" 2600
  sleep 0.8
  SAMPLE=$(tail -n +$((N0 + 1)) "$LCF" | grep 'MIXAMO_ANIM side=home' | awk '
    { mv=""; ps=""; st=""; fd="";
      for (i=1;i<=NF;i++) {
        if ($i ~ /^move=/) mv=substr($i,6);
        if ($i ~ /^pos=/) ps=substr($i,5);
        if ($i ~ /^stick=/) st=substr($i,7);
        if ($i ~ /^faceDeg=/) fd=substr($i,9) }
      if (ps=="") next;
      split(ps,p2,",");
      if (n==0) { x0=p2[1]; z0=p2[2] }
      n++; x1=p2[1]; z1=p2[2];
      split(st,s,",");
      sm=sqrt(s[1]*s[1]+s[2]*s[2]);
      if (sm>bestStick && mv!="") { bestStick=sm; split(mv,m2,","); mx=m2[1]; mz=m2[2]; bfd=fd } }
    END {
      if (n < 2 || bestStick < 0.3) { print "nomove -1 -1 -1"; exit }
      dx=x1-x0; dz=z1-z0; d=sqrt(dx*dx+dz*dz);
      if (d < 0.05) { print "nomove -1 -1 -1"; exit }
      m=sqrt(mx*mx+mz*mz); if (m < 0.05) { print "nomove -1 -1 -1"; exit }
      dot=(mx*dx+mz*dz)/(m*d);
      dltDeg=atan2(dx,dz)*180/3.14159265;
      diff=bfd-dltDeg; while (diff>180) diff-=360; while (diff<-180) diff+=360; if (diff<0) diff=-diff;
      printf "%.2f %.0f %.0f %.0f\n", dot, bfd, dltDeg, diff }')
  DOT=$(printf '%s' "$SAMPLE" | awk '{print $1}')
  FACE_DIFF=$(printf '%s' "$SAMPLE" | awk '{print ($4=="")?-1:$4}')
  echo "dir=$DIR dot=$DOT faceDiff=$FACE_DIFF sample=$SAMPLE" >> frames/stick.txt
  sleep 1.2
  echo "STICK_TEST dir=$DIR dot=$DOT faceDiff=$FACE_DIFF sample=$SAMPLE"
done
wait $SRPID 2>/dev/null || true
adb pull /sdcard/turn.mp4 frames/turn.mp4 >/dev/null 2>&1
if [ -s frames/turn.mp4 ]; then
  echo "SCREENRECORD bytes=$(stat -c %s frames/turn.mp4)"
else
  echo "SCREENRECORD_FAILED the emulator produced no file"
fi
adb shell rm -f /sdcard/turn.mp4 >/dev/null 2>&1 || true

# Socks A/B from one build: the kit pass is judged from two frames taken a
# second apart in the same camera, so the only thing that differs is the socks.
# X is a debug toggle in PlayerVisual; the marker is the proof it ran, because
# two identical pictures would otherwise pass as a comparison.
# The pause menu has to be able to reach the settings screen. Tapping SETTINGS used to
# set the screen while the game stayed paused, and the paused branch drew the pause menu
# regardless, so the button did nothing. Two frames and a log marker say whether it opens
# and whether BACK returns to the pause menu rather than to the main menu.
echo "== pause to settings"
adb shell input tap "$P_X" "$P_Y"
shot_after "MENU_RECT where=pause " frames/13_pause_before_settings.png
# Aimed from the rects in Hud.cs, not guessed. PauseSettingsRect is
# (w/2 - 0.22h, 0.675h, 0.21h, 0.09h), so its centre is (w/2 - 0.115h, 0.72h); BackRect
# is (w/2 - bw/2, 0.83h, bw, 0.09h), centre (w/2, 0.875h). The first attempt guessed and
# landed on the pause card and then on EXIT, which quit the app and took the rest of the
# run's pause and skill sections down with it.
tap_rect psettings
shot_after "MENU_RECT where=settings " frames/14_settings_from_pause.png 25
tap_rect sback
shot_after "MENU_RECT where=pause " frames/15_back_from_settings.png
adb shell input tap "$P_X" "$P_Y"
sleep 1

echo "== socks A/B"
# 01_kickoff is the shipped look. X builds and shows the socks, 01b is that
# frame, and the realised world size of the geometry is printed so a frame that
# disagrees with the intent has a number next to it.
adb shell input keyevent 52
sleep 0.8
adb exec-out screencap -p > frames/01b_kickoff_socks.png
hasq "SOCKS_STATE on=True" && echo "SOCKS_ON_SHOWN" || echo "SOCKS_TOGGLE_FAILED"
cat "$LCF" | grep -oE "SOCKS_SIZE [rl] tube=[0-9.,]+" | head -2
adb shell input keyevent 52
sleep 0.5

# What the player is actually hearing and what the light is actually doing:
# the checks below read these lines out of this log, and a marker that is only
# in logcat is a marker the check cannot see.
echo "== audio and light state"
cat "$LCF" | grep -oE "SFX_MUSIC on=[A-Za-z]+" | sort -u
cat "$LCF" | grep -oE "SHADOW_ON shader=[^ ]*" | head -1
cat "$LCF" | grep -oE "vol=[0-9.]+ crowd=[A-Za-z]+ music=[A-Za-z]+" | tail -1

echo "== pause screen"
tap "$P_X" "$P_Y"
shot_after "MATCH_PAUSE paused=True" frames/02b_pause.png 30
waitlog "MATCH_PAUSE paused=True" 10 && echo "PAUSE_SHOWN" || echo "PAUSE_FAILED"
cat "$LCF" | grep -o "PAUSE_MENU items=[a-z,]*" | tail -1
tap_rect resume
sleep 1
waitlog "MATCH_PAUSE paused=False" 10 && echo "RESUMED" || echo "RESUME_FAILED"

echo "== skill button"
tap "$SK_X" "$SK_Y"
sleep 1
adb exec-out screencap -p > frames/02_skill.png
hasq "SKILL dash" && echo "SKILL_SHOWN" || echo "SKILL_FAILED"

# A short clip of the player running, so the motion itself can be judged and not
# just a still. Best effort: some emulator images have no working encoder.
echo "== motion clip"
adb shell screenrecord --time-limit 8 --bit-rate 2500000 --size 1280x720 /sdcard/play.mp4 &
REC=$!
sleep 1
steer $((JR * 3 / 4)) 0 2500
steer $((-JR * 3 / 4)) 0 2500
wait $REC 2>/dev/null || true
adb pull /sdcard/play.mp4 frames/play.mp4 >/dev/null 2>&1 && echo "VIDEO_CAPTURED" || echo "NO_VIDEO"

echo "== goal watcher"
# The play loop photographs a goal only when its own shot lands, and a goal that
# arrives any other way was photographed by nothing. This watches the log for
# every goal and takes a frame within a few hundred milliseconds of it, which is
# the only way the flash can be shown rather than asserted.
( SEEN=$(cat "$LCF" | grep -c "GOAL scorer=")
  for i in $(seq 1 900); do
    NOW=$(cat "$LCF" | grep -c "GOAL scorer=")
    if [ "$NOW" -gt "$SEEN" ]; then
      adb exec-out screencap -p > "frames/04_goal_watch_$NOW.png" 2>/dev/null
      adb exec-out screencap -p > "frames/04_goal_watch_${NOW}b.png" 2>/dev/null
      SEEN=$NOW
    fi
    sleep 0.25
  done ) &
WATCHER=$!
GOALS_BEFORE=$(cat "$LCF" | grep -c "GOAL scorer=")

echo "== broadcast frames"
# A frame every three seconds through the match, each paired with the DIAG line
# that was current when it was taken, so the frame at the highest and the lowest
# tracking position and the frame with the ball at each end are found rather than
# guessed at. The camera is a framing question, and a framing question is answered
# by looking at the extremes.
( for i in $(seq -w 1 20); do
    adb exec-out screencap -p > "frames/bc_${i}.png" 2>/dev/null
    cat "$LCF" | grep "DIAG t=" | tail -1 > "frames/bc_${i}.txt"
    sleep 3
  done ) &
BCPID=$!

echo "== play towards the ball and shoot"
SCORED=0
PLAYER_GOAL=0
for i in $(seq 1 70); do
  LAST=$(cat "$LCF" | grep "DIAG t=" | tail -1)
  BX=$(printf '%s' "$LAST" | sed -n 's/.*ball=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\1/p')
  BZ=$(printf '%s' "$LAST" | sed -n 's/.*ball=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\3/p')
  PX=$(printf '%s' "$LAST" | sed -n 's/.*player=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\1/p')
  PZ=$(printf '%s' "$LAST" | sed -n 's/.*player=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\3/p')
  BX=${BX:-0}; BZ=${BZ:-0}; PX=${PX:--2.6}; PZ=${PZ:-0}
  GAP=$(awk -v bx="$BX" -v bz="$BZ" -v px="$PX" -v pz="$PZ" 'BEGIN{dx=bx-px; dz=bz-pz; printf "%.2f", sqrt(dx*dx+dz*dz)}')
  echo "-- step $i ball=($BX,$BZ) player=($PX,$PZ) gap=$GAP"
  if awk -v g="$GAP" -v b="$BX" -v p="$PX" 'BEGIN{exit !(g < 1.7 && p < b + 0.3 && b > -1)}'; then
    echo "-- in reach and behind the ball: shooting"
    tap "$SH_X" "$SH_Y"
    adb exec-out screencap -p > "frames/03_shot_${i}_1.png"
    tap "$SH_X" "$SH_Y"
    sleep 0.3
    adb exec-out screencap -p > "frames/03_shot_${i}_2.png"
    adb exec-out screencap -p > "frames/03_shot_${i}_3.png"
    if hasq "GOAL scorer=player lastTouch=player"; then
      PLAYER_GOAL=1
      echo "PLAYER_GOAL_ON_STEP=$i"
      adb exec-out screencap -p > frames/04_goal.png
      # The goal phase lasts 4 s before kickoff, so the net evidence shot is taken
      # inside it: a frame of the ball actually held by the net.
      sleep 0.7
      adb exec-out screencap -p > frames/04b_net.png
      REST=0
      REST_BASE=$(cat "$LCF" | grep -c "BALL_RESTED_IN_NET")
      for w in $(seq 1 6); do
        NOW=$(cat "$LCF" | grep -c "BALL_RESTED_IN_NET")
        if [ "$NOW" -gt "$REST_BASE" ]; then REST=1; break; fi
        sleep 0.4
      done
      echo "REST_AFTER_PLAYER_GOAL=$REST"
      adb exec-out screencap -p > frames/05_ball_in_net.png
      break
    fi
  elif awk -v g="$GAP" -v b="$BX" 'BEGIN{exit !(g < 1.4 && b <= -4)}'; then
    echo "-- own half: clearing it"
    tap "$PA_X" "$PA_Y"
    sleep 0.4
    tap "$SH_X" "$SH_Y"
    sleep 0.4
  elif awk -v g="$GAP" 'BEGIN{exit !(g < 3.0 && g > 1.8)}'; then
    echo "-- closing down with the skill burst"
    tap "$SK_X" "$SK_Y"
    sleep 0.3
  else
    MS=$(awk -v g="$GAP" 'BEGIN{ms=int(g/4.0*1000); if(ms>520)ms=520; if(ms<200)ms=200; print ms}')
    DX=$(awk -v b="$BX" -v p="$PX" 'BEGIN{d=b-p; if(d>0.5)print 1; else if(d<-0.5)print -1; else print 0}')
    DZ=$(awk -v b="$BZ" -v p="$PZ" 'BEGIN{d=b-p; if(d>0.5)print 1; else if(d<-0.5)print -1; else print 0}')
    steer $((DX * JR * 3 / 4)) $((DZ * JR * 3 / 4)) "$MS"
    sleep 0.1
  fi
done
if hasq "GOAL scorer=player"; then SCORED=1; fi
GOALS_AFTER=$(cat "$LCF" | grep -c "GOAL scorer=")
GOALS_IN_WINDOW=$((GOALS_AFTER - GOALS_BEFORE))
kill $WATCHER 2>/dev/null || true
kill $BCPID 2>/dev/null || true
echo "BC_FRAMES=$(ls frames/bc_*.png 2>/dev/null | wc -l)"
GOALWATCH=$(ls frames/04_goal_watch_*.png 2>/dev/null | wc -l)
echo "GOAL_FRAMES=$GOALWATCH GOALS_IN_WINDOW=$GOALS_IN_WINDOW"

echo "== final frames"
adb exec-out screencap -p > frames/06_final.png

# The shootout, entered the way he will enter it: PLAY, then the third pill.
# Two penalties are taken on purpose - the first straight down the middle, the
# second at a corner - because that pair is the whole claim: the keeper covers
# the middle and cannot reach a corner. One frame each, plus the keeper's own z
# before and after the strike, which no line describing intent can satisfy.
echo "== shootout"
adb shell am force-stop "$PKG" || true
sleep 2
adb logcat -c || true
T2=$(date +%s)
BOOT_BASE=$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
for i in $(seq 1 60); do
  hasq "DIAG t=" && break
  sleep 1
done
echo "SECOND_LAUNCH_FRAME_S=$(( $(date +%s) - T2 ))"
ensure_focus shootout
tap $((SW / 2)) $((SH / 2))
sleep 1
tap_rect shootout
sleep 2
# The live log copy lags the app, sometimes by a couple of seconds and once by
# minutes. Reading it once here failed a shootout that had already started and
# was already in the file two seconds later, so wait for the marker instead of
# taking one look at it.
for i in $(seq 1 30); do hasq "MODE_START mode=shootout" && break; sleep 1; done
waitlog "MODE_START mode=shootout" 12 && echo "SHOOTOUT_MODE_ENTERED" || echo "SHOOTOUT_MODE_NOT_ENTERED"
for i in $(seq 1 30); do hasq "SHOOTOUT_START" && break; sleep 1; done
hasq "SHOOTOUT_START" && echo "SHOOTOUT_STARTED" || echo "SHOOTOUT_DID_NOT_START"
adb exec-out screencap -p > frames/20_shootout_aim.png

so_aim() {
  for i in $(seq 1 80); do
    [ "$(cat "$LCF" | grep -c 'SHOOTOUT_AIM')" -ge "$1" ] && return 0
    sleep 0.5
  done
  return 1
}

so_aim 1
echo "-- penalty 1: down the middle, no aim"
# Liveness across the impact, not the absence of a crash. The freeze that ate
# two runs tonight left a process that was alive, focused and drawing nothing:
# no crash, no ANR, no dialog. The only thing that was missing was frames, so
# frames are what is counted, from the strike across the moment the ball
# reaches the keeper.
ALIVE0=$(cat "$LCF" | grep -c "DIAG t=")
tap "$SH_X" "$SH_Y"
adb exec-out screencap -p > frames/21_shootout_centre_strike.png
sleep 0.4
ALIVE1=$(cat "$LCF" | grep -c "DIAG t=")
echo "ALIVE_AFTER_IMPACT_1=$((ALIVE1 - ALIVE0))"
sleep 0.35
adb exec-out screencap -p > frames/21b_keeper_centre.png
sleep 3
adb exec-out screencap -p > frames/22_shootout_centre_result.png

so_aim 2
echo "-- penalty 2: a drag to the right corner, released to shoot"
drag_aim 26 9
sleep 0.5
cat "$LCF" | grep "SHOOTOUT_SHOT aim=" | tail -1 > frames/aim_drag_right.txt
cat frames/aim_drag_right.txt
ALIVE2=$(cat "$LCF" | grep -c "DIAG t=")
adb exec-out screencap -p > frames/23_shootout_corner_strike.png
# A second capture straight after the first: the screencap itself takes about a third of
# a second, which lands inside the dive, and a dive that is only described in a log line is
# a dive nobody has seen.
adb exec-out screencap -p > frames/23c_keeper_dive.png
sleep 0.4
ALIVE3=$(cat "$LCF" | grep -c "DIAG t=")
echo "ALIVE_AFTER_IMPACT_2=$((ALIVE3 - ALIVE2))"
sleep 0.35
adb exec-out screencap -p > frames/23b_keeper_corner.png
sleep 3
adb exec-out screencap -p > frames/24_shootout_corner_result.png

# A shootout can need more than six kicks from him: five each and then sudden
# death, and his kicks are the ones that need a tap. Six was a number that made
# the run look finished while the game was still waiting for him to take the
# seventh.
n=3
while [ "$n" -le 16 ]; do
  hasq "SHOOTOUT_END" && break
  so_aim "$n" || break
  if [ $((n % 2)) -eq 1 ]; then drag_aim -26 8; else drag_aim 26 8; fi
  sleep 2.5
  n=$((n + 1))
done
for i in $(seq 1 60); do
  hasq "SHOOTOUT_END" && break
  sleep 2
done
adb exec-out screencap -p > frames/25_shootout_end.png
cat "$LCF" | grep -E "SHOOTOUT_|KEEPER_MOVED|DIVE_FRAME" > frames/shootout.txt || true
cat "$LCF" | grep -m1 "PROGRESS_LOADED" || echo "NO_PROGRESS_LINE"
cat "$LCF" | grep -m1 "SHOOTOUT_END" || echo "NO_SHOOTOUT_END"
echo "-- shootout log --"
head -50 frames/shootout.txt || true
MOVES=$(cat "$LCF" | grep -c "KEEPER_MOVED")
DIVES=$(cat "$LCF" | grep "KEEPER_MOVED" | grep -vc "dz=0.00")
CENTRE=$(cat "$LCF" | grep -m1 "SHOOTOUT_RESULT by=player" | grep -o "goal=[01]")
CORNER_LINE=$(cat "$LCF" | grep "SHOOTOUT_RESULT by=player" | sed -n '2p')
CORNER_WIDE=$(printf '%s' "$CORNER_LINE" | grep -o "wide=[A-Za-z]*")
CORNER=$(printf '%s' "$CORNER_LINE" | grep -o "goal=[01]")
echo "KEEPER_MOVES=$MOVES KEEPER_DIVES=$DIVES"
# How far he actually went, not whether a velocity was written to him. Penalty
# one is the middle and penalty three is the corner, so the pair says whether he
# is reading the ball or moving on a timer.
KM=$(cat "$LCF" | grep -oE "KEEPER_FINAL dz=[-0-9.]+ target=[-0-9.]+")
DZMID=$(printf '%s\n' "$KM" | sed -n '1p' | sed -n 's/.*dz=\([-0-9.]*\).*/\1/p')
DZCOR=$(printf '%s\n' "$KM" | sed -n '3p' | sed -n 's/.*dz=\([-0-9.]*\).*/\1/p')
DZMAX=$(printf '%s\n' "$KM" | sed -n 's/.*dz=\([-0-9.]*\).*/\1/p' | tr -d '-' | sort -g | tail -1)
echo "KEEPER_FINALS=$(printf '%s\n' "$KM" | tr '\n' ' ')"
echo "KEEPER_DZ_MIDDLE=${DZMID:-none} KEEPER_DZ_CORNER=${DZCOR:-none} KEEPER_DZ_MAX=${DZMAX:-none}"
echo "PENALTY1_$CENTRE"
echo "PENALTY2_$CORNER"
echo "PENALTY2_WIDE_$CORNER_WIDE"

# The ball-pinch test: two men driven straight at the ball from opposite sides,
# which is the situation that used to leave it wedged between them.
echo "== ball pinch test"
adb shell am force-stop "$PKG" || true
sleep 2
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "activity: $ACT"
adb logcat -c || true
adb shell am start -n "$ACT" --ez wedgetest true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
for i in $(seq 1 20); do
  if hasq "WEDGE_TEST_START"; then echo "WEDGE_STARTED after $((i * 2))s"; break; fi
  sleep 2
done
sleep 1
adb exec-out screencap -p > frames/07_wedge_mid.png
sleep 5
adb exec-out screencap -p > frames/08_wedge_end.png
cat "$LCF" | grep -E "WEDGE_" > frames/wedge.txt || true
echo "-- wedge log --"
cat frames/wedge.txt || true

# The corner test: two players press the ball into the corner where the goal
# line meets the side wall, the one place a sideways pinch escape cannot help.
echo "== corner pinch test"
adb shell am force-stop "$PKG" || true
sleep 2
adb logcat -c || true
adb shell am start -n "$ACT" --ez cornertest true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
for i in $(seq 1 20); do
  if hasq "CORNER_TEST_START"; then echo "CORNER_STARTED after $((i * 2))s"; break; fi
  sleep 2
done
sleep 1
adb exec-out screencap -p > frames/09_corner_mid.png
for i in $(seq 1 10); do
  if hasq "CORNER_TEST_RESULT"; then break; fi
  sleep 1
done
# Wait for the first close angle rather than capturing the moment the result is
# logged: the pressers step back in between, and a frame taken during that is a
# picture of two players walking away.
for i in $(seq 1 8); do
  if hasq "CORNER_CLOSEUP view=A_inside"; then break; fi
  sleep 1
done
adb exec-out screencap -p > frames/10_corner_end.png
# The test holds two close angles on the pocket after the result, so the frames
# show the ball resting against the net rather than only approaching it.
for i in $(seq 1 8); do
  if hasq "CORNER_CLOSEUP view=B_outside"; then break; fi
  sleep 1
done
adb exec-out screencap -p > frames/11_corner_close.png
for i in $(seq 1 8); do
  if hasq "CORNER_CLOSEUP view=C_topdown"; then break; fi
  sleep 1
done
adb exec-out screencap -p > frames/12_corner_top.png
for i in $(seq 1 6); do
  if hasq "CORNER_TEST_DONE"; then break; fi
  sleep 1
done
cat "$LCF" | grep -E "CORNER_" > frames/corner.txt || true
echo "-- corner log --"
cat frames/corner.txt || true

# The robot tester: it plays through the same Controls a thumb uses and watches
# for the states that make a game feel broken. Run twice on the same APK, once
# with the pinch fix and once without, so the watchdog has to catch the original
# bug before the fix can be called proven.
robot_run() {
  local tag="$1"; shift
  echo "== robot soak $tag"
  adb shell am force-stop "$PKG" || true
  sleep 2
  adb logcat -c || true
  adb shell am start -n "$ACT" "$@" || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
  for i in $(seq 1 15); do
    if hasq "ROBOT_START"; then echo "ROBOT_STARTED $tag after $((i * 2))s"; break; fi
    sleep 2
  done
  sleep 160
  cat "$LCF" | grep -E "ROBOT_|STUCK_|PLAYER_OUT_OF_CAGE|BALL_OUT_OF_CAGE" > "frames/robot_$tag.txt" || true
  echo "-- robot $tag --"
  cat "frames/robot_$tag.txt" || true
}

robot_run on --ez robot true
robot_run off --ez robot true --ez nopinchfix true

# The recent-apps card is the second place a person sees the app's name and icon,
# and it reads the same label as the launcher, so it is worth a frame: an app whose
# drawer entry and card disagree is the same class of fault as a dead button.
echo "== recents"
adb shell input keyevent KEYCODE_APP_SWITCH || true
sleep 3
adb exec-out screencap -p > frames/00b_recents.png
adb shell uiautomator dump /sdcard/ui2.xml >/dev/null 2>&1 || true
adb shell cat /sdcard/ui2.xml 2>/dev/null > frames/recents_ui.xml || true
echo "RECENTS_LABEL_HITS=$(grep -c -F "$APP_LABEL" frames/recents_ui.xml 2>/dev/null || echo 0)"
adb shell input keyevent KEYCODE_HOME || true
sleep 1

echo "== rotation state"
adb shell dumpsys input | grep -i "SurfaceOrientation" | head -3 || true
cp "$LCF" logcat.txt
echo "== log evidence"
grep -E "GAME_BOOT|SHOT|PASS|SKILL|TOUCH|GOAL|BALL_RESTED_IN_NET|DIAG_NET|SIGNING|PITCH_RGB|PLAYER_PX|MIXAMO_ANIM" logcat.txt | tail -40 || true
echo "== last diag"
grep "DIAG t=" logcat.txt | tail -3 || true
echo "== diag ball path"
grep "DIAG t=" logcat.txt | sed -n 's/.*ball=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\1 \2 \3/p' | awk 'NR%4==1' | head -40 || true
echo "== counts"
echo "player_goals=$(grep -c 'GOAL scorer=player lastTouch=player' logcat.txt) player_shots=$(grep -c 'SHOT by=player' logcat.txt) player_passes=$(grep -c 'PASS by=player' logcat.txt) player_skills=$(grep -c 'SKILL dash' logcat.txt) opponent_shots=$(grep -c 'SHOT by=opponent' logcat.txt) opponent_passes=$(grep -c 'PASS by=opponent' logcat.txt) goals=$(grep -c 'GOAL ' logcat.txt) rested=$(grep -c 'BALL_RESTED_IN_NET' logcat.txt)"
echo "== files"
ls -la frames/ | head -20 || true
echo "SCORED=$SCORED"
echo "PLAYER_GOAL=$PLAYER_GOAL"

# A run whose frames are the launcher is not evidence, so it does not pass
# quietly. Focus is asserted at the start of the play section and again before
# the first capture; if it was never recovered, this fails the job.
# A run is green only if the things that matter actually ran. Every check that
# is skipped because its precondition never happened fails, because green has to
# mean the artefact was exercised - not that the checks which happened to run
# were happy. The 4:12pm run passed with four byte-identical pictures of the
# Android home screen and NO_FIRST_FRAME, MATCH_DID_NOT_START, PAUSE_FAILED and
# RESUME_FAILED all in the log.
# Let tee flush what the script has already printed before reading it back.
sleep 2
echo "== brown floor comparison"
# The floor is the most visible change in the picture and it was not his idea, so it
# is shown rather than argued: the same kickoff, the same camera, once with the navy
# floor and once with the brown one it replaced. Everything else is identical, which
# is the only thing that makes the pair worth looking at.
adb shell am force-stop "$PKG" || true
sleep 2
adb shell am start -n "$ACT" --ez brownfloor true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
for i in $(seq 1 60); do [ "$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)" -gt "${BOOT_BASE:-0}" ] && break; sleep 1; done
ensure_focus brown_floor
tap $((SW / 2)) $((SH / 2))
sleep 1
tap_rect quick
sleep 2
adb exec-out screencap -p > frames/01_kickoff_brown.png
cat "$LCF" | grep "FLOOR variant=" | tail -1
adb shell am force-stop "$PKG" || true

# The bisect: four launches, each hiding one candidate, photographed at the centre of
# the pitch. The halfway line reads as several parallel strands and the count says there
# is one line, so the answer is which object is putting them there. One build, four
# shots, no guessing.
echo "== centre line bisect"
for H in LineHalf CourtPanel CentreRing Court floor; do
  adb shell am force-stop "$PKG" || true
  sleep 2
  adb shell am start -n "$ACT" --es hide "$H" >/dev/null 2>&1 || true
  for i in $(seq 1 40); do hasq "HIDE prefix=$H" && break; sleep 1; done
  # The app boots to the menu, so the pitch has to be entered before it can be
  # photographed: the first attempt took five pictures of the start screen.
  sleep 2
  tap $((SW / 2)) $((SH / 2))
  sleep 1
  tap_rect quick
  waitlog "MATCH_START" 15
  sleep 3
  adb exec-out screencap -p > "frames/bisect_$H.png"
  cat "$LCF" | grep -o "HIDE prefix=$H hidden=[0-9]*" | tail -1
done
adb shell am force-stop "$PKG" || true

# The menu backdrop plate: the cage with no HUD and no men, photographed once so the
# still behind the menus is a clean render rather than a frame with the scoreboard and
# the players baked into it. The hook only decides what is in front of the camera.
echo "== menu plate"
adb shell am force-stop "$PKG" || true
sleep 2
adb shell am start -n "$ACT" --ez menuart true || true
waitlog "MENU_PLATE" 40
# The ring's texture is loaded by a coroutine after the scene is built, and the plate is
# a picture of that scene: wait for the ring to be reported before taking it.
waitlog "ENV_RING" 20
sleep 2
adb exec-out screencap -p > frames/26_menu_plate.png
cat "$LCF" | grep -o "MENU_PLATE hud=[A-Za-z]* hidden=[0-9]*" | tail -1
adb shell am force-stop "$PKG" || true

# The abandon-the-run confirmation, photographed. It is the one screen a player only
# meets when he is about to lose a tournament, so it is reached the way he reaches it:
# start a tournament round, pause, tap NEW GAME. A dialog nobody has looked at is a
# dialog that can ship with a split word on it.
echo "== tournament round two"
# The ladder draws a different screen once a round is behind you and nobody had
# photographed it. Same shape as quickfulltime: the extra is the only thing that opens the
# game at round two, and it changes nothing without it.
adb shell am force-stop "$PKG" || true
sleep 2
BOOT_BASE=$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)
adb shell am start -n "$ACT" --ez round2 true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
for i in $(seq 1 60); do [ "$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)" -gt "${BOOT_BASE:-0}" ] && break; sleep 1; done
ensure_focus tournament_round2
tap $((SW / 2)) $((SH / 2))
sleep 1
tap_rect tournament
shot_after "MENU_RECT where=tournament " frames/00g_tournament_round2.png 25
cat "$LCF" | grep -o "TOURNAMENT_SCREEN rounds=[0-9]* round=[0-9]* best=[0-9]*" | tail -1
adb shell am force-stop "$PKG" || true

echo "== abandon confirmation"
adb shell am force-stop "$PKG" || true
sleep 2
BOOT_BASE=$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || true
for i in $(seq 1 60); do [ "$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)" -gt "${BOOT_BASE:-0}" ] && break; sleep 1; done
ensure_focus confirm_dialog
tap $((SW / 2)) $((SH / 2))
sleep 1
tap_rect tournament
sleep 1
tap_rect tplay
for i in $(seq 1 30); do hasq "MATCH_START" && break; sleep 1; done
sleep 1
tap "$P_X" "$P_Y"
sleep 1
tap_rect newgame
shot_after "MENU_RECT where=confirm" frames/18_confirm.png 25
hasq "MENU_RECT where=confirm" && echo "CONFIRM_SHOWN" || echo "CONFIRM_NOT_SHOWN"
tap_rect confirmno
sleep 1
adb exec-out screencap -p > frames/19_confirm_back.png
adb shell am force-stop "$PKG" || true

# The full-time panel, photographed. quickfulltime ends the match two seconds in so the
# panel is reachable inside a run rather than after two minutes. What the frame has to
# show: two labelled scores that do not collide, an Arabic title and button, and no
# control layer underneath, because the stick, the knob and the plates are gone on that
# screen rather than dimmed behind it.
echo "== full time panel"
sleep 2
BOOT_BASE=$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)
adb shell am start -n "$ACT" --ez quickfulltime true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
for i in $(seq 1 60); do [ "$(grep -c "GAME_BOOT" "$LCF" 2>/dev/null || echo 0)" -gt "${BOOT_BASE:-0}" ] && break; sleep 1; done
ensure_focus fulltime_panel
tap $((SW / 2)) $((SH / 2))
sleep 1
tap_rect quick
for i in $(seq 1 40); do hasq 'phase=fulltime' && break; sleep 1; done
sleep 2
adb exec-out screencap -p > frames/16_fulltime.png
echo "FULLTIME_PANEL seen=$(cat "$LCF" | grep -c 'phase=fulltime')"
echo "FULLTIME_AUTORESTART count=$(cat "$LCF" | grep -c 'MATCH_RESTART')"
# PLAY AGAIN is the only way out of the result screen and it had no handler at all: the
# match used to restart itself six seconds later, which he confirmed from the other side
# by saying it came back on its own. The button is tapped at the rect the game logged,
# and the match has to be back in play with a fresh clock, not still sitting on the panel.
BEFORE_PLAY=$(cat "$LCF" | grep -c 'MATCH_START')
tap_rect playagain
for i in $(seq 1 20); do
  [ "$(cat "$LCF" | grep -c 'MATCH_START')" -gt "$BEFORE_PLAY" ] && break
  sleep 0.5
done
sleep 2
adb exec-out screencap -p > frames/17_play_again.png
AFTER_PLAY=$(cat "$LCF" | grep -c 'MATCH_START')
echo "PLAYAGAIN starts_before=$BEFORE_PLAY starts_after=$AFTER_PLAY"
[ "${AFTER_PLAY:-0}" -gt "${BEFORE_PLAY:-0}" ] && echo "PLAYAGAIN_OK=1" || echo "PLAYAGAIN_OK=0"
cat "$LCF" | grep -o 'phase=[a-z]*' | tail -1
adb shell am force-stop "$PKG" || true

# The evidence beside the verdict, on every run including a green one. A green run
# that cannot be audited is worth less than a red one that can: these are the raw
# per-sample lines the checks above were computed from.
echo "=== evidence"
grep -E '^STICK_TEST|^STICK_SWEEP|^FACE_SWEEP|^MOVE_AGREE|^SCREENRECORD|^STICK_ROWS_DISTINCT' "$RUNLOG" 2>/dev/null || true
cat frames/stick.txt 2>/dev/null || true
grep -E 'PITCH_RGB_MID|PLAYER_PX|COLORSPACE_ACTIVE|MIXAMO_GRAPH' logcat.txt 2>/dev/null | tail -6 || true

# logcat.txt was copied off the live stream back at the plate section, so every haslog()
# check was reading a snapshot that predates the shootout, the full time panel and the
# abandon dialog. Copied again here, after the evidence block, so the checks see the whole
# run rather than the first two thirds of it.
cp "$LCF" logcat.txt

echo "=== CHECKS ==="
FAILS=0
check() { if [ "$1" = "1" ]; then echo "PASS $2"; else echo "FAIL $2"; FAILS=$((FAILS + 1)); fi; }
has() { grep -q "$1" "$RUNLOG" && echo 1 || echo 0; }
# Lines the game writes go to logcat.txt. A check that greps the run log for a
# line the game never writes to it fails for the wrong reason: that is what the
# three model checks did on the 4:32pm run, with every one of those lines sitting
# in logcat.txt at the time.
haslog() { grep -q "$1" logcat.txt 2>/dev/null && echo 1 || echo 0; }
hasnt() { grep -q "$1" "$RUNLOG" && echo 0 || echo 1; }

check "$(has 'BOOTED after\|BOOTED_ON_RETRY')" "the game booted"
check "$(has 'DIAG t=')" "the game drew frames"
# The six players are the answer to "anonymous red and blue figures", so the run
# has to show six of them were built with a roster entry, not just that the pitch
# has bodies on it. Counted by distinct index, because the log line is written
# once per player and a duplicate would hide a missing one.
# logcat.txt, not run.log: ROSTER is written by the game, and the run log only
# holds what this script printed. A check that greps the wrong file passes for
# the wrong reason.
ROSTER_DISTINCT=$(grep -o 'ROSTER idx=[0-9]' logcat.txt 2>/dev/null | sort -u | wc -l | tr -d ' ')
check "$([ "${ROSTER_DISTINCT:-0}" -ge 6 ] && echo 1 || echo 0)" "all six roster players were built (ROSTER_DISTINCT=$ROSTER_DISTINCT)"
# Six built is not six different. The stats line carries each player's resolved
# top speed, and six distinct values is the claim that the roster reaches the
# physics rather than sitting in a label.
STATS_TOPS=$(grep -o 'top=[0-9.]*' logcat.txt 2>/dev/null | sort -u | wc -l | tr -d ' ')
check "$([ "${STATS_TOPS:-0}" -ge 6 ] && echo 1 || echo 0)" "each player has his own top speed (STATS_TOPS=$STATS_TOPS)"
check "$(grep -q 'SPEEDS ' logcat.txt && echo 1 || echo 0)" "the six players' live speeds were logged during play"
check "$(has 'START_SCREEN_DRAWN\|MATCH_ALREADY_STARTED')" "the start screen was drawn"
check "$(has 'MATCH_STARTED_ON_TAP\|MATCH_ALREADY_STARTED')" "a mode started the match"
check "$(has 'MODE_QUICK_ENTERED')" "quick match was entered from the mode menu"
# COLD_MENU_S is timed to PROGRESS_LOADED, the line Progress.Load writes when it
# has read the records off disk, so a measured cold-boot menu is the same fact
# measured a second way.
check "$(has 'PROGRESS_LOADED')" "the saved records were read at boot"
check "$(has 'PAUSE_MENU items=resume,restart,settings,newgame,exit')" "the pause menu drew all five items"
check "$(hasnt 'MATCH_DID_NOT_START')" "the match was not reported as not started"
check "$(hasnt 'NO_UI_ASSET_LOG')" "the UI textures were logged"
check "$(has 'PAUSE_SHOWN')" "pause opened"
check "$(hasnt 'PAUSE_FAILED')" "pause did not fail"
check "$(has 'PLAYAGAIN_OK=1')" "play again restarted the match"
check "$(has 'CONFIRM_SHOWN')" "the abandon confirmation drew"
check "$(has 'RESUMED')" "resume worked"
check "$(hasnt 'RESUME_FAILED')" "resume did not fail"
check "$(has 'SKILL_SHOWN')" "the skill fired"
check "$(hasnt 'SKILL_FAILED')" "the skill did not fail"
check "$(has 'FOCUS_OK\|FOCUS_REGAINED')" "the game had focus when it was photographed"
check "$(hasnt 'FOCUS_UNRECOVERED')" "focus was never lost for good"
check "$(has 'rested=[1-9]')" "the net held the ball at least once (rested=N)"
check "$(has 'CORNER_TEST_RESULT')" "the corner test reported"
# The sock toggle and the SHADOW_ON marker belonged to the primitive body, which the
# Mixamo character replaced. A check that tests a feature nobody ships is a check that
# fails for the wrong reason, so it now tests the thing that is actually on the pitch.
check "$(haslog 'MIXAMO_ASSETS remy=True')" "the real player model loaded"
check "$(haslog 'slotsFilled=6')" "all six animation clips were filled"
# Seven parts, not one: Remy is seven separate meshes and colouring only the first
# is what left every man one colour. Counted by distinct part name so a run where
# the model came back as a single mesh cannot pass this.
PARTS=$(grep -o 'MIXAMO_MATS part=[A-Za-z]*' logcat.txt 2>/dev/null | sed 's/.*part=//' | sort -u | wc -l | tr -d ' ')
check "$([ "${PARTS:-0}" -ge 7 ] && echo 1 || echo 0)" "the kit was built against the model's seven parts (PARTS=$PARTS)"
check "$(haslog 'MIXAMO_MATS part=Tops submeshes=1 0:shirt')" "the shirt took the kit colour"
check "$(haslog 'MIXAMO_MATS part=Bottoms submeshes=1 0:shorts')" "the shorts took the kit colour"
check "$(haslog 'CONTACT_SHADOW built=True')" "every player has a contact shadow"
# The animation has to advance, not merely exist. A player reported the men gliding
# in one pose: the graph was playing, the clips were loaded, and the time was not
# moving. This reads the one-a-second line and asks whether the playable time
# actually changes between two samples of the same clip.
ANIM_T=$(grep -o 'MIXAMO_ANIM .*' logcat.txt 2>/dev/null | sed -n 's/.* t=\([-0-9.]*\).*/\1/p' | grep -E '^[0-9]' | head -40)
ANIM_DISTINCT=$(printf '%s\n' "$ANIM_T" | sort -u | wc -l | tr -d ' ')
check "$([ "${ANIM_DISTINCT:-0}" -ge 3 ] && echo 1 || echo 0)" "the animation clock advanced (ANIM_DISTINCT_TIMES=$ANIM_DISTINCT)"
ANIM_W=$(grep -o 'MIXAMO_ANIM .*' logcat.txt 2>/dev/null | grep -o 'w1=[0-9.]*' | sort -u | tail -1)
echo "ANIM_WEIGHTS $ANIM_W"
# And the pose itself, which is what the player actually saw: one bone on each side,
# counted for distinct positions. A run cycle that advances its clock but never moves
# a thigh is the fault, and this is the check that says so.
# The stick and the movement have to agree. Parsed from the one-a-second line: the
# world direction the stick produced, and the direction he actually moved. A control
# that runs a man opposite to the stick reads as a mirrored dot product, so the check
# is that at least half the samples with a pushed stick moved the way it pointed.
AGREE=$(grep 'MIXAMO_ANIM side=home' logcat.txt 2>/dev/null | awk '
  { mv=""; dl=""; st="";
    for (i=1;i<=NF;i++) { if ($i ~ /^move=/) mv=substr($i,6); if ($i ~ /^delta=/) dl=substr($i,7); if ($i ~ /^stick=/) st=substr($i,7) }
    if (mv=="" || dl=="" || st=="") next;
    # Only the seconds where somebody was actually pushing the stick. Counting the
    # whole match counted the coasting, the lane drift and the tackles, and 38 percent
    # was that rule being wrong rather than the control.
    split(st,s,","); if (sqrt(s[1]*s[1]+s[2]*s[2]) < 0.3) next;
    split(mv,a,","); split(dl,b,",");
    m=sqrt(a[1]*a[1]+a[2]*a[2]); d=sqrt(b[1]*b[1]+b[2]*b[2]);
    if (m<0.3 || d<0.05) next;
    dot=(a[1]*b[1]+a[2]*b[2])/(m*d);
    n++; if (dot>0.3) ok++ }
  END { print (n>0) ? ok" "n : "0 0" }')
echo "MOVE_AGREE $AGREE"
check "$(printf '%s' "$AGREE" | awk '{split($0,p," "); print (p[1]>0 && p[1]>=p[2]*0.5)?1:0}')" "the man moved the way the stick pointed (MOVE_AGREE=$AGREE)"
# Four directions, driven one after the other, each needing a dot product above 0.5.
# Three of four is allowed only because a man can be tackled mid-sweep; two is not.
STICK_PASS=$(awk -F'dot=' '/^dir=/{split($2,a," "); if (a[1]+0 >= 0.5) n++} END { print n+0 }' frames/stick.txt 2>/dev/null)
echo "STICK_SWEEP $STICK_PASS of 4"
# Two pushes cannot produce the same row. If they do, the sampler read the same lines
# twice and every number in those rows is meaningless, so the run fails on that alone
# rather than waiting for a person to notice two matching lines.
DUP_ROWS=$(sed 's/^dir=//' frames/stick.txt 2>/dev/null | sort | uniq -d | wc -l | tr -d ' ')
echo "STICK_ROWS_DISTINCT $([ "${DUP_ROWS:-0}" -eq 0 ] && echo yes || echo no) duplicates=$DUP_ROWS"
check "$([ "${DUP_ROWS:-0}" -eq 0 ] && echo 1 || echo 0)" "every push produced its own sample ($DUP_ROWS repeated rows)"
check "$([ "${STICK_PASS:-0}" -ge 3 ] && echo 1 || echo 0)" "the stick moved the man the way it pointed in the four direction sweep ($STICK_PASS of 4)"
# And the body faces the way it travels. Compared in degrees at the same instant, with
# the wrap handled, because the one case that disagreed in the first sweep was a body
# reported at +x while travelling -x, and that has to be either fixed or explained.
FACE_PASS=$(awk -F'faceDiff=' '/^dir=/{split($2,a," "); if (a[1]+0 >= 0 && a[1]+0 <= 60) n++} END { print n+0 }' frames/stick.txt 2>/dev/null)
echo "FACE_SWEEP $FACE_PASS of 4"
check "$([ "${FACE_PASS:-0}" -ge 3 ] && echo 1 || echo 0)" "the body faced the way it travelled in the four direction sweep ($FACE_PASS of 4)"
for SIDE in home away; do
  BONES=$(grep "MIXAMO_ANIM side=$SIDE" logcat.txt 2>/dev/null | grep -o 'bone=[-0-9.,]*' | sort -u | wc -l | tr -d ' ')
  check "$([ "${BONES:-0}" -ge 3 ] && echo 1 || echo 0)" "the $SIDE side's pose moved (${SIDE}_BONE_POSES=$BONES)"
done
check "$(grep -q 'NullReferenceException' logcat.txt && echo 0 || echo 1)" "the run raised no NullReferenceException"
check "$(has 'SFX_MUSIC on=True')" "the menu music started"
check "$(has 'SFX_MUSIC on=False')" "the music stopped for the match"
check "$(has 'crowd=True')" "the crowd bed was running during play"
if [ "${GOALS_IN_WINDOW:-0}" -gt 0 ]; then
  check "$(has 'GOAL_FRAMES=[1-9]')" "a goal happened in the watched window and was photographed"
else
  echo "NOT APPLICABLE a goal was photographed: no goal in the watched window (GOALS_IN_WINDOW=0), so there was nothing to photograph"
fi
check "$(has 'vol=0.80')" "the volume reached the sources as a number"
# The floor is a number now. The palette value is #141F27, which is 20,31,39, and
# a material colour is not the colour that reaches the eye. Fifteen levels is the
# tolerance: closer than that and nobody can tell, further and it is another colour.
MID=$(grep -o 'PITCH_RGB_MID=[0-9]*,[0-9]*,[0-9]*' logcat.txt | tail -1 | sed 's/.*=//')
MID_OK=0
if [ -n "$MID" ]; then
  MID_OK=$(printf '%s' "$MID" | awk -F, '{d=$1-20; if(d<0)d=-d; e=$2-31; if(e<0)e=-e; f=$3-39; if(f<0)f=-f; m=d; if(e>m)m=e; if(f>m)m=f; print (m<=15)?1:0}')
fi
check "$MID_OK" "the rendered pitch is the baked floor colour (PITCH_RGB_MID=${MID:-none} target=20,31,39)"
# Full time holds and the panel is reachable. The match used to restart itself six
# seconds after the whistle, which he confirmed by saying it came back on its own, so a
# run with a restart in it is a failure even though the game kept playing.
check "$(has 'FULLTIME_PANEL seen=[1-9]')" "the full time panel was reached"
check "$(has 'FULLTIME_AUTORESTART count=0')" "the match did not restart itself at full time"
check "$(has 'COLD_FRAME_S=[0-9]')" "the cold boot reached a drawn frame (COLD_FRAME_S)"
COLD_OK=$(grep -oE 'COLD_FRAME_S=[0-9]+' "$RUNLOG" | tail -1 | cut -d= -f2)
check "$(if [ -n "$COLD_OK" ] && [ "$COLD_OK" -le 20 ]; then echo 1; else echo 0; fi)" "the cold boot reached a frame in under 20s"
check "$(has 'TOURNAMENT_SHOWN')" "the tournament screen drew its ladder"
AIM_DRAG_LINE=$(cat frames/aim_drag_right.txt 2>/dev/null)
AIM_DRAG_VAL=$(echo "$AIM_DRAG_LINE" | sed -n 's/.*aim=\([-0-9.]*\).*/\1/p')
echo "AIM_DRAG_VAL=$AIM_DRAG_VAL"
AIM_DRAG_OK=0
if [ -n "$AIM_DRAG_VAL" ]; then
  AIM_DRAG_OK=$(awk -v a="$AIM_DRAG_VAL" 'BEGIN { v = a < 0 ? -a : a; print (v > 0.30) ? 1 : 0 }')
fi
check "$AIM_DRAG_OK" "a drag on the pitch moved the aim off the middle ($AIM_DRAG_VAL)"
AIM_SIGNS=$(cat "$LCF" | sed -n 's/.*SHOOTOUT_SHOT aim=\([-0-9.]*\).*/\1/p' | awk '{ if ($1 > 0.30) p=1; if ($1 < -0.30) n=1 } END { print (p && n) ? 1 : 0 }')
check "$AIM_SIGNS" "shots were aimed at both corners, not only one"
check "$(has 'SHOOTOUT_MODE_ENTERED')" "the shootout was entered from the mode menu"
check "$(has 'SHOOTOUT_STARTED')" "the shootout set itself up"
check "$(has 'SHOOTOUT_SHOT')" "a penalty was struck from the spot"
check "$(awk -v d="${DZCOR:-0}" 'BEGIN{ v = d < 0 ? -d : d; exit !(v >= 0.30)}' && echo 1 || echo 0)" "the keeper dived a third of a metre on the corner (KEEPER_DZ_CORNER)"
check "$(awk -v d="${DZMID:-9}" 'BEGIN{ v = d < 0 ? -d : d; exit !(v <= 0.15)}' && echo 1 || echo 0)" "the keeper stayed near the middle for the middle shot (KEEPER_DZ_MIDDLE)"
check "$(has 'PENALTY1_goal=0')" "the penalty down the middle was kept out"
check "$(has 'PENALTY2_WIDE_wide=False\|PENALTY2_goal=1')" "the dragged corner shot was on target, not wide of the post"
check "$(has 'PENALTY2_goal=1')" "the dragged corner beat the keeper"
check "$(has 'SHOOTOUT_END')" "the shootout reached a result and saved it"
A1=$(grep -oE 'ALIVE_AFTER_IMPACT_1=[0-9]+' "$RUNLOG" | tail -1 | cut -d= -f2)
A2=$(grep -oE 'ALIVE_AFTER_IMPACT_2=[0-9]+' "$RUNLOG" | tail -1 | cut -d= -f2)
check "$(if [ -n "$A1" ] && [ "$A1" -ge 2 ] && [ -n "$A2" ] && [ "$A2" -ge 2 ]; then echo 1; else echo 0; fi)" "the game kept drawing frames across both impacts (ALIVE_AFTER_IMPACT)"
echo "CHECKS_FAILED=$FAILS"
if [ "$FAILS" -ne 0 ]; then
  echo "RUN_NOT_GREEN the artefact was not exercised as the checks require"
  exit 1
fi
echo "RUN_GREEN"
