#!/usr/bin/env bash
# What twenty-two men cost, on the same emulator, counted the same way as the
# seven. The game's own PERF lines carry the frame rate and the census of
# renderers, skinned meshes and triangles; the frame carries what the pitch looks
# like with a full side on it. No gameplay is played here: the robot plays so the
# cost is measured while the match is actually moving.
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

# resolve-activity returns "No activity found" on this image, and an am start with
# that string fails, which silently falls through to monkey - which launches the
# app without the robot extra and produces no PERF lines at all. The activity is
# known, so name it and only fall back to resolve-activity.
ACT="$PKG/com.unity3d.player.UnityPlayerGameActivity"
resolved=$(adb shell cmd package resolve-activity --brief "$PKG" 2>/dev/null | tail -1 | tr -d '\r')
case "$resolved" in
  */*) ACT="$resolved" ;;
esac
echo "== activity: $ACT"
adb install -r "$APK" || adb install "$APK" || true
adb shell am force-stop "$PKG" || true
sleep 2
adb logcat -c || true
LCF=frames/logcat_perf.txt
adb logcat -v time > "$LCF" 2>&1 &
LCPID=$!
adb shell am start -n "$ACT" --ez robot true || adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1

for i in $(seq 1 20); do
  if grep -q "ROBOT_START" "$LCF" 2>/dev/null; then echo "ROBOT_STARTED after $((i * 2))s"; break; fi
  sleep 2
done
# The census lands in the first second; the frame rate needs the match moving, so
# the screenshot waits until the men are spread out and the robot is chasing.
sleep 45
adb exec-out screencap -p > frames/perf_play.png
sleep 45
adb exec-out screencap -p > frames/perf_play2.png
kill $LCPID 2>/dev/null || true
wait $LCPID 2>/dev/null || true

grep -E "PERF_CENSUS|PERF fps|ROBOT_START|ROBOT_SUMMARY|ROBOT_FINAL|ROSTER_SLOT_OUT_OF_RANGE" "$LCF" > frames/perf.txt || true
echo "-- perf --"
cat frames/perf.txt
echo "PERF_LINES=$(grep -c 'PERF fps' frames/perf.txt || true)"
echo "CENSUS_LINES=$(grep -c 'PERF_CENSUS' frames/perf.txt || true)"
echo "OUT_OF_RANGE=$(grep -c 'ROSTER_SLOT_OUT_OF_RANGE' frames/perf.txt || true)"
# A run that logs no PERF line is a run that measured nothing, and the first one of
# these reported success with PERF_LINES=0 because the launch fell through to monkey.
if [ "$(grep -c 'PERF fps' frames/perf.txt || true)" -lt 1 ]; then echo "PERF_NOTHING_MEASURED"; exit 1; fi
