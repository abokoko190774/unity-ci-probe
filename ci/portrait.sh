#!/usr/bin/env bash
# The kit's picture: the controlled man from a measured distance, three times.
#
# The run lens photographs a stride from 4.2 m off and that is the right lens for a
# stride; it is not the lens for a kit, because the owner judges a player model close up
# and at match distance and the run lens is neither. This launches the build with the
# "portrait" extra, waits for its own closing line, and pulls the frames it wrote. The
# build prints each man's height in pixels off the camera it is drawing him with, so the
# distance claim in a report is a number from the device and not a guess about a frame.
set -uo pipefail

PKG=com.abokoko.footballtrial
mkdir -p frames
RUNLOG=frames/portrait.log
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
cleanup() {
  if [ -n "${LOGCAT_STREAM:-}" ]; then kill "$LOGCAT_STREAM" 2>/dev/null || true; fi
}
trap cleanup EXIT
adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
LOGCAT_STREAM=$!
sleep 1

SW=1280
SH=720
tap() { adb shell input swipe "$1" "$2" "$1" "$2" 110; }
count_of() { grep -c "$1" "$LCF" 2>/dev/null || true; }

pull_frame() {
  local name=$1
  rm -f "frames/$name"
  adb pull "/storage/emulated/0/Android/data/$PKG/files/runframes/$name" "frames/$name" 2>&1 | sed 's/^/PULL /'
  if head -c 4 "frames/$name" 2>/dev/null | grep -q PNG; then
    echo "FRAME_OK $name $(stat -c %s "frames/$name") bytes"
  else
    rm -f "frames/$name"
    echo "FRAME_MISSING $name"
  fi
}

echo "== install (EXTRA=${EXTRA:-none})"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "ACT=$ACT"

adb shell am force-stop "$PKG" || true
sleep 1
adb shell am start -n "$ACT" --ez portrait true ${EXTRA:-}
echo "== into a match"
tap $((SW / 2)) $((SH / 2))
i=0
while [ "$i" -lt 40 ]; do
  grep -q "MATCH_START" "$LCF" 2>/dev/null && break
  sleep 0.5; i=$((i + 1))
done
# The modes menu needs its own tap once it is drawn; retry until the match starts.
i=0
while [ "$i" -lt 40 ]; do
  grep -q "PORTRAIT_DONE" "$LCF" 2>/dev/null && break
  if ! grep -q "MATCH_START" "$LCF" 2>/dev/null; then tap 640 243; fi
  sleep 0.5; i=$((i + 1))
done

grep "PORTRAIT_" "$LCF" || true
for f in portrait_wide.png portrait_mid.png portrait_close.png; do pull_frame "$f"; done

OK=$(ls frames/portrait_wide.png frames/portrait_mid.png frames/portrait_close.png 2>/dev/null | wc -l)
echo "PORTRAIT_PULLED=$OK"
if [ "$OK" -eq 3 ]; then echo "PORTRAIT_PASSED"; else echo "PORTRAIT_FAILED"; exit 1; fi
