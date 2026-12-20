#!/usr/bin/env bash
# Does a plain AOSP x86_64 Android 13 emulator accept this APK at all?
set -uo pipefail
LOG=probe/srom/aosp_install.log
mkdir -p probe/srom/latest/frames
{
  echo "ABILIST=$(adb shell getprop ro.product.cpu.abilist | tr -d '\r')"
  echo "SDK=$(adb shell getprop ro.build.version.sdk | tr -d '\r')"
  adb shell df -h /data | tail -2
} | tee "$LOG"
echo "== install start $(date -u +%H:%M:%S)" | tee -a "$LOG"
adb install -r apk/srom.apk > /tmp/aosp_install.out 2>&1
INST=$?
echo "INSTALL_EXIT=$INST" | tee -a "$LOG"
cat /tmp/aosp_install.out | tee -a "$LOG"
adb exec-out screencap -p > probe/srom/latest/frames/aosp_after_install.png || true
adb shell pm list packages | grep -i silkroad | tee -a "$LOG" || echo "PKG_NOT_LISTED" | tee -a "$LOG"
echo "== aosp done $(date -u +%H:%M:%S)" | tee -a "$LOG"
