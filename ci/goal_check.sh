#!/usr/bin/env bash
# Rolls the ball at the middle of the goal three times and reports whether the goal
# trigger, the score and the net all do their job. No man is involved: this is the
# question the robot run could not answer, because a match is not a test of a trigger.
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
LCF=frames/logcat_goal.txt
adb logcat -v time > "$LCF" 2>&1 &
LCPID=$!
adb shell am start -n "$ACT" --ez goaltest true
for i in $(seq 1 25); do
  if grep -q "GOALTEST start" "$LCF" 2>/dev/null; then echo "GOALTEST_STARTED after $((i * 2))s"; break; fi
  sleep 2
done
# three shots, 2.5 s each, with the celebration and the kickoff in between
sleep 6
adb exec-out screencap -p > frames/goal_1.png
sleep 12
adb exec-out screencap -p > frames/goal_2.png
sleep 6
kill $LCPID 2>/dev/null || true
wait $LCPID 2>/dev/null || true

grep -E "GOALTEST|GOAL scorer|BALL_RESTED_IN_NET|DIAG_NET|ABSORB" "$LCF" > frames/goal.txt || true
echo "-- goal --"
cat frames/goal.txt
G=$(grep -c "GOAL scorer" frames/goal.txt || true)
R=$(grep -c "BALL_RESTED_IN_NET" frames/goal.txt || true)
echo "GOALS_SCORED=$G NET_RESTS=$R"
if [ "$G" -lt 1 ]; then echo "GOAL_FAILED"; exit 1; fi
echo "GOAL_PASSED"
