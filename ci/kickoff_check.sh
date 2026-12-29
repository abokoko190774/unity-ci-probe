#!/usr/bin/env bash
# A driver whose only job is to answer one question about the shape of a team: does it
# spread out and stay spread, or does it queue beside the ball?
#
# It starts a match and photographs it at kickoff, at ten seconds and at thirty, and beside
# each frame it prints the game's own CLUMP line - the widest distance between two of your
# six outfielders, and how many of them are within three metres of the ball. The frame is
# the picture and the number is the claim: a still cannot say whether the shape is growing.
set -uo pipefail


PKG=com.abokoko.footballtrial
mkdir -p frames
RUNLOG=frames/kickoff.log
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
start_stream() {
  : > "$LCF"
  adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
  LOGCAT_STREAM=$!
  sleep 1
}

SW=1280
SH=720
P_X=$((SW - SH * 51 / 720));  P_Y=$((SH * 51 / 720))

tap() { adb shell input swipe "$1" "$2" "$1" "$2" 110; }
count_of() { grep -c "$1" "$LCF" 2>/dev/null || true; }
last_of() { grep "$1" "$LCF" 2>/dev/null | tail -1; }

# The player's own gesture: from the middle of the pitch, toward a corner, released.
# dx and dy are percent of the screen, so drag_aim 26 9 is right and high.
drag_aim() { adb shell input swipe $((SW * 50 / 100)) $((SH * 58 / 100)) $((SW * (50 + $1) / 100)) $((SH * (58 - $2) / 100)) ${3:-450}; }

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

# Wait for the nth player aim, counting from the top of the file.
wait_aim() {
  local n=$1 i=0
  while [ "$i" -lt 120 ]; do
    if [ "$(count_of "SHOOTOUT_AIM turn=player")" -ge "$n" ]; then return 0; fi
    sleep 0.5; i=$((i + 1))
  done
  return 1
}

# Wait for a marker that appeared after base. Prints nothing; the caller reads the line.
wait_new() {
  local pat=$1 secs=$2 base=$3 i=0
  while [ "$i" -lt $((secs * 4)) ]; do
    if [ "$(count_of "$pat")" -gt "$base" ]; then return 0; fi
    sleep 0.25; i=$((i + 1))
  done
  return 1
}


echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "ACT=$ACT"

start_stream
launch ""

echo "== into a match"
tap $((SW / 2)) $((SH / 2))
wait_rect() {
  local id=$1 i=0
  while [ "$i" -lt 120 ]; do
    if grep -q "MENU_RECT.* id=$id " "$LCF" 2>/dev/null; then return 0; fi
    sleep 0.5; i=$((i + 1))
  done
  return 1
}
wait_rect quick || { echo "NO_MODES_MENU"; echo "KICKOFF_CHECK_FAILED"; exit 1; }
M0=$(count_of "MATCH_START")
tap_rect quick
i=0
while [ "$i" -lt 60 ]; do
  [ "$(count_of "MATCH_START")" -gt "$M0" ] && break
  sleep 0.5; i=$((i + 1))
done
echo "MATCH_STARTED=$([ "$(count_of "MATCH_START")" -gt "$M0" ] && echo 1 || echo 0)"

# The three ages he asked for. The frame is the picture; the CLUMP line beside it is the
# number, because a still cannot say whether the shape is growing.
shot "kickoff_t0"
echo "KICKOFF_T0 $(last_of 'CLUMP t=')"
sleep 10
shot "kickoff_t10"
echo "KICKOFF_T10 $(last_of 'CLUMP t=')"
# Two frames of the same running man a fraction of a second apart. A screencap takes about
# a third of a second on this emulator, which is a third of a jog cycle, so consecutive
# captures land on different leg positions if the legs are moving at all.
shot "run_a"
shot "run_b"
shot "run_c"
sleep 20
shot "kickoff_t30"
echo "KICKOFF_T30 $(last_of 'CLUMP t=')"
grep "CLUMP t=" "$LCF" > frames/clump.txt || true

# The claim: at kickoff the team is spread, and it stays spread instead of piling onto the
# ball. A spread that collapses between t=0 and t=30 is the queue coming back.
S0=$(grep "CLUMP t=" "$LCF" | head -1 | sed -n 's/.*homeSpread=\([0-9.]*\).*/\1/p')
S30=$(grep "CLUMP t=" "$LCF" | tail -1 | sed -n 's/.*homeSpread=\([0-9.]*\).*/\1/p')
N30=$(grep "CLUMP t=" "$LCF" | tail -1 | sed -n 's/.*homeNearBall=\([0-9]*\).*/\1/p')
echo "SPREAD_START=$S0 SPREAD_AT_30=$S30 NEAR_BALL_AT_30=$N30"
FAILS=0
[ -n "$S30" ] && awk -v s="$S30" 'BEGIN{ exit !(s >= 8) }' && echo "KICKOFF_ASSERT spread_at_30 PASS ($S30 m)" || { echo "KICKOFF_ASSERT spread_at_30 FAIL ($S30 m)"; FAILS=$((FAILS+1)); }
[ -n "$N30" ] && [ "$N30" -le 3 ] && echo "KICKOFF_ASSERT near_ball_at_30 PASS ($N30 of 6)" || { echo "KICKOFF_ASSERT near_ball_at_30 FAIL ($N30 of 6)"; FAILS=$((FAILS+1)); }
echo "KICKOFF_CHECKS_FAILED=$FAILS"
[ "$FAILS" -eq 0 ] && echo "KICKOFF_CHECK_PASSED" || { echo "KICKOFF_CHECK_FAILED"; exit 1; }
