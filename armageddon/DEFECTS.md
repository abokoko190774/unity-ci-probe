# Open defects

## D1 - the enemy charges instead of fighting (gameplay, not art)

**Evidence, from two launches of the code28 build (run 51656000232, test 51663774151):**

```
FACE_ENEMY      name=Enemy5 dist=23.2 onscreen=True screen=640,360 pos=-20.8,0.0,4.2 held=0.8
FACE_ENEMY_DONE name=Enemy5 dist=16.2 onscreen=True screen=640,360 pos=-14.6,0.0,1.2 held=7.2

FACE_ENEMY      name=Enemy5 dist=5.4 onscreen=True screen=640,360 pos=5.1,0.0,-4.1 held=0.8
FACE_ENEMY_DONE name=Enemy5 dist=0.6 onscreen=True screen=640,339 pos=-1.5,0.0,-6.5 held=7.2
```

Twenty-three metres to under a metre in seven seconds in one run, and 5.4 m to 0.6 m
in the next, from different spawn positions. The enemy never stops to shoot; he
closes to melee range and stays there. The consequence is that there is no moment
in the engagement where the player chooses when to fire, which is the difference
between a shooting range and a corridor with something running down it.

**What it costs us beyond gameplay:** it also makes the soldier impossible to
photograph. Every frame taken during a hold is a close-up, because by the time the
camera locks the enemy is already arriving. The soldier model therefore cannot be
judged from the emulator at all.

**Suggested shape of the fix, for whoever owns behaviour:** an approach that stops
at a firing distance, fires a burst, and repositions - so the enemy is something
you engage rather than something that arrives. This is a behaviour change, not a
model change, and it should be judged on a device rather than from an emulator
frame at two to three frames a second.
