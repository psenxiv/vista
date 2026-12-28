# Actors

An actor is a character in GPose that you give actions to. Each has a row on the Timeline and a colour of their own.

## Choosing a character

Every character in GPose shows on the Timeline, dimmed until you give them something, and has a ring at their feet in the world. Select them by their row, their ring, or the character list at the top of the Inspector.

{icon:GripVertical} on an actor's row puts the rows in the order you like. To take an actor off the Timeline, delete their actions, then select them and click {icon:Trash} **Delete action**.

A label names an actor for their part in the scene, such as "Lead" or "Guard", in place of their character's name. Right-click their name on the Timeline and choose **Rename**.

Vista directs the characters already in GPose. To add more, spawn them with a plugin such as Brio or Ktisis.

## Where they start

A flag marks where an actor starts: where they stood when you first selected them. With the actor selected, and none of their actions, the gizmo moves and turns their start.

| Control | Does |
|---|---|
| **Place on ground** | Drops a start held above the ground onto it. |
| **Move start to camera** | In Edit, puts the start on the ground under the camera, facing the way it looks. |

## Targets, expressions and sitting

Under an actor's actions, rows of flags set who they target, the face they hold and whether they sit. Each flag lasts until the next one in its row.

**Target**, **Expression** and **Sitting** in the Inspector set each of these from the playhead on. A selected flag has its own settings below them.

### Targets

A target is who an actor looks at and aims their emotes at: another actor, any character in GPose, the camera, or no one.

Their head and eyes follow the target. An emote aimed at a character, like a thrown snowball, turns them to face that character.

### Expressions

An expression is a face an actor holds, such as a smile or a smirk, over whatever their body is doing. It wins over an emote's own face, and **None** hands the face back to the game.

### Sitting

An actor can sit in a chair or on the ground, and stand up again.

An actor's emotes play seated while they sit. An emote with no seated version, or a walk or a turn, stands them up for as long as it lasts. A {icon:Chair} on an emote in the search, or on its block on the Timeline, means it plays seated.

With a sitting flag selected, the Inspector also shows these.

| Control | Does |
|---|---|
| **Pose** | Picks the default pose or one of the sit's other poses. |
| **Seat height** | For a chair, raises or lowers the seat. |
| **Seat depth** | For a chair, moves the seat back or forward from where the actor stands. |

A selected sitting flag for a chair shows the chair in the world, with a line to where the actor stands. The chair's gizmo sets its height and depth.

## Next time

Vista finds each actor's character again by name. **Give their actions to** hands an actor's actions to another character. It is in the character list, and under that list when the actor's own character is missing.
