# Shapes

A shape is a track that Vista lays out for you, such as a circle round a spot or a climbing spiral. It saves flying the camera to each point by hand.

## Adding a shape

1. Fly the camera to face where you want the shot.
2. Click {icon:Plus} **Add track, preset or shape** at the top of the Hierarchy, then choose **Add shape**. The **Add shape** window opens.
3. Choose the shape and its settings. Vista draws it in the world in a colour of its own, and redraws it as you change them.
4. Move or turn the shape with the gizmo on its track anchor. Press {key:GizmoToggle} to switch it between moving and turning.
5. Click **Create**.

The track anchor starts on the ground ahead of the camera, turned the way the camera faces. The shape stays where you leave it while you fly round it. **Cancel** adds nothing.

The new track is an ordinary track. Edit its points, timing and aim as you would any other. Move or turn it with its anchor. See [Scenes and anchors](scenes.md).

## The shapes

| Shape | Path |
|---|---|
| **Circle** | A level circle, **Radius** out from the middle. |
| **Spiral** | Goes round the middle **Turns** times, climbing by **Rise**, from **Start radius** to **End radius**. |
| **Square** | A level rectangle, **Width** across and **Depth** deep. |
| **Loop-de-loop** | A straight run in, a loop up and over, and a straight run out. **Radius** sizes the loop, and **Run length** each run. |

Every shape also has **Points** (**Points per turn** on a spiral, **Points per side** on a square) and **Height** above the ground. More points give a smoother curve, and sharper corners on a square.

## Aim

Each choice sets the new track's aim. See [Aim](aim.md).

| Aim | The camera looks |
|---|---|
| **Look At** | At the shape's Look At spot, which starts at the middle. Move it with its gizmo. The track's aim is **Look At**. See [Look At](aim-look-at.md). |
| **Direction of travel** | Ahead along the path. |
| **Recorded aim** | Where each point looks. Each point starts aimed at the Look At spot. |
