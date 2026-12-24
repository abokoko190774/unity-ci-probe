# Modes: what is built, what is next

## Built (kit-pass, compiling)

- PLAY opens a mode menu: quick match, tournament, settings, and his records
  (best round reached, best shootout score) read from disk at boot.
- Quick match: 90 seconds. Tournament: four knockout rounds of 60, the round
  written to disk when reached and the result written on the final whistle
  before the screen changes.
- Pause screen: resume, restart, settings, new game, exit. New game asks before
  it throws a run away, with the keeping answer under the thumb.
- Settings: sound level, music level (separate, on top of the master), graphics
  (shadows off or on with a shorter shadow distance). All three apply on the tap
  and persist through Progress.cs.

## Next: the shootout

The mode the user asked for by name (ضربات ترجيح). Requirements from main:

- A keeper who actually moves and dives. A statue makes it a coin flip with an
  animation.
- Turn logic that alternates properly and can end early: five each, then sudden
  death. The version that quietly plays ten penalties regardless feels broken by
  the third one.
- A score worth comparing: goals out of five plus how far into sudden death, best
  saved and shown on the mode menu (Progress.BestShootout already exists).

### Shape

1. `GameBootstrap.mode == "shootout"` takes its own branch in Update, before the
   open-play handling.
2. Ball on the penalty spot, player behind it, one AI on the goal line as keeper,
   the other four players parked off the pitch and inert.
3. The player taps SHOOT: the ball is struck with a small spread. The keeper
   picks a side and moves toward the ball's z at a speed that can be beaten by a
   corner shot but not by a central one.
4. A goal is ball.x past the line inside the posts and under the bar; a miss is
   anything else, or four seconds without a goal.
5. After each attempt both sides have taken the same number: five each, then
   sudden death until one converts and the other does not.
6. On the end: `Progress.RecordShootout(goals)`, then the result screen.

### Harness checks for it

- SHOOTOUT_START with the penalty count.
- A turn taken: SHOOT pressed, the ball moved, a result recorded.
- The keeper moved: log its z at the strike and 0.3 s later, assert they differ.
- The best score written: SHOOTOUT_BEST or SHOOTOUT_DONE with the value.
- A frame of the shootout at the moment of a strike, taken on the event line.

## Also outstanding

- Socks: shelved. Sized from the bone they were 9 cm; sized from the player they
  are hidden inside the boot and the shorts. A sock at this scale has nowhere to
  be seen, so it needs a design decision rather than a number.
- Player identities: names, roles, squad numbers, a signature move each, portrait
  cards rendered from the actual chibi in Unity. No real people, no crests, no
  sponsor marks, nothing copied from Al-Qadia.
- The goal flash is unproven: it is in the build and no frame has shown it.
