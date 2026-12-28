# Tracks and points

A point is one camera position: where the camera is, which way it faces, its roll and its field of view. A track is a line of points, and it is one shot. When you play a track, the camera flies through its points in order.

A scene holds several tracks. You edit one at a time. The others are drawn in grey in the world, and clicking one of their points switches to that track.

## The Hierarchy

The Hierarchy is the panel on the left of the **Vista** window. It lists the scene's tracks, and the strip under the Scene heading names the open scene. Choose that name to open another.

| | Control | Does |
|---|---|---|
| {icon:Plus} | **Add track, preset or shape** | Adds a new track, a [preset](presets.md) or a [shape](shapes.md). |
| {icon:Anchor} | **Select scene anchor** | Selects the scene anchor. See [Scenes and anchors](scenes.md). |
| | Click a name | Edits that track. |
| | Double-click a name | Edits that track and flies the camera to its first point. |
| {icon:Eye} | **Hide** / **Show** | Hides or shows the track in the world. |
| {icon:Anchor} | **Select track anchor** | Selects the track's anchor. See [Scenes and anchors](scenes.md). |

Right-click a name to rename, duplicate or delete the track, and more.

To select or move several, see [Selecting several](tracks-selecting.md).

## The track row

The row above the points holds the track's settings:

| | Button | Does |
|---|---|---|
| {icon:Crosshairs} | **Select aim** | Chooses what the camera looks at. See [Aim](aim.md). |
| {icon:ArrowRight} | **Select direction** | Chooses which way the track plays. See [Playing a track](tracks-playing.md). |
| {icon:Repeat} | **Loop** | Plays the track over and over. See [Playing a track](tracks-playing.md). |
| {icon:TachometerAlt} {icon:Stopwatch} | **Track speed**, **Track duration** | Set how fast the camera travels and how long the track takes. See [Timing](timing.md). |
| {icon:Plus} | **Add point** | Adds a point at the end of the track. See [Adding points](tracks-adding-points.md). |
| {icon:Trash} | **Clear track** | Removes every point and resets the track's settings. |
