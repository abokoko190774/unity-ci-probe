#!/usr/bin/env bash
# Drives the controlled man at the touchline with the real stick and reports whether
# the line holds him. The cage used to do this; with the cage gone a man who ran over
# the line fell out of the world, which is what this test exists to catch.
set -uo pipefail
PKG=com.abokoko.footballtrial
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
adb shell settings put secure immersive_mode_confirmations confirmed || true

ACT="$PKG/com.unity3d.player.UnityPlayerGameActivity"
adb install -r "$APK" || adb install "$APK" || true
adb shell am force-stop "$PKG" || true
sleep 2
adb logcat -c || true
LCF=frames/logcat_boundary.txt
adb logcat -v time > "$LCF" 2>&1 &
LCPID=$!
adb shell am start -n "$ACT" --ez boundtest true
for i in $(seq 1 25); do
  if grep -q "BOUNDTEST start" "$LCF" 2>/dev/null; then echo "BOUNDTEST_STARTED after $((i * 2))s"; break; fi
  sleep 2
done
sleep 8
adb exec-out screencap -p > frames/boundary_at_line.png
sleep 3
adb exec-out screencap -p > frames/boundary_after.png
kill $LCPID 2>/dev/null || true
wait $LCPID 2>/dev/null || true

grep -E "BOUNDTEST|FELL|BOUNDARY walls|PLAYER_OUT_OF_CAGE" "$LCF" > frames/boundary.txt || true
echo "-- boundary --"
cat frames/boundary.txt
DONE=$(grep -c "BOUNDTEST done" frames/boundary.txt || true)
ONPITCH=$(grep -c "onPitch=True" frames/boundary.txt || true)
FELLS=$(grep -c "^.*FELL " frames/boundary.txt || true)
echo "BOUNDTEST_DONE=$DONE ON_PITCH=$ONPITCH FELL_LINES=$FELLS"
if [ "$DONE" -lt 1 ] || [ "$ONPITCH" -lt 1 ]; then echo "BOUNDARY_FAILED"; exit 1; fi
echo "BOUNDARY_PASSED"
