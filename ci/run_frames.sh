#!/usr/bin/env bash
# Four frames of one running man, one at each quarter of the stride, from a lens beside him.
#
# The owner asked for two frames of one running man a tenth of a second apart, close up and
# side on, because that is the only picture that settles whether the legs hold a running arc
# at every phase or whether the pair of them is a split. An adb screencap costs about half a
# second, so the driver cannot take those frames itself; the build takes them inside its own
# frame loop under the intent extra "runcam" and prints the game time beside each one.
#
# Beside the three close frames this also takes one wide frame with the HUD in it, from the
# same installed build, so the close-ups are tied to a running match and not to a pose.
set -uo pipefail


PKG=com.abokoko.footballtrial
mkdir -p frames
RUNLOG=frames/runframes.log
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
adb shell settings put secure immersive_mode_confirmations confirmed || true

LCF=frames/logcat_live.txt
: > "$LCF"
# The logcat stream is a background pipeline that holds the step's stdout open. The last
# lens run printed RUNFRAMES_PASSED and then sat there for forty minutes until the job
# timed out, with a 77 MB logcat beside it: the script was done and the pipe was not.
cleanup() {
  if [ -n "${LOGCAT_STREAM:-}" ]; then kill "$LOGCAT_STREAM" 2>/dev/null || true; fi
}
trap cleanup EXIT

start_stream() {
  : > "$LCF"
  adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
  LOGCAT_STREAM=$!
  sleep 1
}

SW=1280
SH=720
tap() { adb shell input swipe "$1" "$2" "$1" "$2" 110; }
count_of() { grep -c "$1" "$LCF" 2>/dev/null || true; }
last_of() { grep "$1" "$LCF" 2>/dev/null | tail -1; }
shot() { adb exec-out screencap -p > "frames/$1.png" 2>/dev/null; }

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

focus_pkg() { adb shell dumpsys window 2>/dev/null | grep -m1 "mCurrentFocus" | grep -q "$PKG"; }
launch() {
  local extra="$1"
  adb shell am force-stop "$PKG" || true
  sleep 2
  BOOT_BASE=$(count_of "GAME_BOOT")
  if [ -n "$extra" ]; then
    adb shell am start -n "$ACT" --ez "$extra" true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
  else
    adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || true
  fi
  local i=0
  while [ "$i" -lt 60 ]; do
    if [ "$(count_of "GAME_BOOT")" -gt "$BOOT_BASE" ]; then echo "BOOTED after ${i}s"; break; fi
    sleep 1; i=$((i + 1))
  done
  if [ "$(count_of "GAME_BOOT")" -le "$BOOT_BASE" ]; then echo "BOOT_FAILED"; fi
  if focus_pkg; then echo "FOCUS_OK launch"; else echo "FOCUS_LOST launch"; fi
}

wait_rect() {
  local id=$1 i=0
  while [ "$i" -lt 120 ]; do
    if grep -q "MENU_RECT.* id=$id " "$LCF" 2>/dev/null; then return 0; fi
    sleep 0.5; i=$((i + 1))
  done
  return 1
}

# The app's own external files directory is where the build writes the frames. run-as works
# on a debuggable package, adb pull on the emulator's shared storage; either one that
# delivers the bytes is enough, and a frame that arrives twice is overwritten once.
pull_frame() {
  local name=$1
  rm -f "frames/$name"
  # The app's own external files directory is where the build writes the frames. adb can
  # read it and run-as cannot, because the shipped package is not debuggable - the last run
  # proved it: run-as wrote "package not debuggable" into the file, the size test then
  # passed on 58 bytes of complaint, and the pull it was meant to fall back to never ran.
  # The test is the PNG header now, not the byte count.
  adb pull "/storage/emulated/0/Android/data/$PKG/files/runframes/$name" "frames/$name" 2>&1 | sed 's/^/PULL /'
  if ! head -c 4 "frames/$name" 2>/dev/null | grep -q PNG; then
    adb exec-out run-as "$PKG" cat "files/runframes/$name" > "frames/$name" 2>/dev/null
  fi
  if head -c 4 "frames/$name" 2>/dev/null | grep -q PNG; then
    echo "FRAME_OK $name $(stat -c %s "frames/$name") bytes"
  else
    rm -f "frames/$name"
    echo "FRAME_MISSING $name"
    echo "FRAME_PATHS $(adb shell ls -l "/storage/emulated/0/Android/data/$PKG/files/runframes/" 2>&1 | tr '\r\n' '  ')"
  fi
}

echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "ACT=$ACT"

start_stream
echo "== launch with the run lens"
launch "runcam"

echo "== into a match"
tap $((SW / 2)) $((SH / 2))
wait_rect quick || { echo "NO_MODES_MENU"; echo "RUNFRAMES_FAILED"; exit 1; }
M0=$(count_of "MATCH_START")
tap_rect quick
i=0
while [ "$i" -lt 60 ]; do
  [ "$(count_of "MATCH_START")" -gt "$M0" ] && break
  sleep 0.5; i=$((i + 1))
done
echo "MATCH_STARTED=$([ "$(count_of "MATCH_START")" -gt "$M0" ] && echo 1 || echo 0)"

# The build takes its three frames about two seconds into open play. Wait for its own
# closing line rather than sleeping a guess.
i=0
while [ "$i" -lt 80 ]; do
  grep -q "RUNCAM_DONE" "$LCF" 2>/dev/null && break
  sleep 0.5; i=$((i + 1))
done
grep "RUNCAM_" "$LCF" || true

# One wide frame with the HUD on it, from the same installed build, so the close-ups are
# tied to a match that is actually being played.
shot "wide_after"
echo "WIDE $(last_of 'CLUMP t=')"

# Every man's posture as a number, so "nobody is on the ground" is not only an opinion
# about a forty pixel figure. A man running straight whose head is more than twenty-five
# degrees out past his hips is falling over, whatever the picture looks like.
echo "== posture"
grep "PLAYER_UPRIGHT" "$LCF" | tail -40
POSTURE=$(grep -c "PLAYER_UPRIGHT" "$LCF" 2>/dev/null || echo 0)
LEANBAD=$(grep "PLAYER_UPRIGHT" "$LCF" 2>/dev/null | sed -n 's/.*leanFwd=\(-\{0,1\}[0-9]*\).*/\1/p' | awk '$1 > 25 || $1 < -25' | wc -l)
LEANMAX=$(grep "PLAYER_UPRIGHT" "$LCF" 2>/dev/null | sed -n 's/.*leanFwd=\(-\{0,1\}[0-9]*\).*/\1/p' | awk '{v=$1<0?-$1:$1; if(v>m)m=v} END{print m+0}')
echo "POSTURE_LINES=$POSTURE POSTURE_LEAN_OVER_25=$LEANBAD POSTURE_LEAN_MAX=$LEANMAX"

pull_frame run_0.png
pull_frame run_1.png
pull_frame run_2.png
pull_frame run_3.png

FRAMES=$(grep -c "RUNCAM_FRAME" "$LCF" 2>/dev/null || echo 0)
OK=$(ls frames/run_0.png frames/run_1.png frames/run_2.png frames/run_3.png 2>/dev/null | wc -l)
echo "RUNFRAMES_LOGGED=$FRAMES RUNFRAMES_PULLED=$OK"
if [ "$OK" -eq 3 ]; then echo "RUNFRAMES_PASSED"; else echo "RUNFRAMES_FAILED"; exit 1; fi
