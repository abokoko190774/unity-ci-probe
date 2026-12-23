#!/usr/bin/env bash
# Installs the ARMAGEDDON APK and drives it on the emulator: menu, PLAY, walk,
# fire, then a short soak. Saves frames and logcat as evidence.
set +e

PKG=com.abokoko.armageddon
APK=$(find apk -name "*.apk" | head -1)
echo "APK=$APK"
[ -z "$APK" ] && { echo "NO_APK"; exit 1; }
mkdir -p frames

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
adb shell settings put secure immersive_mode_confirmations confirmed || true

adb uninstall "$PKG" >/dev/null 2>&1 || true
adb install -r -g "$APK" || { echo "INSTALL_FAILED"; exit 1; }
adb logcat -c || true
adb shell dumpsys package "$PKG" | grep -E "versionCode|versionName" | head -4 || true

adb shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 || true

BOOTED=0
for i in $(seq 1 45); do
  sleep 2
  if adb logcat -d | grep -q "GAME_BOOT"; then BOOTED=1; echo "BOOTED after $((i*2))s"; break; fi
  if [ $((i % 4)) -eq 0 ] && adb shell dumpsys window 2>/dev/null | grep -q "ImmersiveModeConfirmation"; then
    adb shell input tap 854 402 || true
  fi
done
[ "$BOOTED" = "0" ] && echo "NO_BOOT_LOG"
adb logcat -d | grep -E "GAME_BOOT|MENU_SHOWN" | head -5
adb exec-out screencap -p > frames/00_menu.png

# PLAY sits in the bottom row, left plate: x ~26% width, y ~18% up from the bottom.
adb shell input swipe 333 587 333 587 120
sleep 4
adb logcat -d | grep -q "PLAY_STARTED" && echo "PLAY_STARTED_OK" || echo "PLAY_DID_NOT_START"
adb exec-out screencap -p > frames/01_after_play.png

# walk forward: drag the left stick upward
adb shell input swipe 200 520 200 400 700
sleep 2
adb exec-out screencap -p > frames/02_walk.png

# hold FIRE for a burst
adb shell input swipe 1145 605 1145 605 900
sleep 1
adb exec-out screencap -p > frames/03_fire.png

# soak, then final frame
sleep 15
adb exec-out screencap -p > frames/04_after_15s.png

echo "--- DIAG ---"
adb logcat -d | grep -E "DIAG t=" | tail -8
echo "--- errors ---"
adb logcat -d | grep -E "FATAL|AndroidRuntime|Unity.*Exception|E/Unity" | tail -20
adb logcat -d > logcat.txt || true
ls -l frames
