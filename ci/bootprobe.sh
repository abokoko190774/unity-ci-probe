#!/usr/bin/env bash
# Why does the packaged game never start running? The process comes up, the activity is
# resumed and focused, and not one line of the game's own log ever appears - so the stop is
# somewhere inside the player's own startup, before Awake. This does not guess: it takes the
# process's state, its per-thread wait channel, and a native backtrace, and prints them.
set -uo pipefail
PKG=com.abokoko.footballtrial
mkdir -p frames
: > frames/bootprobe.log
exec > >(tee -a frames/bootprobe.log) 2>&1
APK=$(ls apk/*.apk 2>/dev/null | head -1)
echo "== apk: $APK"
adb wait-for-device
adb shell wm size 1280x720 || true
adb shell wm density 320 || true
adb shell input keyevent KEYCODE_WAKEUP || true
adb shell wm dismiss-keyguard || true
LCF=frames/logcat_live.txt
: > "$LCF"
adb logcat -v time 2>/dev/null | while IFS= read -r __line; do printf '%s\n' "$__line" >> "$LCF"; done &
STREAM=$!
trap 'kill "$STREAM" 2>/dev/null || true' EXIT
sleep 1
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
adb shell settings put global device_provisioned 1 || true
adb shell settings put secure user_setup_complete 1 || true
sleep 8
ACT=$(adb shell cmd package resolve-activity --brief "$PKG" | tail -1 | tr -d '\r')
adb shell am force-stop "$PKG" || true
sleep 2
adb shell am start -n "$ACT" || true
sleep 45
PID=$(adb shell pidof "$PKG" | tr -d '\r' | tr ' ' '\n' | head -1)
echo "== pid=$PID"
echo "== unity lines: $(grep -c 'I/Unity' "$LCF" 2>/dev/null || echo 0)"
echo "== focus: $(adb shell dumpsys window 2>/dev/null | grep -m1 mCurrentFocus | tr -d '\r')"
echo "== top"
adb shell top -b -n 1 -o PID,%CPU,%MEM,TIME+,ARGS 2>/dev/null | head -12
echo "== proc status"
adb shell "cat /proc/$PID/status 2>/dev/null | head -8"
echo "== threads: name and wait channel"
adb shell 'for t in /proc/'"$PID"'/task/*; do printf "%s " "$(cat $t/comm 2>/dev/null)"; cat $t/wchan 2>/dev/null; echo; done' 2>/dev/null | head -50
echo "== kernel stack of the main thread"
adb shell "cat /proc/$PID/task/$PID/stack 2>/dev/null" | head -20
echo "== thread states"
adb shell "ps -T -p $PID -o PID,TID,STAT,PCY,NAME 2>/dev/null" | head -30
echo "== graphics lines from the log"
grep -a "swiftshader\|SwiftShader\|libEGL\|GLES\|vulkan\|Vulkan" "$LCF" 2>/dev/null | grep -av HostConnection | tail -12
echo "== last 15 unity lines"
grep -a "I/Unity\|E/Unity\|W/Unity" "$LCF" 2>/dev/null | sed 's/.*Unity   ( *[0-9]*): //' | tail -15
adb root >/dev/null 2>&1 || true
sleep 4
echo "== native backtrace of the main thread"
adb shell "debuggerd -b $PID" 2>&1 | head -150
echo "== gfxinfo"
adb shell dumpsys gfxinfo "$PKG" 2>/dev/null | head -25
echo "== BOOTPROBE_END"
