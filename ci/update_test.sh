#!/usr/bin/env bash
# Proves an update installs over the build already on the phone: install the old
# APK, then the new one with no uninstall in between, and show the package
# manager's own line for the result plus the version it ended up on.
set -uo pipefail

PKG=com.abokoko.footballtrial
OLD=$(ls old/*.apk 2>/dev/null | head -1)
NEW=$(ls new/*.apk 2>/dev/null | head -1)
LOG=update-test.log
: > "$LOG"

echo "== apk old: $OLD" | tee -a "$LOG"
echo "== apk new: $NEW" | tee -a "$LOG"
adb wait-for-device
adb shell settings put system accelerometer_rotation 0 || true
adb shell settings put system user_rotation 1 || true
adb shell settings put secure immersive_mode_confirmations confirmed || true

APKSIGNER=$(ls ${ANDROID_HOME:-$HOME/android-sdk}/build-tools/*/apksigner 2>/dev/null | tail -1)
for f in "$OLD" "$NEW"; do
  echo "== signer of $f" | tee -a "$LOG"
  if [ -n "$APKSIGNER" ]; then
    "$APKSIGNER" verify --print-certs "$f" 2>/dev/null | grep -iE "Signer #1 certificate (DN|SHA-256)" | tee -a "$LOG"
  else
    echo "NO_APKSIGNER" | tee -a "$LOG"
  fi
done

echo "== uninstall anything left from earlier runs" | tee -a "$LOG"
adb uninstall "$PKG" >/dev/null 2>&1 || true

echo "== install old" | tee -a "$LOG"
adb install -g "$OLD" 2>&1 | tee -a "$LOG"
adb shell dumpsys package "$PKG" | grep -E "versionCode|firstInstallTime|lastUpdateTime" | tee -a "$LOG"

echo "== launch old so it has run before the update" | tee -a "$LOG"
adb logcat -c || true
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || true
for i in $(seq 1 30); do
  if adb logcat -d | grep -q "GAME_BOOT"; then echo "OLD_BUILD_BOOTED after $((i * 2))s" | tee -a "$LOG"; break; fi
  sleep 2
done
sleep 3

echo "== install new OVER the old one, no uninstall" | tee -a "$LOG"
RESULT=$(adb install -r -g "$NEW" 2>&1)
echo "$RESULT" | tee -a "$LOG"

echo "== package state after the update" | tee -a "$LOG"
adb shell dumpsys package "$PKG" | grep -E "versionCode|firstInstallTime|lastUpdateTime" | tee -a "$LOG"

echo "== launch the updated build" | tee -a "$LOG"
adb logcat -c || true
adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1 || true
for i in $(seq 1 30); do
  if adb logcat -d | grep -q "GAME_BOOT"; then echo "UPDATED_BUILD_BOOTED after $((i * 2))s" | tee -a "$LOG"; break; fi
  sleep 2
done

if echo "$RESULT" | grep -q "Success"; then
  echo "UPDATE_INSTALLED_OVER_OLD=yes" | tee -a "$LOG"
else
  echo "UPDATE_INSTALLED_OVER_OLD=no" | tee -a "$LOG"
  exit 1
fi
