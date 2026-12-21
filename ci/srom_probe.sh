#!/usr/bin/env bash
# Installs the official SROMARABIA APK on a Play-Store x86_64 Android 13 image
# (which can translate arm64 code), launches it, screenshots the load, dumps the
# UI tree, and fires real adb taps/swipes/back to see whether input lands.
set -uo pipefail
F=${PROBE_FRAMES:-probe/srom/latest/frames}
mkdir -p "$F"
LOG=${PROBE_LOG:-probe/srom/playstore_run.log}
: > "$LOG"
say() { echo "$@"; echo "$@" >> "$LOG"; }
PKG=com.silkroad.arab

ABIS=$(adb shell getprop ro.product.cpu.abilist | tr -d '\r')
say "== abilist: $ABIS"
case "$ABIS" in
  *arm64*) say "== image reports arm64 support" ;;
  *) say "NO_ARM_ABI_SUPPORT: this image exposes only $ABIS, so an arm64-only APK cannot install"; exit 0 ;;
esac
say "== sdk: $(adb shell getprop ro.build.version.sdk | tr -d '\r')"
say "== model: $(adb shell getprop ro.product.model | tr -d '\r')"
adb shell df -h /data | tail -2 >> "$LOG"
adb shell settings put global window_animation_scale 0 || true
adb shell settings put global transition_animation_scale 0 || true
adb shell settings put global animator_duration_scale 0 || true
adb shell settings put secure immersive_mode_confirmations confirmed || true
adb shell input keyevent KEYCODE_WAKEUP || true
adb shell wm dismiss-keyguard || true
adb logcat -c || true

say "== install start $(date -u +%H:%M:%S)"
adb install -r -g apk/srom.apk > /tmp/ps_install.out 2>&1
INST=$?
say "INSTALL_EXIT=$INST"
cat /tmp/ps_install.out >> "$LOG"
if [ "$INST" -ne 0 ]; then
  say "== retry forcing the 32-bit ARM slice (armeabi-v7a)"
  adb install -r -g --abi armeabi-v7a apk/srom.apk > /tmp/ps_install2.out 2>&1
  INST=$?
  say "INSTALL_EXIT_V7A=$INST"
  cat /tmp/ps_install2.out >> "$LOG"
fi
cat /tmp/ps_install.out >> "$LOG"
adb shell pm list packages | grep -i silkroad >> "$LOG" 2>&1 || echo "PKG_NOT_LISTED" >> "$LOG"
if [ "$INST" -ne 0 ]; then
  adb exec-out screencap -p > "$F/00_install_error.png" || true
  adb logcat -d > probe/srom/latest/logcat.txt || true
  say "== install failed, stopping"
  exit 0
fi
say "== install done $(date -u +%H:%M:%S)"
say "== package abi"
adb shell dumpsys package $PKG 2>/dev/null | grep -i -E 'primaryCpuAbi|secondaryCpuAbi|codePath|versionName' | head -8 | tee -a "$LOG" || true
adb shell pm path $PKG | tee -a "$LOG" || true

say "== launch"
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 > /dev/null 2>&1 || true
for i in $(seq 1 18); do
  sleep 10
  adb exec-out screencap -p > "$F/launch_$(printf %02d "$i").png" || true
  FOCUS=$(adb shell dumpsys window 2>/dev/null | grep -m1 mCurrentFocus | tr -d '\r')
  PID=$(adb shell pidof "$PKG" | tr -d '\r')
  say "t=$((i * 10))s pid=$PID focus=$FOCUS"
done

say "== uiautomator dump"
adb shell uiautomator dump /sdcard/ui.xml > /dev/null 2>&1 && adb shell cat /sdcard/ui.xml > probe/srom/latest/ui_dump.xml || echo "UI_DUMP_FAILED" >> "$LOG"
grep -o 'text="[^"]*"' probe/srom/latest/ui_dump.xml 2>/dev/null | sort -u | head -30 | tee -a "$LOG" || true
say "uiautomator_node_count=$(grep -o '<node' probe/srom/latest/ui_dump.xml 2>/dev/null | wc -l)"

say "== surface list"
adb shell dumpsys SurfaceFlinger --list 2>/dev/null | grep -i -E 'unity|silkroad|surfaceview' | head -10 | tee -a "$LOG" || true

say "== input test: tap centre"
adb exec-out screencap -p > "$F/10_before_tap.png" || true
adb shell input tap 540 1200 || true
sleep 4
adb exec-out screencap -p > "$F/11_after_tap_centre.png" || true
say "md5 centre: $(md5sum "$F/10_before_tap.png" "$F/11_after_tap_centre.png" | awk '{print $1}' | tr '\n' ' ')"

say "== input test: swipe up from the bottom"
adb shell input swipe 540 2000 540 900 400 || true
sleep 4
adb exec-out screencap -p > "$F/12_after_swipe.png" || true

say "== input test: tap bottom-right (usual attack button area)"
adb shell input tap 950 2100 || true
sleep 4
adb exec-out screencap -p > "$F/13_after_tap_br.png" || true

say "== input test: back key"
adb shell input keyevent 4 || true
sleep 3
adb exec-out screencap -p > "$F/14_after_back.png" || true

adb logcat -d > probe/srom/latest/logcat.txt || true
say "== log evidence"
grep -i -E 'silkroad|unity|il2cpp|SIGSEGV|FATAL|crash|DllNotFound|ndk_translation|houdini|mono' probe/srom/latest/logcat.txt | head -60 | tee -a "$LOG" || true
say "== counts"
say "unity_lines=$(grep -ci unity probe/srom/latest/logcat.txt) crash_lines=$(grep -ciE 'FATAL EXCEPTION|signal 11|SIGSEGV' probe/srom/latest/logcat.txt)"
ls -la "$F" | head -40
say "== probe done $(date -u +%H:%M:%S)"
