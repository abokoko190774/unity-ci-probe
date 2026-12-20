# SROMARABIA emulator probe - 2026-12-20T23:52:09Z

Run: https://github.com/abokoko190774/unity-ci-probe/actions/runs/50696147819

## APK
```
a5a75b233594c974a03ec497edee77118ad3e581eea6b8600024694a9db058bc  apk/srom.apk
     15 arm64-v8a
     15 armeabi-v7a
has_AndroidManifest True
package_strings ['cct.com.silkroad.arab', 'com.silkroad.arab', 'com.silkroad.arab.', 'com.silkroad.arab.androidx', 'com.silkroad.arab.fileprovider', 'com.silkroad.arab.firebaseinitprovider']
dex ['classes.dex', 'classes2.dex', 'classes3.dex']
il2cpp ['lib/arm64-v8a/libil2cpp.so', 'lib/armeabi-v7a/libil2cpp.so']
entries 30590
```

## AOSP x86_64 install attempt
```
ABILIST=x86_64
SDK=33
Filesystem       Size Used Avail Use% Mounted on
/dev/block/dm-32 5.8G 190M  5.4G   4% /storage/emulated/0/Android/obb
== install start 23:45:24
INSTALL_EXIT=1
Performing Streamed Install
adb: failed to install apk/srom.apk: Failure [INSTALL_FAILED_NO_MATCHING_ABIS: INSTALL_FAILED_NO_MATCHING_ABIS: Failed to extract native libraries, res=-113]

PKG_NOT_LISTED
== aosp done 23:46:26
```

## Play-Store x86_64 run
```
== abilist: x86_64
== sdk: 33
== model: sdk_gphone64_x86_64
Filesystem       Size Used Avail Use% Mounted on
/dev/block/dm-34 7.7G 553M  7.0G   8% /storage/emulated/0/Android/obb
== install start 23:49:07
INSTALL_EXIT=1
Performing Streamed Install
adb: failed to install apk/srom.apk: Failure [INSTALL_FAILED_NO_MATCHING_ABIS: INSTALL_FAILED_NO_MATCHING_ABIS: Failed to extract native libraries, res=-113]

PKG_NOT_LISTED
== install failed, stopping
```

## Frames
- 00_install_error.png 552992 bytes
- aosp_after_install.png 519828 bytes
