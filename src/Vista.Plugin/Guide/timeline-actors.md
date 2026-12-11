# Actors

An actor is a character in GPose that you give actions to. Each has a row on the Timeline and a colour of their own.

## Choosing a character

Every character in GPose shows on the Timeline, dimmed until you give them something, and has a ring at their feet in the world. Select them by their row, their ring, or the character list at the top of the Inspector.

The grip at the far left of an actor's row puts the rows in the order you like. To take an actor off the Timeline, delete their actions, then select them and {icon:Trash} **Delete action**.

Vista directs the characters already in GPose. To add more, spawn them with a plugin such as Brio or Ktisis.

## Where they start

A flag marks where an actor starts: where they stood when you first selected them. With the actor selected, and none of their actions, the gizmo moves and turns their start.

| Control | Does |
|---|---|
| **Place on ground** | Drops a start held above the ground onto it. |
| **Move start to camera** | In Edit, puts the start on the ground under the camera, facing the way it looks. |

## Targets

A target is who an actor looks at and aims their emotes at: another actor, any character in GPose, the camera, or no one. Under an actor's actions, a row of flags sets who they target from each flag on.

Their head and eyes follow the target, and an emote aimed at a character turns them to face that character, like a thrown snowball. **Target** in the Inspector sets the target from the playhead on, or changes the selected flag's.

## Expressions

An expression is a face an actor holds, such as a smile or a smirk. Under an actor's actions, a row of flags sets their expression from each flag on, over whatever their body is doing. An expression wins over an emote's own face, and **None** hands the face back to the game.

**Expression** in the Inspector sets the expression from the playhead on, or changes the selected flag's.

## Sitting

An actor can sit in a chair or on the ground, and stand up again. Under an actor's actions, a row of flags sets whether they sit from each flag on. An actor's emotes play seated while they sit. An emote with no seated version, or a walk or a turn, stands them up for as long as it lasts. A {icon:Chair} on an emote in the search, or on its block on the Timeline, means it plays seated.

**Sitting** in the Inspector sets it from the playhead on, or changes the selected flag's. While the actor sits, the Inspector also shows these, for the sit at the playhead or for the selected flag.

| Control | Does |
|---|---|
| **Pose** | Picks the default pose or one of the sit's other poses. |
| **Seat height** | For a chair, raises or lowers the seat. |
| **Seat depth** | For a chair, moves the seat back or forward from where the actor stands. |

A selected sitting flag for a chair shows the chair in the world, with a line to where the actor stands, and the chair's gizmo sets its height and depth.

## Next time

Vista finds each actor's character again by name. Someone it can't find shows as (missing). **Give their actions to**, in the character list, hands their actions to another character.
