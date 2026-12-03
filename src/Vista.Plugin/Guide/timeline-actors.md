# Actors

An actor is a character in GPose that you give actions to. Each actor has a row on the Timeline and a colour of their own.

## Choosing a character

A ring at each character's feet shows who you can direct. Select someone's ring in the world, or choose them from **Select a character** in the **Timeline** window's Inspector. Their row appears once you give them an action or a target, or move their start.

Vista directs the characters already in GPose. To add more, spawn them with a plugin such as Brio or Ktisis.

## Where they start

A flag marks where an actor starts. Vista takes it from where the character stands when you first select them. With the actor selected, and none of their actions, the gizmo sits on their start, so you can move and turn it.

| Control | Does |
|---|---|
| The character's name | Gives the actor's actions to another character. |
| **Place on ground** | Drops a start held above the ground onto it. |
| **Move start to camera** | In Edit, puts the start on the ground under the camera, facing the way it looks. |

## Targets

A target is who an actor looks at and aims their emotes at: another actor, any character in GPose, the camera, or no one. Once an actor has a target, a row under their actions shows who they target and for how long. The arrow by their name folds that row away.

Their head and eyes follow the target. An emote that starts while they target a character turns them to face that character and plays at them, like a thrown snowball. With the camera as their target, they look at it, and their emotes play as they would with no target.

With the actor selected, **Target** in the Inspector sets their target from the playhead on. With a target selected in that row, **Target** changes who it is.

Choosing Off puts their gaze and targets back as they were, as it does the rest of them.

## Next time

Vista finds each actor's character again by name the next time you enter GPose. When someone isn't there, their name shows (missing). Give their actions to someone else from the character's name.

To take an actor off the Timeline, delete their actions, then select the actor and {icon:Trash} **Delete action**.
