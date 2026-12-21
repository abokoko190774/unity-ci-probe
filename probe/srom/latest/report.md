# Conclusion: SROMARABIA cannot run on a stock x86_64 cloud emulator

SROMARABIA is Silkroad Origin Mobile Arabia, package com.silkroad.arab, publisher GOSU ONLINE CORPORATION. The APK comes from the publisher's own download link, sromarabia.com/download (2,654,261,197 bytes, sha256 a5a75b233594c974a03ec497edee77118ad3e581eea6b8600024694a9db058bc).

What it is built from: Unity, IL2CPP. Native code is arm64-v8a and armeabi-v7a only, 15 libraries each, no x86 or x86_64 slice anywhere in the package. The activity is com.silkroad.arab/com.gihot.unityplugin.GihotGameActivity, and it bundles UniWebView, Firebase, AppsFlyer, Google Play Billing and the Facebook SDK.

What happened, in order:
1. Android 13 x86_64, plain AOSP image: refused. INSTALL_FAILED_NO_MATCHING_ABIS, "Failed to extract native libraries, res=-113". Device ABI list is x86_64.
2. Android 13 x86_64, Play Store image: same refusal. Its ABI list is also only x86_64, so it carries no ARM translation.
3. Android 11 (API 30) x86_64, which does carry ARM translation (ABI list x86_64,x86,arm64-v8a,armeabi-v7a,armeabi): the install succeeded, primaryCpuAbi=arm64-v8a, versionName 1.0.0, and the game launched into its own Unity activity. About 60 seconds later it died:

   F libc: Fatal signal 4 (SIGILL) ... in tid 7074 (Loading.AsyncRe), pid 6781 (m.silkroad.arab)
   ActivityTaskManager: Force finishing activity com.silkroad.arab/com.gihot.unityplugin.GihotGameActivity
   ActivityManager: Process com.silkroad.arab (pid 6781) has died

   SIGILL is an illegal instruction: the ARM binary translator reached machine code it cannot execute, in a loading thread. The screen stayed black for those 60 seconds (three identical 12 KB frames), and the frames from ten seconds later show the launcher, with the process gone.

So the game gets in the door on an ARM-translating emulator and is killed during loading. It never reaches a game world, an account screen, or any UI. There is nothing on a stock x86_64 cloud emulator to explore and nothing to drive with adb.

What would be needed instead: a real arm64 Android device (a phone), or an arm64 emulator on an arm64 host, or a paid ARM cloud device farm. An arm64 AVD on our x86 runners would run under full software emulation, and a 2.65 GB MMO at a few frames per second is not a test bed for anything.

On automation, as far as this run can establish: it is a Unity game drawing into one native surface, so there is no accessibility tree to read and no elements to target. Any automation would be image recognition plus taps at coordinates. That is a statement about the rendering model, not a tested result, because nothing ever rendered.

For the record: driving an online game with automation can get the player's account banned.

Nothing was purchased, no account was created, no credentials were entered, and nothing was published outside this private repository.

---

# Generated probe report

# SROMARABIA emulator probe - 2026-12-21T00:50:55Z

Run: https://github.com/abokoko190774/unity-ci-probe/actions/runs/50702438319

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

## probe/srom/api30_googleapis.log
```
== abilist: x86_64,x86,arm64-v8a,armeabi-v7a,armeabi
== image reports arm64 support
== sdk: 30
== model: sdk_gphone_x86_64
Filesystem      Size  Used Avail Use% Mounted on
/dev/block/dm-5 7.7G   39M  7.5G   1% /data/user/0
== install start 00:45:19
INSTALL_EXIT=0
Performing Streamed Install
Success
Performing Streamed Install
Success
package:com.silkroad.arab
== install done 00:47:14
== package abi
    codePath=/data/app/~~hiI07thNaFGolykg63hqvg==/com.silkroad.arab-dsUdTabp2zc4dGrFnb99xg==
    primaryCpuAbi=arm64-v8a
    secondaryCpuAbi=null
    versionName=1.0.0
package:/data/app/~~hiI07thNaFGolykg63hqvg==/com.silkroad.arab-dsUdTabp2zc4dGrFnb99xg==/base.apk
== launch
t=10s pid=6781 focus=  mCurrentFocus=Window{c955524 u0 com.silkroad.arab/com.gihot.unityplugin.GihotGameActivity}
t=20s pid=6781 focus=  mCurrentFocus=Window{c955524 u0 com.silkroad.arab/com.gihot.unityplugin.GihotGameActivity}
t=30s pid=6781 focus=  mCurrentFocus=Window{c955524 u0 com.silkroad.arab/com.gihot.unityplugin.GihotGameActivity}
t=40s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=50s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=60s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=70s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=80s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=90s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=100s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=110s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=120s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=130s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=140s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=150s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=160s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=170s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
t=180s pid=7109 focus=  mCurrentFocus=Window{5d20bb8 u0 com.google.android.apps.nexuslauncher/com.google.android.apps.nexuslauncher.NexusLauncherActivity}
== uiautomator dump
text=""
text="31°F"
text="Chrome"
text="Messages"
text="Monday, Dec 21"
uiautomator_node_count=25
== surface list
== input test: tap centre
md5 centre: 144c370e709a4979fafea2fae9327b77 144c370e709a4979fafea2fae9327b77 
== input test: swipe up from the bottom
== input test: tap bottom-right (usual attack button area)
== input test: back key
== log evidence
12-21 00:45:19.374  2147  2645 I GsaNativeCrashHandler: Loaded shared library: nativecrashreporter
12-21 00:45:32.856  2147  2638 W PhenotypeToGsaConfigs: Can't format flag AndroidGsaVelourJars__velour_crashtest_jar__name to integer.
12-21 00:45:41.542  2147  3618 E ACS.ResponseHandler: #onFatalError: com.google.android.apps.gsa.shared.speech.b.o: errorCode: 13, engine: 2
12-21 00:45:41.542  2147  3618 E ACS.ResponseHandler: com.google.android.apps.gsa.shared.util.b.e: ACS.ResponseHandler: #onFatalError: com.google.android.apps.gsa.shared.speech.b.o: errorCode: 13, engine: 2
12-21 00:45:42.113  2147  3135 E ACS.ResponseHandler: #onFatalError: com.google.android.apps.gsa.shared.speech.b.o: errorCode: 13, engine: 2
12-21 00:45:42.113  2147  3135 E ACS.ResponseHandler: com.google.android.apps.gsa.shared.util.b.e: ACS.ResponseHandler: #onFatalError: com.google.android.apps.gsa.shared.speech.b.o: errorCode: 13, engine: 2
12-21 00:45:43.124  2147  3134 E ACS.ResponseHandler: #onFatalError: com.google.android.apps.gsa.shared.speech.b.o: errorCode: 13, engine: 2
12-21 00:45:43.124  2147  3134 E ACS.ResponseHandler: com.google.android.apps.gsa.shared.util.b.e: ACS.ResponseHandler: #onFatalError: com.google.android.apps.gsa.shared.speech.b.o: errorCode: 13, engine: 2
12-21 00:45:46.443  2147  2496 W PhenotypeToGsaConfigs: Can't format flag AndroidGsaVelourJars__velour_crashtest_jar__name to integer.
12-21 00:45:47.669  3430  3494 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:14.319  4340  4374 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:14.346  4340  4374 I DynamiteModule: Considering local module com.google.android.gms.crash:0 and remote module com.google.android.gms.crash:215
12-21 00:46:14.346  4340  4374 I DynamiteModule: Selected remote version of com.google.android.gms.crash, version >= 215
12-21 00:46:14.346  4340  4374 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:14.513  4340  4374 I FirebaseCrashApiImpl: FirebaseCrashApiImpl created by ClassLoader ax[DexPathList[[zip file "/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/DynamiteModulesC.apk"],nativeLibraryDirectories=[/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/x86_64, /data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/arm64-v8a, /system/lib64, /system_ext/lib64]]]
12-21 00:46:14.513  4340  4374 I FirebaseCrash: FirebaseCrash reporting loaded - esr@920ae2b
12-21 00:46:14.534  4340  4375 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:14.653  4384  4417 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:14.669  4384  4417 I DynamiteModule: Considering local module com.google.android.gms.crash:0 and remote module com.google.android.gms.crash:215
12-21 00:46:14.669  4384  4417 I DynamiteModule: Selected remote version of com.google.android.gms.crash, version >= 215
12-21 00:46:14.669  4384  4417 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:14.702  4340  4375 I FirebaseCrashApiImpl: FirebaseCrash reporting API initialized
12-21 00:46:14.702  4340  4375 I FirebaseCrash: FirebaseCrash reporting initialized esr@920ae2b
12-21 00:46:14.702  4340  4375 W FirebaseCrashAnalytics: Unable to log event, missing Google Analytics for Firebase library
12-21 00:46:14.876  4384  4417 I FirebaseCrashApiImpl: FirebaseCrashApiImpl created by ClassLoader ax[DexPathList[[zip file "/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/DynamiteModulesC.apk"],nativeLibraryDirectories=[/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/x86_64, /data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/arm64-v8a, /system/lib64, /system_ext/lib64]]]
12-21 00:46:14.876  4384  4417 I FirebaseCrash: FirebaseCrash reporting loaded - cxy@920ae2b
12-21 00:46:14.939  4384  4418 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:15.181  4384  4418 I FirebaseCrashApiImpl: FirebaseCrash reporting API initialized
12-21 00:46:15.181  4384  4418 I FirebaseCrash: FirebaseCrash reporting initialized cxy@920ae2b
12-21 00:46:15.181  4384  4418 W FirebaseCrashAnalytics: Unable to log event, missing Google Analytics for Firebase library
12-21 00:46:15.814  2147  2779 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:23.847  4340  4763 I FirebaseCrash: Sending crashes
12-21 00:46:24.334  4384  4765 I FirebaseCrash: Sending crashes
12-21 00:46:24.370  2147  2523 W PhenotypeToGsaConfigs: Can't format flag AndroidGsaVelourJars__velour_crashtest_jar__name to integer.
12-21 00:46:34.026   525  1887 W BroadcastQueue: Skipping deliver [background] BroadcastRecord{9b6c1b1 u0 android.intent.action.PACKAGE_CHANGED} to ReceiverList{27d78c 3879 com.google.android.documentsui/10092/u0 remote:b3934bf}: process gone or crashing
12-21 00:46:38.925  5178  5208 I Bugle   : bugle_enable_primes_crash_metrics: true
12-21 00:46:42.273   525   589 W ActivityManager: Scheduling restart of crashed service com.google.android.gm/com.android.email.job.UpgradeJob$UpgradeJobService in 1000ms for connection
12-21 00:46:42.273   525   589 W ActivityManager: Scheduling restart of crashed service com.google.android.gm/com.android.email.job.BootCompletedJob$BootCompletedJobService in 11000ms for connection
12-21 00:46:42.274   525   589 W ActivityManager: Scheduling restart of crashed service com.google.android.gm/com.android.email.job.MigrateDaJob$MigrateDaJobService in 21000ms for connection
12-21 00:46:42.274   525   589 W ActivityManager: Scheduling restart of crashed service com.google.android.gm/.job.GmailInitialSetupJob$GmailInitialSetupJobService in 31000ms for connection
12-21 00:46:51.789  2147  2500 W PhenotypeToGsaConfigs: Can't format flag AndroidGsaVelourJars__velour_crashtest_jar__name to integer.
12-21 00:46:52.218  6247  6276 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:52.233  6247  6276 I DynamiteModule: Considering local module com.google.android.gms.crash:0 and remote module com.google.android.gms.crash:215
12-21 00:46:52.234  6247  6276 I DynamiteModule: Selected remote version of com.google.android.gms.crash, version >= 215
12-21 00:46:52.234  6247  6276 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:52.327  6247  6276 I FirebaseCrashApiImpl: FirebaseCrashApiImpl created by ClassLoader ax[DexPathList[[zip file "/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/DynamiteModulesC.apk"],nativeLibraryDirectories=[/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/x86_64, /data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/arm64-v8a, /system/lib64, /system_ext/lib64]]]
12-21 00:46:52.327  6247  6276 I FirebaseCrash: FirebaseCrash reporting loaded - esr@920ae2b
12-21 00:46:52.351  6247  6277 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:52.413  6247  6277 I FirebaseCrashApiImpl: FirebaseCrash reporting API initialized
12-21 00:46:52.413  6247  6277 I FirebaseCrash: FirebaseCrash reporting initialized esr@920ae2b
12-21 00:46:52.413  6247  6277 W FirebaseCrashAnalytics: Unable to log event, missing Google Analytics for Firebase library
12-21 00:46:52.546  2147  2496 W PhenotypeToGsaConfigs: Can't format flag AndroidGsaVelourJars__velour_crashtest_jar__name to integer.
12-21 00:46:53.022  5836  6340 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:53.130  6376  6405 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
12-21 00:46:53.142  6376  6405 I DynamiteModule: Considering local module com.google.android.gms.crash:0 and remote module com.google.android.gms.crash:215
12-21 00:46:53.145  6376  6405 I DynamiteModule: Selected remote version of com.google.android.gms.crash, version >= 215
12-21 00:46:53.145  6376  6405 V DynamiteModule: Dynamite loader version >= 2, using loadModule2NoCrashUtils
12-21 00:46:53.218  6376  6405 I FirebaseCrashApiImpl: FirebaseCrashApiImpl created by ClassLoader ax[DexPathList[[zip file "/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/DynamiteModulesC.apk"],nativeLibraryDirectories=[/data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/x86_64, /data/user_de/0/com.google.android.gms/app_chimera/m/00000004/n/arm64-v8a, /system/lib64, /system_ext/lib64]]]
12-21 00:46:53.218  6376  6405 I FirebaseCrash: FirebaseCrash reporting loaded - cxy@920ae2b
12-21 00:46:53.268  6376  6406 W DynamiteModule: Local module descriptor class for com.google.android.gms.crash not found.
== counts
unity_lines=39 crash_lines=0
== probe done 00:50:53
```

## probe/srom/aosp_install.log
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

## probe/srom/playstore_run.log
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
- 10_before_tap.png 597168 bytes
- 11_after_tap_centre.png 597168 bytes
- 12_after_swipe.png 224035 bytes
- 13_after_tap_br.png 224035 bytes
- 14_after_back.png 597175 bytes
- aosp_after_install.png 519828 bytes
- launch_01.png 12513 bytes
- launch_02.png 12513 bytes
- launch_03.png 12502 bytes
- launch_04.png 596537 bytes
- launch_05.png 597139 bytes
- launch_06.png 597139 bytes
- launch_07.png 597139 bytes
- launch_08.png 597139 bytes
- launch_09.png 597139 bytes
- launch_10.png 596972 bytes
- launch_11.png 596972 bytes
- launch_12.png 596972 bytes
- launch_13.png 596972 bytes
- launch_14.png 596972 bytes
- launch_15.png 596972 bytes
- launch_16.png 597168 bytes
- launch_17.png 597168 bytes
- launch_18.png 597168 bytes

