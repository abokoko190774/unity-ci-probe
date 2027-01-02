#!/usr/bin/env bash
# The ball's own physics, measured inside the packaged APK.
#
# A frame can show a ball in the air; it cannot show a friction coefficient, a bounce that
# loses three quarters of its height, or a curve. So the build runs four experiments with
# the men moved out of the way and prints one line per experiment: how far a rolled ball
# travels, how high it bounces back, how far a spinning shot bends against a straight one,
# and what a shot at the post does. This driver launches that, waits for the build's own
# closing line, and prints the lines.
set -uo pipefail

PKG=com.abokoko.footballtrial
mkdir -p frames
RUNLOG=frames/ball.log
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

LCF=frames/logcat_live.txt
: > "$LCF"
cleanup() { if [ -n "${LOGCAT_STREAM:-}" ]; then kill "$LOGCAT_STREAM" 2>/dev/null || true; fi; }
trap cleanup EXIT
adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
LOGCAT_STREAM=$!
sleep 1

echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "ACT=$ACT"
adb shell am force-stop "$PKG" || true
sleep 1
adb shell am start -n "$ACT" --ez balltest true
echo "== into a match"
adb shell input swipe 640 360 640 360 110
i=0
while [ "$i" -lt 240 ]; do
  grep -q "MATCH_START" "$LCF" 2>/dev/null && break
  if ! grep -q "MATCH_START" "$LCF" 2>/dev/null; then adb shell input swipe 640 243 640 243 110; fi
  sleep 0.5; i=$((i + 1))
done
echo "MATCH_STARTED=$([ "$(grep -c 'MATCH_START' "$LCF")" -gt 0 ] && echo 1 || echo 0)"

i=0
while [ "$i" -lt 240 ]; do
  grep -q "BALLTEST done" "$LCF" 2>/dev/null && break
  sleep 0.5; i=$((i + 1))
done

echo "== ball physics"
grep "BALLTEST" "$LCF" | sed 's/.*I\/Unity   ( *[0-9]*): //' || true
echo "== shots taken in the match"
grep "SHOT \|STRIKE " "$LCF" | sed 's/.*I\/Unity   ( *[0-9]*): //' | tail -8 || true

adb exec-out screencap -p > frames/ball_after.png 2>/dev/null
if head -c 4 frames/ball_after.png | grep -q PNG; then echo "FRAME_OK ball_after.png"; else rm -f frames/ball_after.png; echo "FRAME_MISSING"; fi

LINES=$(grep -c "BALLTEST" "$LCF" 2>/dev/null || echo 0)
DONE=$(grep -c "BALLTEST done" "$LCF" 2>/dev/null || echo 0)
echo "BALLTEST_LINES=$LINES DONE=$DONE"
if [ "$DONE" -ge 1 ]; then echo "BALLTEST_PASSED"; else echo "BALLTEST_FAILED"; exit 1; fi
