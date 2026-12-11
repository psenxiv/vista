# Actions

An action is something an actor does: a move or an emote. Each new action goes after the actor's last one, as a block on their row. Move a block to change when it happens.

In the world, a numbered ring marks where each move ends, and a face badge shows each emote.

## Moves

A move sends the actor walking or running to a mark on the ground. With an actor selected, double-click the ground where they should go. **Walk** and **Run** in the Inspector choose how the next move goes, and change the selected one.

| | Control | Does |
|---|---|---|
| | **Place on ground** | Drops a mark held above the ground onto it. |
| {icon:TachometerAlt} | **Speed** | Sets how fast the actor goes, in yalms per second. |
| {icon:RedoAlt} | **Start turn** | Sets how fast the actor turns to face their mark as they set off. |
| {icon:Compass} | **End rotation** | Sets which way the actor faces once they arrive. |
| {icon:RedoAlt} | **End turn** | Sets how fast the actor turns to their end rotation. |

## Emotes

**Search emotes** in the Inspector finds an emote and gives it to the selected actor. A {icon:Chair} on an emote means it plays seated. To sit an actor down, see Sitting under [Actors](timeline-actors.md).

| | Control | Does |
|---|---|---|
| {icon:Repeat} | **Times** | Plays the emote a number of times. |
| {icon:Stopwatch} | **Seconds** | Plays the emote for a number of seconds. |
| {icon:Infinity} | **Endless** | Plays the emote until the actor's next action. |
| {icon:HourglassStart} | **Start at** | Starts the emote that many seconds in. |
| {icon:Compass} | **Rotation** | Sets which way the actor turns to face before the emote. |
| {icon:RedoAlt} | **Turn speed** | Sets how fast the actor turns before the emote. |

{icon:Times} **Clear rotation** takes a rotation away, so the actor doesn't turn.
