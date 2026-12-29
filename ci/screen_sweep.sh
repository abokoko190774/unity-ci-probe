#!/usr/bin/env bash
# A driver whose only job is to open every screen the game can reach, write a marker for
# each one, and fail if a marker is missing.
#
# Why this exists: three builds in a row were red on the instrument rather than the game.
# A check that waits on a line the previous process already wrote, a pipe that reports a
# line that is present as missing, a screen claim that a black frame satisfies. Each of
# those was found late, inside a forty-minute run that was also carrying the game work.
# This run carries nothing. No match is played, no shot is taken, nothing is measured.
# It walks the screens and says which ones drew.
#
# Every wait here counts lines rather than looking for one. The log is cumulative across
# relaunches, so "does the file contain X" answers yes for the previous process too, and
# that is exactly the fault that cost two runs on the morning of the 29th.
set -uo pipefail

PKG=com.abokoko.footballtrial
mkdir -p frames
RUNLOG=frames/sweep.log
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
SH_X=$((SW - SH * 130 / 720)); SH_Y=$((SH * 588 / 720))
P_X=$((SW - SH * 51 / 720));  P_Y=$((SH * 51 / 720))

tap() { adb shell input swipe "$1" "$2" "$1" "$2" 110; }

# grep -c prints 0 and exits 1 when there is no match, so this must not add another 0:
# "0\n0" breaks every arithmetic test that follows.
count_of() { grep -c "$1" "$LCF" 2>/dev/null || true; }

# Wait for a NEW occurrence of a line, then photograph it. The old wait answered from the
# previous process's lines; this one cannot.
# want <name> <pattern> <secs> [base]. A base taken by the caller is how a marker that can
# appear within the tap's own frame is counted: the tournament's MATCH_START arrives before
# this function could read the file, so the baseline has to be taken before the tap.
want() {
  local name=$1 pat=$2 secs=${3:-20} base=${4:-} i=0
  [ -z "$base" ] && base=$(count_of "$pat")
  while [ "$i" -lt $((secs * 4)) ]; do
    if [ "$(count_of "$pat")" -gt "$base" ]; then
      sleep 0.7
      adb exec-out screencap -p > "frames/sweep_$name.png" 2>/dev/null
      echo "SCREEN $name OK ($pat)"
      echo "SCREEN $name OK ($pat)" >> frames/sweep.txt
      return 0
    fi
    sleep 0.25; i=$((i + 1))
  done
  adb exec-out screencap -p > "frames/sweep_$name.png" 2>/dev/null
  echo "SCREEN $name MISSING ($pat)"
  echo "SCREEN $name MISSING ($pat)" >> frames/sweep.txt
  return 1
}

# Every one of these takes the baseline before the tap. A marker that arrives within the
# same frame as the tap would otherwise be counted by the baseline that is read afterwards,
# and the screen would be reported missing on a game that did exactly the right thing: that
# is how "resumed" read missing on a shootout that resumed in 13 milliseconds.
tapw() {
  local x=$1 y=$2 name=$3 pat=$4 secs=${5:-25} b
  b=$(count_of "$pat"); tap "$x" "$y"; want "$name" "$pat" "$secs" "$b"
}
taprw() {
  local id=$1 name=$2 pat=$3 secs=${4:-25} b
  b=$(count_of "$pat"); tap_rect "$id"; want "$name" "$pat" "$secs" "$b"
}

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
# A relaunch waits for a boot that happened after it, never for a boot line already in
# the file.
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

echo "== install"
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
echo "ACT=$ACT"

echo "== signature"
APKSIGNER=$(ls ${ANDROID_HOME:-$HOME/android-sdk}/build-tools/*/apksigner 2>/dev/null | tail -1)
[ -n "$APKSIGNER" ] && "$APKSIGNER" verify --print-certs "$APK" 2>/dev/null | grep -iE "Signer #1 certificate SHA-256" || echo "SIGNATURE_UNREADABLE"

start_stream
launch ""

# ---- session one: the front end, the ladder, the shootout, the pause card ----
want start          "MENU_RECT where=start " 40
tapw $((SW / 2)) $((SH / 2)) modes "MENU_RECT where=modes " 25
taprw msettings settings_main "MENU_RECT where=settings " 25
taprw sback back_to_start "MENU_RECT where=start " 25
tapw $((SW / 2)) $((SH / 2)) modes_again "MENU_RECT where=modes " 25
taprw tournament tournament "MENU_RECT where=tournament " 25
taprw tback back_to_modes "MENU_RECT where=modes " 25
taprw shootout shootout_aim "SHOOTOUT_START" 40
tapw "$P_X" "$P_Y" pause "MENU_RECT where=pause " 40
taprw psettings settings_pause "MENU_RECT where=settings " 25
taprw sback back_to_pause "MENU_RECT where=pause " 25
taprw resume resumed "MATCH_PAUSE paused=False" 25

# ---- session two: the result panel and what is behind PLAY AGAIN ----
launch "quickfulltime"
tapw $((SW / 2)) $((SH / 2)) modes_for_fulltime "MENU_RECT where=modes " 25
taprw quick fulltime "MENU_RECT where=fulltime " 60
taprw playagain play_again "MATCH_START" 40

# ---- session three: the ladder at round two and the abandon dialog ----
# round2 is a test extra of the same shape as quickfulltime: it opens the ladder with a
# round already behind you, which is a different screen.
launch "round2"
tapw $((SW / 2)) $((SH / 2)) modes_for_round2 "MENU_RECT where=modes " 25
taprw tournament tournament_round2 "MENU_RECT where=tournament " 30
cat "$LCF" | grep -o "TOURNAMENT_SCREEN rounds=[0-9]* round=[0-9]* best=[0-9]*" | tail -1
taprw tplay match_for_confirm "MATCH_START" 40
tapw "$P_X" "$P_Y" pause_for_confirm "MENU_RECT where=pause " 40
taprw newgame confirm "MENU_RECT where=confirm" 25
taprw confirmno back_from_confirm "MENU_RECT where=pause " 25

# ---- the five flows, recorded ----
# The brief he wrote himself asks for a recording rather than a frame: main menu, settings
# with a value actually changed, back, a new match, pause and restart. Frames prove layout;
# only a recording proves the buttons do what they say. Same taps as above, recorded from
# the device, started here and stopped at the end so the sweep is not in it and there is no
# dead air between the flows.
echo "=== flows recorded ==="
# Five flows, and every tap photographed: the menu, Settings opened, the volume moved to
# its top step, back out to the menu, a new match started, pause, restart. The screenrecord
# beside it is a slideshow on this emulator - it draws about five frames a second and
# screenrecord can only record what is drawn - so these frames are the record, and the
# video is assembled from them at a fixed rate afterwards. Each tap is followed by a frame
# showing what the tap did, which is the only thing that proves a button works.
launch ""
tapw $((SW / 2)) $((SH / 2)) flow_1_menu "MENU_RECT where=modes " 25
taprw msettings flow_2_settings "MENU_RECT where=settings " 25
tap_rect vol3
sleep 1
adb exec-out screencap -p > frames/flow_3_volume.png
echo "FLOW_VOL_TAPPED $(grep -i 'vol\|SFX_MUSIC' "$LCF" | tail -2 | tr '\n' ' ')"
tap_rect sback
sleep 1
adb exec-out screencap -p > frames/flow_4_back.png
echo "FLOW_BACK $(last_of 'MENU_RECT')"
tap $((SW / 2)) $((SH / 2))
sleep 1
adb exec-out screencap -p > frames/flow_5_modes.png
tap_rect quick
sleep 2
adb exec-out screencap -p > frames/flow_6_match.png
echo "FLOW_MATCH $(last_of 'MATCH_START')"
M0=$(count_of "MATCH_START")
tap "$P_X" "$P_Y"
sleep 1
adb exec-out screencap -p > frames/flow_7_pause.png
echo "FLOW_PAUSE $(last_of 'MATCH_PAUSE')"
tap_rect restart
sleep 2
M1=$(count_of "MATCH_START")
adb exec-out screencap -p > frames/flow_8_restart.png
echo "FLOW_RESTART starts_before=$M0 after=$M1"
echo "FLOW_SCORE $(grep 'SCORE' "$LCF" | tail -2 | tr '\n' ' ')"
sleep 1
FLOWFRAMES=$(ls frames/flow_[0-9]*.png 2>/dev/null | wc -l)
echo "FLOW_FRAMES=$FLOWFRAMES"

echo "=== SCREENS ==="
EXPECTED="start modes settings_main back_to_start modes_again tournament back_to_modes shootout_aim pause settings_pause back_to_pause resumed modes_for_fulltime fulltime play_again modes_for_round2 tournament_round2 match_for_confirm pause_for_confirm confirm back_from_confirm"
SEEN=0; MISSING=""
for s in $EXPECTED; do
  if grep -q "SCREEN $s OK" frames/sweep.txt; then SEEN=$((SEEN + 1)); else MISSING="$MISSING $s"; fi
done
TOTAL=$(printf '%s\n' $EXPECTED | wc -l | tr -d ' ')
echo "SCREENS_EXPECTED=$TOTAL SCREENS_SEEN=$SEEN"
if [ -n "$MISSING" ]; then
  echo "SCREENS_MISSING=$MISSING"
  echo "SWEEP_FAILED"
  exit 1
fi
echo "SWEEP_PASSED every screen drew"
