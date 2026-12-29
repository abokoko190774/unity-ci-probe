#!/usr/bin/env bash
# A driver whose only job is to answer one question: when a finger drags to a corner,
# does the ball go where the finger went, and does the keeper move toward it?
#
# It is the behaviour twin of screen_sweep.sh. The sweep walks screens; this walks one
# behaviour and writes a marker for each thing it claims, so a green line here means the
# drag was measured, not that the code that should do it looks right.
#
# Every number below is read out of the app's own log, and every wait counts lines that
# appeared after the baseline, never "does the file contain X": the log is cumulative
# across relaunches and the previous process's lines would answer yes.
set -uo pipefail

PKG=com.abokoko.footballtrial
mkdir -p frames
RUNLOG=frames/aim.log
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

shot() { adb exec-out screencap -p > "frames/aim_$1.png" 2>/dev/null; }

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

# The shootout is five each and it is decided as soon as it cannot be caught, so a keeper
# who saves now ends it in four kicks - before this driver has taken its five cases. Start
# another one rather than measuring the menu.
reenter_shootout() {
  local i=0
  echo "REENTER shootout"
  tap $((SW / 2)) $((SH / 2))
  if ! wait_rect quick 40; then echo "REENTER_NO_MENU"; return 1; fi
  tap_rect shootout
  while [ "$i" -lt 120 ]; do
    if [ "$(count_of "SHOOTOUT_AIM turn=player")" -gt "$1" ]; then echo "REENTER_OK"; return 0; fi
    sleep 0.5; i=$((i + 1))
  done
  echo "REENTER_FAILED"
  return 1
}

# Wait for the next player aim, starting another shootout if this one has finished.
next_aim() {
  local n=$1 before
  before=$(count_of "SHOOTOUT_AIM turn=player")
  if wait_aim "$n"; then return 0; fi
  reenter_shootout "$before" || return 1
  return 0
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

# A person's drag is not a straight interpolation: the finger arrives at the corner and
# stays there for a moment before it lifts. adb's swipe cannot express the hold, so the
# gesture is built from three motionevents. If the device will not take them the caller
# falls back to a plain swipe and says which one it used.
drag_hold() {
  local dx=$1 dy=$2 hold=$3
  local x1=$((SW * 50 / 100)) y1=$((SH * 58 / 100))
  local x2=$((SW * (50 + dx) / 100)) y2=$((SH * (58 - dy) / 100))
  adb shell input motionevent DOWN $x1 $y1
  adb shell input motionevent MOVE $(((x1 + x2) / 2)) $(((y1 + y2) / 2))
  adb shell input motionevent MOVE $x2 $y2
  sleep "$hold"
  adb shell input motionevent UP $x2 $y2
}

# One corner: drag, strike, and read what the game says happened.
# take <label> <dx> <dy>
take() {
  local label=$1 dx=$2 dy=$3
  local s0 r0 k0 line aim kt res goal wide ball dz
  s0=$(count_of "SHOOTOUT_SHOT aim=")
  r0=$(count_of "SHOOTOUT_RESULT by=player")
  k0=$(count_of "KEEPER_FINAL")
  shot "${label}_aim_before"
  if [ "${5:-}" = "hold" ]; then
    drag_hold "$dx" "$dy" "${4:-0.12}"
    if ! wait_new "SHOOTOUT_SHOT aim=" 6 "$s0"; then
      echo "HUMAN_RELEASE_FALLBACK the device did not take motionevents, using a straight swipe"
      drag_aim "$dx" "$dy" 450
    fi
  else
    drag_aim "$dx" "$dy" "${4:-450}"
  fi
  if ! wait_new "SHOOTOUT_SHOT aim=" 15 "$s0"; then echo "AIM_${label}_NO_SHOT"; return 1; fi
  line=$(last_of "SHOOTOUT_SHOT aim=")
  echo "AIM_${label}_SHOT_LINE $line"
  aim=$(printf '%s' "$line" | sed -n 's/.*aim=\([-0-9.]*\).*/\1/p')
  kt=$(printf '%s' "$line" | sed -n 's/.*keeperTarget=\([-0-9.]*\).*/\1/p')
  shot "${label}_strike"
  shot "${label}_flight"
  wait_new "SHOOTOUT_RESULT by=player" 20 "$r0" || echo "AIM_${label}_NO_RESULT"
  res=$(last_of "SHOOTOUT_RESULT by=player")
  echo "AIM_${label}_RESULT_LINE $res"
  goal=$(printf '%s' "$res" | sed -n 's/.*goal=\([01]\).*/\1/p')
  wide=$(printf '%s' "$res" | sed -n 's/.*wide=\([A-Za-z]*\).*/\1/p')
  ball=$(printf '%s' "$res" | sed -n 's/.*ball=(\([-0-9.,]*\)).*/\1/p')
  dz=$(last_of "KEEPER_FINAL" | sed -n 's/.*dz=\([-0-9.]*\).*/\1/p')
  shot "${label}_result"
  echo "AIM_${label} aim=$aim keeperTarget=$kt keeperFinalDz=$dz goal=$goal wide=$wide ball=$ball"
  case "$label" in
    early) EARLY_DZ=$dz ;;
    human) HUMAN_DZ=$dz; HUMAN_GOAL=$goal ;;
    late)  LATE_DZ=$dz ;;
  esac
  # The side the finger went to, in screen terms: a drag right is dx>0.
  local want_side=0
  [ "$dx" -gt 0 ] && want_side=-1 || want_side=1
  # aim is the side the game aimed at; keeper and ball must agree with it, not with the finger.
  local as=$(awk -v a="$aim" 'BEGIN{ if (a+0 > 0.0) print 1; else if (a+0 < 0.0) print -1; else print 0 }')
  local bs
  bs=$(awk -v b="$ball" 'BEGIN{ split(b,p,","); v=p[3]+0; if (v>0) print 1; else if (v<0) print -1; else print 0 }')
  local ks=$(awk -v d="$dz" 'BEGIN{ if (d+0 > 0.0) print 1; else if (d+0 < 0.0) print -1; else print 0 }')
  echo "AIM_${label}_SIDES finger=$want_side aim=$as keeper=$ks ball=$bs"
  assert "${label}_aim_off_middle" "$(awk -v a="$aim" 'BEGIN{ v=a<0?-a:a; print (v>=2.5)?1:0 }')" "|aim|=$aim"
  assert "${label}_finger_matches_aim" "$(awk -v w="$want_side" -v a="$as" 'BEGIN{ print (w==a)?1:0 }')" "finger=$want_side aim=$as"
  if [ "$label" != "late" ]; then
    assert "${label}_keeper_moves_with_aim" "$(awk -v a="$as" -v k="$ks" -v d="$dz" 'BEGIN{ v=d<0?-d:d; print (a==k && v>=1.5)?1:0 }')" "aim=$as keeper=$ks dz=$dz"
  fi
  assert "${label}_ball_on_aimed_side" "$(awk -v a="$as" -v b="$bs" 'BEGIN{ print (a==b)?1:0 }')" "aim=$as ball=$bs"
  assert "${label}_goal" "$([ "$goal" = "1" ] && echo 1 || echo 0)" "goal=$goal wide=$wide ball=$ball"
}

EARLY_DZ=-
LATE_DZ=-
HUMAN_DZ=-
HUMAN_GOAL=-
FAILS=0
assert() {
  local name=$1 ok=$2 detail=$3
  if [ "$ok" = "1" ]; then
    echo "AIM_ASSERT $name PASS ($detail)"
    echo "AIM_ASSERT $name PASS ($detail)" >> frames/aim.txt
  else
    echo "AIM_ASSERT $name FAIL ($detail)"
    echo "AIM_ASSERT $name FAIL ($detail)" >> frames/aim.txt
    FAILS=$((FAILS + 1))
  fi
}
: > frames/aim.txt

echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "ACT=$ACT"

start_stream
launch ""

echo "== into the shootout"
# The mode menu's rects are logged when the menu draws, which is after the boot, not with
# it. Tapping a rect before its line exists is NO_RECT and the run ends with nothing
# measured: that is what the first attempt at this run did.
tap $((SW / 2)) $((SH / 2))
wait_rect() {
  local id=$1 i=0
  while [ "$i" -lt 120 ]; do
    if grep -q "MENU_RECT.* id=$id " "$LCF" 2>/dev/null; then return 0; fi
    sleep 0.5; i=$((i + 1))
  done
  return 1
}
wait_rect shootout || { echo "NO_MODES_MENU"; echo "AIM_CHECK_FAILED"; exit 1; }
echo "MODES_MENU_DRAWN"
tap_rect shootout
wait_aim 1 || { echo "AIM_NEVER_ASKED"; echo "AIM_CHECK_FAILED"; exit 1; }
echo "SHOOTOUT_AT_AIM=1"
shot "1_aim"

echo "== penalty 1: a normal drag (450 ms) right and high - the speed a player actually uses"
take right 26 9

echo "== penalty 2: a normal drag (450 ms) left and high"
next_aim 2 || echo "AIM_2_MISSING"
take left -26 9

echo "== the keeper: does he read a drag he watched, and miss one he did not?"
# A slow drag holds the reticle on the corner for the last part of a second, so the keeper
# should have read it and gone that way. A quick flick is over before he has seen it, so he
# should commit to where the reticle started. Both are the same corner from the same finger,
# and the difference between them is the whole of the skill in the mode.
next_aim 3 || echo "AIM_3_MISSING"
echo "-- slow drag, watched: he should read it"
take early 26 9 2000
echo "-- a person's drag: arrive, hold 120 ms, release - the case the table is judged on"
next_aim 4 || echo "AIM_4_MISSING"
take human 26 9 0.12 hold
echo "-- quick flick, unseen: he should be wrong"
next_aim 5 || echo "AIM_5_MISSING"
take late 26 9 150
# A case that never ran must not pass: "-" is not a measurement, and a late case that was
# never taken would otherwise satisfy "within 1.0 of where he started" by reading as zero.
if [ "$EARLY_DZ" = "-" ]; then echo "AIM_ASSERT early_is_read NOT_MEASURED"; FAILS=$((FAILS + 1)); else
  assert "early_is_read" "$(awk -v d="$EARLY_DZ" 'BEGIN{ v=d<0?-d:d; print (v>=1.5)?1:0 }')" "keeperDz=$EARLY_DZ"
fi
if [ "$LATE_DZ" = "-" ]; then echo "AIM_ASSERT late_is_not_read NOT_MEASURED"; FAILS=$((FAILS + 1)); else
  assert "late_is_not_read" "$(awk -v d="$LATE_DZ" 'BEGIN{ v=d<0?-d:d; print (v<=1.0)?1:0 }')" "keeperDz=$LATE_DZ"
fi

echo "== the pause card: does resuming fire a penalty nobody took?"
next_aim 6 || echo "AIM_6_MISSING"
s0=$(count_of "SHOOTOUT_SHOT aim=")
shot "3_before_pause"
tap "$P_X" "$P_Y"
sleep 1
shot "3_paused"
tap_rect resume
sleep 3
s1=$(count_of "SHOOTOUT_SHOT aim=")
PAUSE_RESUME_SHOT=$((s1 - s0))
# A pass here is worthless if the pause never opened: NO_RECT on the pause card's buttons
# is how the first attempt at this assertion passed for the wrong reason.
if grep -q "NO_RECT resume" "$LCF" 2>/dev/null; then PAUSE_RESUME_SHOT=-1; echo "PAUSE_CARD_NEVER_OPENED"; fi
echo "PAUSE_RESUME_SHOT=$PAUSE_RESUME_SHOT (shots taken after a pause and a resume with no drag)"
shot "3_after_resume"
assert "pause_resume_takes_no_penalty" "$([ "$PAUSE_RESUME_SHOT" -eq 0 ] && echo 1 || echo 0)" "shots=$PAUSE_RESUME_SHOT"

# The CPU's conversion, counted from this run rather than asserted from the source: it is
# the other half of whether the mode can be lost, and a number beats "unchanged".
CPUS=$(grep -c "SHOOTOUT_RESULT by=cpu" "$LCF" 2>/dev/null || true)
CPUG=$(grep "SHOOTOUT_RESULT by=cpu" "$LCF" 2>/dev/null | grep -c "goal=1" || true)
echo "CPU_CONVERSION goals=$CPUG of $CPUS"

echo "AIM_CHECKS_FAILED=$FAILS"
if [ "$FAILS" -ne 0 ]; then
  echo "AIM_CHECK_FAILED"
  exit 1
fi
echo "AIM_CHECK_PASSED"
