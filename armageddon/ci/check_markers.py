#!/usr/bin/env python3
"""Every log marker the harness or the parent relies on must exist in the tree
before a bundle leaves my hands. A renamed or deleted marker breaks a check
silently, which is the same failure as a test that cannot fail."""
import pathlib, sys

MARKERS = [
    "GAME_BOOT", "MENU_SHOWN", "MENU_CLICK_BUTTON", "MENU_TAP_FALLBACK",
    "PLAY_STARTED", "UI_RECTS", "EVENTSYSTEM_READY", "DEATH_SCREEN",
    "DIAG t=", "SHOT mag=", "substeps=", " x=", " z=",
    "SHADOWS off=", "SHADOWS bias=", "SHADOWS intent read failed",
    "SHADOW_TIGHT on=", "FACE_ENEMY", "FRAMES frames=",
    "CITY instances=", "CITY_GROUND", "CITY_LIGHT", "WINDOW_REJECT",
    "SCALE_EYE", "SCALE_NEAREST", "SPAWN_CLEAR", "PLAYERPROFILE",
    "WEAPON_AXIS", "WEAPON_FIT", "VIEWMODEL_CAM",
    "AUDIO wind loop", "AUDIO music loop",
    "DAMAGE_NUM", "PAUSE_OPEN", "PAUSE_RESUME", "SETTINGS_OPEN", "ENEMY_STATE",
    "ENEMY_MODEL", "ENEMY_MESH", "ENEMY_FALLBACK", "ENEMY_ANIM", "ENEMY_BODY", "ENEMY_RIFLE", "ENEMY_POSE", "ENEMY_ANIMATOR", "ENEMY_COUNT", "WEAPON_LIGHT", "ENEMY_HURT", "PLAYER_MOVE", "PLAYER_WALKTEST", "WALKTEST_ADDED", "WALKTEST t=", "MOVE_PROBE", "TOUCH_STICK", "SPAWN_FACE", "ENEMY_FLASH", "WEAPON_FILL", "WEAPON_FRAME", "WEAPON_VARIANT", "WEAPON_MODEL", "ENEMY_FLASH_SKIPPED", "ENEMY_RENDERER", "ENEMY_RENDERER_COUNT", "PIXEL_PROBE",
    "ENEMY_WATCH", "SPAWN_ENEMY", "BUILDING_COLLIDERS", "SPAWN_OPEN", "yaw=",
]

src = "\n".join(p.read_text() for p in pathlib.Path("Assets/Scripts").rglob("*.cs"))
missing = [m for m in MARKERS if m not in src]
for m in missing:
    print(f"MISSING MARKER: {m}")
if missing:
    sys.exit(1)
print(f"MARKERS_OK all {len(MARKERS)} log markers present")
