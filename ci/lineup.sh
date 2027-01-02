#!/usr/bin/env bash
# The six men in a row, from the packaged APK, with each man's height on the screen printed
# beside the frame. The stage-1 claim is that they are six different men in size and build;
# this is the picture that answers it, and the numbers that stop the picture lying.
set -uo pipefail
PKG=com.abokoko.footballtrial
mkdir -p frames
: > frames/lineup.log
exec > >(tee -a frames/lineup.log) 2>&1
APK=$(ls apk/*.apk 2>/dev/null | head -1)
echo "== apk: $APK"
adb devices
adb wait-for-device
adb shell wm size 1280x720 || true
adb shell wm density 320 || true
adb shell input keyevent KEYCODE_WAKEUP || true
adb shell wm dismiss-keyguard || true
adb shell settings put global window_animation_scale 0 || true
adb shell settings put global transition_animation_scale 0 || true
adb shell settings put global animator_duration_scale 0 || true
LCF=frames/logcat_live.txt
: > "$LCF"
cleanup() { if [ -n "${LOGCAT_STREAM:-}" ]; then kill "$LOGCAT_STREAM" 2>/dev/null || true; fi; }
trap cleanup EXIT
adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
LOGCAT_STREAM=$!
sleep 1
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
# The emulator is still finishing its own boot when the install lands, and a window that
# arrives on top of the game before its first frame leaves the player unfocused and paused:
# the process is alive, the game never runs, and nothing is logged at all. So launch, then
# check that the game actually started running, and launch again if it did not.
# The first launch of an immersive app raises Android's "swipe up to exit fullscreen"
# confirmation, and that window takes focus. Unity does not run unfocused, so the player
# sits before its own Awake with nothing logged at all: three runs died exactly there.
adb shell settings put secure immersive_mode_confirmations confirmed || true
adb shell settings put global device_provisioned 1 || true
adb shell settings put secure user_setup_complete 1 || true
adb shell am force-stop com.android.sdksetup || true
sleep 10
launch() {
  adb shell am force-stop "$PKG" || true
  sleep 2
  adb shell am start -n "$ACT" --ez lineup true || true
  sleep 8
  adb shell input swipe 640 360 640 360 110 || true
}
# Waits for the game's own first line without touching the screen more than once in a
# while: a flood of input commands is its own way of starving a software-rendered emulator.
wait_boot() {
  local t=0
  while [ "$t" -lt "$1" ] && ! grep -q "SHADER_WARMUP" "$LCF" 2>/dev/null; do
    sleep 3; t=$((t + 3))
    if [ $((t % 15)) -eq 0 ] && ! grep -q "SHADER_WARMUP" "$LCF" 2>/dev/null; then
      adb shell input swipe 640 360 640 360 110 || true
    fi
  done
}
launch
wait_boot 90
if ! grep -q "SHADER_WARMUP" "$LCF" 2>/dev/null; then
  echo "== no game log after 90s, relaunching once"
  launch
  wait_boot 90
fi
echo "== started: warmup=$(grep -c 'SHADER_WARMUP' "$LCF" 2>/dev/null || echo 0) resumed=$(adb shell dumpsys activity activities | grep -m1 ResumedActivity | tr -d '\r' | sed 's/.*u0 //;s/ .*//')"
DEADLINE=$((SECONDS + 900))
while [ "$SECONDS" -lt "$DEADLINE" ]; do
  grep -q "LINEUP_DONE" "$LCF" 2>/dev/null && break
  if ! grep -q "MATCH_START" "$LCF" 2>/dev/null; then adb shell input swipe 640 243 640 243 110; fi
  sleep 1
done
echo "== waited ${SECONDS}s, unity lines: $(grep -c 'I/Unity' "$LCF" 2>/dev/null || echo 0), pid: $(adb shell pidof $PKG | tr -d '\r')"
echo "== shapes"
grep "BODY_SHAPE" "$LCF" | sed 's/.*I\/Unity   ( *[0-9]*): //' | head -14
echo "== lineup"
grep "LINEUP" "$LCF" | sed 's/.*I\/Unity   ( *[0-9]*): //'
adb pull "/storage/emulated/0/Android/data/$PKG/files/runframes/lineup.png" frames/lineup.png 2>&1 | sed 's/^/PULL /'
if head -c 4 frames/lineup.png | grep -q PNG; then echo "FRAME_OK lineup.png"; else echo "FRAME_MISSING"; fi
if grep -q "LINEUP_DONE" "$LCF"; then echo "LINEUP_PASSED"; else echo "LINEUP_FAILED"; exit 1; fi
