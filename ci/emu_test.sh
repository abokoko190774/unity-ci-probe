#!/usr/bin/env bash
# Installs the APK that the build job produced and drives it on the emulator:
# real touches on the on-screen buttons, then screenshots plus logcat evidence.
set -uo pipefail

PKG=com.abokoko.footballtrial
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

echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }

adb logcat -c || true
mkdir -p frames
echo "== launch"
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1

for i in $(seq 1 90); do
  if adb logcat -d | grep -q "GAME_BOOT"; then echo "BOOTED after $((i * 2))s"; break; fi
  if [ $((i % 3)) -eq 0 ] && adb shell dumpsys window 2>/dev/null | grep -q "ImmersiveModeConfirmation"; then
    echo "== dismissing immersive mode confirmation"
    adb shell input tap 854 402 || true
  fi
  sleep 2
done
adb logcat -d | grep -E "GAME_BOOT|BALL_READY" || echo "NO_BOOT_LOG"

# Wait for the first simulated frame (DIAG is logged from Update every 0.5 s).
FRAMES=0
for i in $(seq 1 45); do
  if adb logcat -d | grep -q "DIAG t="; then FRAMES=1; echo "FIRST_FRAME after $((i * 2))s"; break; fi
  sleep 2
done
[ "$FRAMES" -eq 0 ] && echo "NO_FIRST_FRAME"
adb shell dumpsys window 2>/dev/null | grep -m2 -E "mCurrentFocus|mFocusedApp" || true
sleep 6

BOOT=$(adb logcat -d | grep "DIAG t=" | tail -1)
[ -z "$BOOT" ] && BOOT=$(adb logcat -d | grep -m1 "GAME_BOOT")
SW=$(printf '%s' "$BOOT" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\1/p')
SH=$(printf '%s' "$BOOT" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\2/p')
SW=${SW:-1280}
SH=${SH:-720}

# If the game came up portrait the rotation setting did not stick: force it and relaunch.
if [ "$SW" -lt "$SH" ]; then
  echo "== portrait detected (${SW}x${SH}); forcing landscape and relaunching"
  adb shell settings put system accelerometer_rotation 0 || true
  adb shell settings put system user_rotation 1 || true
  adb shell am force-stop "$PKG" || true
  sleep 2
  adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1
  for i in $(seq 1 30); do
    if adb logcat -d | grep -q "GAME_BOOT"; then break; fi
    sleep 2
  done
  sleep 4
  BOOT=$(adb logcat -d | grep "DIAG t=" | tail -1)
  [ -z "$BOOT" ] && BOOT=$(adb logcat -d | grep -m1 "GAME_BOOT")
  SW=$(printf '%s' "$BOOT" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\1/p')
  SH=$(printf '%s' "$BOOT" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\2/p')
  SW=${SW:-1280}
  SH=${SH:-720}
fi
echo "== screen ${SW}x${SH}"
L_X=$((SW * 85 / 1000));  L_Y=$((SH * 800 / 1000))
R_X=$((SW * 225 / 1000)); R_Y=$((SH * 800 / 1000))
J_X=$((SW * 745 / 1000)); J_Y=$((SH * 845 / 1000))
K_X=$((SW * 905 / 1000)); K_Y=$((SH * 735 / 1000))
echo "== left $L_X,$L_Y right $R_X,$R_Y jump $J_X,$J_Y kick $K_X,$K_Y"

adb exec-out screencap -p > frames/01_kickoff.png

echo "== jump button"
adb shell input tap "$J_X" "$J_Y"
sleep 1
adb exec-out screencap -p > frames/02_jump.png

echo "== shot attempts"
SCORED=0
for i in 1 2 3 4 5 6 7 8; do
  adb shell input swipe "$R_X" "$R_Y" "$R_X" "$R_Y" 1000
  sleep 0.4
  adb shell input tap "$K_X" "$K_Y"
  sleep 1.6
  adb exec-out screencap -p > "frames/03_shot_${i}.png"
  if adb logcat -d | grep -q "GOAL scorer=player"; then
    SCORED=1
    echo "SCORED_ON_ATTEMPT=$i"
    adb exec-out screencap -p > frames/04_goal.png
    sleep 1.0
    adb exec-out screencap -p > frames/05_ball_in_net.png
    break
  fi
  adb shell input swipe "$L_X" "$L_Y" "$L_X" "$L_Y" 400
  sleep 1.2
done

if [ "$SCORED" -eq 0 ]; then
  adb exec-out screencap -p > frames/04_goal.png
  sleep 1.0
  adb exec-out screencap -p > frames/05_ball_in_net.png
fi

echo "== rotation state"
adb shell dumpsys input | grep -i "SurfaceOrientation" | head -3 || true
adb logcat -d > logcat.txt
echo "== log evidence"
grep -E "GAME_BOOT|KICK|TOUCH_BUTTON|GOAL|BALL_RESTED_IN_NET|DIAG_NET" logcat.txt | tail -40 || true
echo "== files"
ls -la frames/ || true
echo "SCORED=$SCORED"
