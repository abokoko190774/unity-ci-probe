#!/usr/bin/env bash
# Installs the APK that the build job produced and drives it on the emulator:
# real touches on the on-screen buttons, then screenshots plus logcat evidence.
# The script reads the game's own DIAG lines to steer towards the ball, so the
# run is a genuine "play with the buttons" test rather than a fixed tap pattern.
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

for i in $(seq 1 60); do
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
for i in $(seq 1 60); do
  if adb logcat -d | grep -q "DIAG t="; then FRAMES=1; echo "FIRST_FRAME after $((i * 2))s"; break; fi
  sleep 2
done
[ "$FRAMES" -eq 0 ] && echo "NO_FIRST_FRAME"
adb shell dumpsys window 2>/dev/null | grep -m2 -E "mCurrentFocus|mFocusedApp" || true
sleep 6

LAST=$(adb logcat -d | grep "DIAG t=" | tail -1)
[ -z "$LAST" ] && LAST=$(adb logcat -d | grep -m1 "GAME_BOOT")
SW=$(printf '%s' "$LAST" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\1/p')
SH=$(printf '%s' "$LAST" | sed -n 's/.*screen=\([0-9]*\)x\([0-9]*\).*/\2/p')
SW=${SW:-1280}
SH=${SH:-720}
echo "== screen ${SW}x${SH}"
L_X=$((SW * 80 / 1000));  L_Y=$((SH * 840 / 1000))
R_X=$((SW * 210 / 1000)); R_Y=$((SH * 840 / 1000))
J_X=$((SW * 700 / 1000)); J_Y=$((SH * 860 / 1000))
K_X=$((SW * 870 / 1000)); K_Y=$((SH * 840 / 1000))
echo "== left $L_X,$L_Y right $R_X,$R_Y jump $J_X,$J_Y kick $K_X,$K_Y"

echo "== start screen"
adb exec-out screencap -p > frames/00_start.png
grep -q "MATCH_START" <(adb logcat -d) && echo "MATCH_ALREADY_STARTED" || echo "START_SCREEN_SHOWN"
adb shell input swipe $((SW / 2)) $((SH / 2)) $((SW / 2)) $((SH / 2)) 120
sleep 2
adb logcat -d | grep -q "MATCH_START" && echo "MATCH_STARTED_ON_TAP" || echo "MATCH_DID_NOT_START"
adb exec-out screencap -p > frames/01_kickoff.png

echo "== pause screen"
P_X=$((SW - SH * 85 / 2000 - SH * 30 / 1000))
P_Y=$((SH * 35 / 1000 + SH * 42 / 1000))
adb shell input swipe "$P_X" "$P_Y" "$P_X" "$P_Y" 120
sleep 1
adb exec-out screencap -p > frames/02b_pause.png
adb logcat -d | grep -q "MATCH_PAUSE paused=True" && echo "PAUSE_SHOWN" || echo "PAUSE_FAILED"
adb shell input swipe $((SW / 2)) $((SH * 575 / 1000)) $((SW / 2)) $((SH * 575 / 1000)) 120
sleep 1
adb logcat -d | grep -q "MATCH_PAUSE paused=False" && echo "RESUMED" || echo "RESUME_FAILED"

echo "== jump button"
adb shell input swipe "$J_X" "$J_Y" "$J_X" "$J_Y" 300
sleep 1
adb exec-out screencap -p > frames/02_jump.png

# Hold a direction button for a while, the way a finger would.
hold() { adb shell input swipe "$1" "$2" "$1" "$2" "$3"; }
press() { adb shell input swipe "$1" "$2" "$1" "$2" 250; }

# A short clip of the player running, so the motion itself can be judged and not
# just a still. Best effort: some emulator images have no working encoder.
echo "== motion clip"
adb shell screenrecord --time-limit 8 --bit-rate 2500000 --size 1280x720 /sdcard/play.mp4 &
REC=$!
sleep 1
hold "$R_X" "$R_Y" 2500
hold "$L_X" "$L_Y" 2500
wait $REC 2>/dev/null || true
adb pull /sdcard/play.mp4 frames/play.mp4 >/dev/null 2>&1 && echo "VIDEO_CAPTURED" || echo "NO_VIDEO"

echo "== play towards the ball and shoot"
SCORED=0
PLAYER_GOAL=0
REST_BEFORE=$(adb logcat -d | grep -c "BALL_RESTED_IN_NET")
for i in $(seq 1 60); do
  LAST=$(adb logcat -d | grep "DIAG t=" | tail -1)
  BX=$(printf '%s' "$LAST" | sed -n 's/.*ball=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\1/p')
  BZ=$(printf '%s' "$LAST" | sed -n 's/.*ball=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\3/p')
  PX=$(printf '%s' "$LAST" | sed -n 's/.*player=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\1/p')
  PZ=$(printf '%s' "$LAST" | sed -n 's/.*player=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\3/p')
  BX=${BX:-0}; BZ=${BZ:-0}; PX=${PX:--2.6}; PZ=${PZ:-0}
  GAP=$(awk -v bx="$BX" -v bz="$BZ" -v px="$PX" -v pz="$PZ" 'BEGIN{dx=bx-px; dz=bz-pz; printf "%.2f", sqrt(dx*dx+dz*dz)}')
  GAPX=$(awk -v b="$BX" -v p="$PX" 'BEGIN{d=b-p; print (d<0?-d:d)}')
  echo "-- step $i ball=($BX,$BZ) player=($PX,$PZ) gap=$GAP gap_x=$GAPX"
  if awk -v g="$GAP" -v b="$BX" -v p="$PX" 'BEGIN{exit !((g < 1.8 && p < b + 0.3 && b > -2) || (g < 2.6 && p < b + 0.3 && b > 7))}'; then
    echo "-- in reach and behind the ball: shooting"
    REST_BASE=$(adb logcat -d | grep -c "BALL_RESTED_IN_NET")
    press "$K_X" "$K_Y"
    adb exec-out screencap -p > "frames/03_shot_${i}_1.png"
    press "$K_X" "$K_Y"
    sleep 0.3
    adb exec-out screencap -p > "frames/03_shot_${i}_2.png"
    adb exec-out screencap -p > "frames/03_shot_${i}_3.png"
    if adb logcat -d | grep -q "GOAL scorer=player lastTouch=player"; then
      PLAYER_GOAL=1
      echo "PLAYER_GOAL_ON_STEP=$i"
      adb exec-out screencap -p > frames/04_goal.png
      # The goal phase lasts 4 s before kickoff, so the net evidence shot is taken
      # inside it: a frame of the ball actually held by the net.
      sleep 0.7
      adb exec-out screencap -p > frames/04b_net.png
      REST=0
      for w in $(seq 1 6); do
        NOW=$(adb logcat -d | grep -c "BALL_RESTED_IN_NET")
        if [ "$NOW" -gt "$REST_BASE" ]; then REST=1; break; fi
        sleep 0.5
      done
      echo "REST_AFTER_PLAYER_GOAL=$REST"
      adb exec-out screencap -p > frames/05_ball_in_net.png
      break
    fi
  elif awk -v g="$GAP" -v b="$BX" 'BEGIN{exit !(g < 1.4 && b <= -4)}'; then
    echo "-- own half: clearing it"
    press "$K_X" "$K_Y"
    sleep 0.5
  elif awk -v g="$GAP" -v b="$BX" -v p="$PX" 'BEGIN{exit !(g < 1.2 && p > b + 0.3)}'; then
    echo "-- on the wrong side of the ball: stepping back"
    hold "$L_X" "$L_Y" 250
  else
    MS=$(awk -v g="$GAP" 'BEGIN{ms=int(g/4.0*1000); if(ms>500)ms=500; if(ms<200)ms=200; print ms}')
    if awk -v b="$BX" -v p="$PX" 'BEGIN{exit !(b > p)}'; then
      hold "$R_X" "$R_Y" "$MS"
    else
      hold "$L_X" "$L_Y" "$MS"
    fi
    sleep 0.1
  fi
done
if adb logcat -d | grep -q "GOAL scorer=player"; then SCORED=1; fi

echo "== final frames"
adb exec-out screencap -p > frames/06_final.png

echo "== rotation state"
adb shell dumpsys input | grep -i "SurfaceOrientation" | head -3 || true
adb logcat -d > logcat.txt
echo "== log evidence"
grep -E "GAME_BOOT|KICK|TOUCH_BUTTON|GOAL|BALL_RESTED_IN_NET|DIAG_NET|BALL_ESCAPED_CAGE" logcat.txt | tail -40 || true
echo "== last diag"
grep "DIAG t=" logcat.txt | tail -3 || true
echo "== diag ball path"
grep "DIAG t=" logcat.txt | sed -n 's/.*ball=(\([-0-9.]*\),\([-0-9.]*\),\([-0-9.]*\).*/\1 \2 \3/p' | awk 'NR%4==1' | head -40 || true
echo "== counts"
echo "player_goals=$(grep -c 'GOAL scorer=player lastTouch=player' logcat.txt) player_kicks=$(grep -c 'KICK by=player' logcat.txt) opponent_kicks=$(grep -c 'KICK by=opponent' logcat.txt) goals=$(grep -c 'GOAL ' logcat.txt) rested=$(grep -c 'BALL_RESTED_IN_NET' logcat.txt) touch_jump=$(grep -c 'id=jump' logcat.txt) touch_kick=$(grep -c 'id=kick' logcat.txt)"
echo "== files"
ls -la frames/ | head -20 || true
echo "SCORED=$SCORED"
echo "PLAYER_GOAL=$PLAYER_GOAL"
