# Index

Where Vista's code lives, and which classes own the general-purpose logic. Check the helper homes before writing a helper.

## Projects

- `src/Vista.Core`: the logic, with no Dalamud, no game types and no `unsafe`. Anything that can be decided and tested without the game goes here.
- `src/Vista.Plugin`: Dalamud, hooks, game memory and ImGui. It draws, hooks and handles input, and holds as few decisions as it can.
- `tests/Vista.Tests`: the tests, which reference Core only. Folders mirror Core's.
- `tools/storybook`: the plugin's windows run outside the game, on a Mac, for working on the interface (`make storybook`). It compiles the plugin's sources with fakes in the place of the game. `make verify` compiles it, and nothing tests it.

## Packages

### Core

- `Choreography`: an actor's actions and their editing, the rows, who their actors are and which is selected, which of GPose's characters is a row's actor (`ActorMatching`), undoing and redoing edits of them (`ChoreographyStep` holds the choreographies and selection as one step), keeping the rows and the scene's selected choreography in step (`ChoreographyFollower`), a scene's named choreographies (`SceneChoreography`) and editing them (`ChoreographyEditing`), where an actor is, which way they face and what they're doing at a time, where they're seen to stand when another plugin moved only their model (`SeenPlace`), where their feet go on the ground, which of the game's emotes are offered and what each is called (`EmoteRules`), each kind of seat's own emotes and the pose the game holds (`SeatEmotes`), what an actor plays at a time, seated or not, what the game is told a seat holds (`SeatHold`), how a character is put as an emote starts, seated or standing (`SeatStarting`), when a change starts the animation afresh and when a seat first shows (`ActorDirection`), how long an emote goes on for and an animation file plays, when an animation's length read in the game is believed (`LengthReading`), which new animation is a seated emote's (`AnimationMatch`), where the game ends an emote played once by itself and where one held still is put short of that (`GameEnd`), when one it ended is started again (`EndReplay`), values that hold from one change point to the next (`ChangePoints`), the timeline's clock, by itself or following Live, and when placing the actors starts them afresh and asks for them to be taken hold of (`PlacingCues`).
- `Camera`: the camera's pose (`CameraState`), angle and rotation maths, free-cam motion and fly speed, screen projection, and the rules every frame written must keep.
- `Display`: what the editor draws, as numbers: the camera glyph, track paths and turn heat, marker hit tests, the timing graph and its view, a view's zoom kept between frames, tick spacing, row text fitting, edge scrolling, panel widths, the track name size, the camera size, the scrub bar over a playing track or playlist, the Playlist panel's heading while Live plays the playlist, the active frame with its aspect choices, masks and guide lines, where the slate's number goes and the colour of its flashes, where emotes' badges go beside a mark, and a point's effects as the editor names them.
- `Editing`: turning input into edits: pose field limits, gizmo matrices and drags, clicks on markers and list rows, block moves of dragged rows, drags of the timeline's blocks, wheel notches, and field values held until let go.
- `Guide`: reading the User Guide's Markdown pages and index into blocks and topics.
- `Input`: the key, modifier and hotkey types, the table naming every hotkey Vista binds and what each does with a held field edit (`HeldEdit`), which hotkey a press or held keys resolve to, telling a new press from a held key (`PressEdge`), and when Escape cancels a prompt (`PromptEscape`).
- `Scenes`: scenes, playlists, switchboards and presets as data, their edits and names, their place in the world, and their files.
- `SelfTest`: the rules that decide whether each of the self-test's checks passed, its report lines for the log and the window, what a run needs before it can start (`SelfTestPrerequisites`), the GPose checks' names and its scene's name, ids and places (`SelfTestChecks`), who plays its lead and partner (`SelfTestActors`), moving its scene to the lead, where the starts and marks are, and selecting the camera cases (`SelfTestStaging`), what an actor's body is to play at a time (`AskedAnimation`), judging the Timeline's frames as they're read (`SelfTestPlaces`, `SelfTestAnimations`, `SelfTestSitting`, `SelfTestLooks`) and Live's (`SelfTestShotRules`), the camera regression cases and judging them as Live plays them (`SelfTestCase`, `SelfTestCaseRun`, `SelfTestCaseRuns`), whether what plays has stood still, run out of time or stopped early (`SelfTestWait`), and what's locked while it runs (`SelfTestLock`).
- `Session`: the mode, selection, undo history and the order edits of several histories were made in, what Live plays (the selected playlist, or the switchboard when the scene uses it), what playing in Live hides (`LiveUi` and its rules), the slate that holds Live's playlist for a count-in and flashes as it starts and finishes, with its settings' limits, the Edit previews (the edited track's and Edit's throwaway switchboard's) and scrub head, the switchboard player that cuts Live or Edit between slots and has the Director play the one on Program, and the scene's tracks in the world, with the anchors a scene moved between (`ReanchoredEventArgs`).
- `Tracks`: the track and its control points and anchor, editing its points and timing, and evaluating it at a moment.
- `Tracks/Aiming`: where the camera looks and which way is up: recorded aim (with roll and field of view, blended by distance along the path), direction of travel, Look At, watched and followed characters, and smoothing.
- `Tracks/Effects`: the Handheld, Shake and Walk amounts and Walk's pace a point applies onward, the amounts at a moment eased in after each point, the steps walked so far, and the sway they add to a camera frame (`EffectMotion`).
- `Tracks/Playback`: the Director, playing, pausing and scrubbing a track or a playlist frame by frame, what a scrub bar draws from (`IPlayingShot`), finding a played shot's snaps (`SnapFinder`), and the playlist laid end to end as Live's timeline.
- `Tracks/Shapes`: the pre-made shapes a track can be generated in, their settings and limits, and the positions, centre and reach of each.
- `Tracks/Spline`: the Catmull-Rom path and its arc-length table.
- `Tracks/Timing`: timing keys, compiling them from speeds and holds, the timing curve, and easing.

### Plugin

- `Choreography`: GPose's actors and the one check before anything is written to one, holding each row's actor and letting go of them, their emotes and how long those take, selecting actors, changing their actions and reassigning them, undoing and redoing that, the keys they take, drawing and clicking them in the world, and what the Timeline window is made of: its timeline, the drags on it, a row of flags under an actor's actions, or their ticks when it's folded (`ChangeRow`), and the selected block's and emotes' fields.
- `Editor`: what's drawn over the game: in Edit and View the overlay (with a shape's preview) and the point, anchor and shape preview gizmos, in View, Edit and Live the framing guides, and in Live the slate; editor keys and colours.
- `Game`: reading and writing the game: the camera and its hook, the frame time, the free-cam, input blocking, movement lock, the UI toggle, the slate's chimes, ground and nearby characters, and faults.
- `SelfTest`: running the self-test in the game: its steps and ending (`SelfTestRunner`), opening its scene, fitting it to its characters and selecting the camera cases (`SelfTestStage`), the checks of the game itself (`GameSideChecks`), of the Timeline as it plays (`TimelineChecks`) and of the tracking shots in Live (`ShotChecks`), playing the camera regression cases there (`RegressionChecks`), the waits and refusals the checks share (`RunSteps`), its tagged log lines (`SelfTestLog`), reading what a run needs (`StageReading`) and a character for the checks (`ActorReading`), and its window, which the Debug menu opens; in Debug builds only.
- `Session`: carrying the session's mode changes out in the game, and the save folder and scene files.
- `Ui/Main`: the main Vista window, with its menu bar (the Monitor menu in a class of its own), its Hierarchy and Playlist panels, its point list, and the scrub bar over the edited track or, in Live, the playlist it plays.
- `Ui/Widgets`: the ImGui pieces the windows share.
- `Ui/Windows`: every other window: Camera, Point, Timing, Target, Watch and Follow Target, Switchboard (with the Use switchboard toggle and the scrub bar over its Program shot), Add shape, User Guide, Setup, Welcome, Timeline and the scene, preset, playlist and choreography picker, with one source per kind it lists.
- `Guide` and `Demo` hold the User Guide's Markdown pages and the demo scene, embedded in the plugin.

## Helper homes

Put general logic in the home for its kind; add a home here when a new kind needs one.

### Angles, rotations and vectors

- `Camera/Angles`: the degree constant, degrees and radians, wrapping to half a turn, the shortest signed difference between two angles, and unwrapping a sequence of angles.
- `Camera/Vectors`: the angle between two vectors, the signed angle about an axis, normalising or flattening with a fallback, and whether a vector is finite.
- `Camera/CameraRotation`: rotations from yaw, pitch and roll and back, the facing at a yaw and pitch and the yaw and pitch of a facing or a view matrix, rotations from a forward and up and their basis matrix, the forward and up of a rotation, squaring an up to a forward, rolling an up about a forward, the upright up, and the shortest rotation between two directions.
- `Choreography/Turning`: an actor's turn: which way round, when two rotations are close enough to look the same, a rotation wrapped to (−π, π], a rotation to and from a camera's yaw, and the way a model's rotation faces and back.
- `Choreography/SeatPlace`: where a seated actor's seat is in the world, the draw offset of their body (a chair's only), the seat height and depth limits, and the height and depth of a dragged seat.
- `Camera/CameraState`: a camera frame from a rotation or from angles, its forward and its roll, and whether two frames are the same within a tolerance.
- `Camera/FreeCamMotion`: a free-cam step, turn and roll, the look-at distance, and a look-at point from angles or a rotation.
- `Editing/PoseMatrix`: a pose to and from the gizmo's matrix, and a matrix's unit forward and up.
- `Choreography/ChoreographyPlaces`: an actor between the scene's anchor and the world, the selected choreography's actors in the world, keeping actors in place when the anchor moves, and a restored scene keeping the open one's choreographies.

### Scalars and curves

- `Tracks/Fraction`: clamping to [0, 1], and how far a value lies along a span, with the answer for an empty span given by the caller.
- `Tracks/Timing/Hermite`: the cubic Hermite basis on numbers and on points in space, its slope, smoothstep and the area under it, the Fritsch–Carlson clamp that keeps a cubic monotone, the three-point slope weights through a point and at an end, and a key's slope for the aim channels: the three-point slope limited so it doesn't overshoot, or the end leg's own rate at an end (on numbers and on turns).
- `Tracks/Aiming/AimSmoother`: the share of the way an eased value moves in a frame at a smoothing, and easing a position with it.
- `Tracks/Search`: the binary search over an ascending array that curves and tables use to find their interval.
- `Tracks/Spline/CatmullRom` and `ArcLengthTable`: the path through points, its derivative, and walking it by distance.

### Limits

- `Editing/EditLimits`: the range of each pose field (pitch, angle, FoV, coordinates): a value that isn't finite changes nothing, a finite one is clamped or wrapped; and an angle in degrees as the fields show it.
- `Choreography/Footing`: how far the ground can be from the line between marks, and the height an actor stands at.
- `Choreography/AnimationFile`: how long one of the game's animation files plays, and where a race's file for an animation may be.
- `Choreography/TimelineLength`: the shortest timeline, its end from its rows, the room a row's last flag and its name are given (`FlagsEnd`), and when two times on it are the same.
- `Choreography/LengthChoice`: which kind an emote's length is, and the length it starts with when another kind is chosen for it.
- `Choreography/ActorLabels`: the name shown for an actor, their label or their default name, the longest label, and why one can't be used.
- `Choreography/ActionEditing`: the limits of an action's speed, turn speed and length, holding an action to them, and whether it's within them.
- `Choreography/EmoteSearch`: emotes, expressions or targets by name as it's typed, the best matches first, with one given first ranked among them.
- `Choreography/Catalogue`: the game's emotes or expressions by id and by name, the first of each name kept, with a cached search by name.
- `Display/ActiveFrame` and `FrameGuides`: the custom frame's and the guides' defaults and ranges, and clamping to them.
- `Display/SettingRange`: a saved setting kept in its range, or its default when it isn't finite.
- `Tracks/Shapes/ShapeLimits`: each shape setting's range and default, each kind's point range, and holding settings to them.
- `Session/SlateLimits`: the count-in's and the flash's default and range, clamping to it, and the whole number nearest a field's value.
- `Tracks/TrackEditing`: each track setting's default and range (speed, seconds, aim height, look ahead, smoothing), applied by its setter; whether an index is a point, leg or key; whether a track has a point to play.

### Names

- `Scenes/SceneNames`: checking scene, preset, track, slot, playlist and choreography names, and suggesting the next free name or a copy's name.
- `Choreography/FlagLaneNames` (plugin): what each row of flags under an actor's actions is called.

### File listings

- `Scenes/FileEntry` and `FileList`: a scene or preset file as the picker lists it, and filtering a listing by name.
- `Scenes/UnreadableNotices`: the notice for a scene file that can't be read, given once per file; `SceneLibrary.Notice` says when opening skipped the last scene for it.

### List edits

- `Editing/ListEdit`: finding an item by a test, and a copy of a list with one item replaced or items inserted.
- `Editing/RowPicking`: a click on a list row, with Ctrl and Shift, and what a drag carries.
- `Editing/DoubleClick`: a second click soon after and near another, for clicks that ImGui doesn't see.
- `Editing/BlockMove`: the new order when rows are dragged as a block, and applying an order to a list.
- `Editing/BlockDrag`: when a press on a timeline block becomes a drag, what the drag does from where it was pressed and the keys held, and the actor it makes.
- `Choreography/ActionEditing`: adding, dragging, resizing, deleting and setting an actor's actions, which actions are joined, and how far one can go before it meets the next.
- `Scenes/SceneEditing` and `PlaylistEditing`: finding a track, playlist or playlist entry by id and an entry's track, and refusing unknown ones with their "no such" message; the selected playlist; whether a playlist has an entry that can play; playlist names and the create, rename, duplicate, delete and select rules.
- `Scenes/SwitchboardEditing`: the slot count, the track or playlist a slot points at, the name a slot shows, whether a slot can play and the hint when it can't, is empty or the switchboard is off, assigning, renaming and clearing a slot, the toggles, whether the scene uses the switchboard and that toggle's tooltips, emptying the slots on a deleted track or playlist, and keeping Program, Next and resume points in step with the slots; what an empty Program says to do.

### Formatting

- `Display/Units`: how seconds, yalms, speeds, degrees, percentages, paces and turns are shown, as ImGui field formats and as text, always with a full stop; whether two values read the same in a field's format; a fraction of 1 to a percentage and back.
- `Display/AimNames`: what each aim mode is called, in the aim menu and the Shape window.
- `Display/Ticks`: tick spacing and the label format for it, on both axes of the timing graph.
- `Display/RowFit`: cutting a row's name to fit with an ellipsis, and scrolling it while hovered.

### Hit tests

- `Display/MarkerHitTest`: the item nearest a click within a radius, with ties to the earlier or the later; `TrackMarkerHitTest` ranks the kinds of track marker on it.
- `Display/ActorMarkerHitTest`: the actors' marker nearest a click, scored on its own: characters reach further, and a marker must be a step nearer to win over one ranked before it.
- `Display/TimelineRow`: where a row of blocks (`DrawnBlock`) is on screen, where a dragged playhead goes on it, which block and which edge a click is on, which flag a click is on from where each is drawn, where a block carried along it would go (`TimelineSlot`), and where each run of an emote ends.

### Views

- `Display/TimingView`: a span of seconds in view: panning and zooming it, the ticks across it, and whether it reaches an end, allowing for its floats.
- `Display/ViewZoom`: a timing graph's or scrub bar's zoom kept between frames, slid to keep a time in view.
- `Display/PlayheadFollow`: a zoomed view that scrolls with a playing playhead at its middle.

### Field edits

- `Editing/PendingEdit`: a field's changed value, held while the field is held and applied once it's let go, only if it changed and can still apply.

### Timing

- `Tracks/TrackEditing`: which timing key is a point or a hold end, and the keys a leg runs between.
- `Tracks/TrackEvaluator`: leg lengths and times, point times, distance and speed along the path at a time, whether going round to the start moves the camera, and the look-ahead spot a distance further along it; `Tracks/EvaluatorCache` keeps one track's evaluator until the track changes.

### Playback clock

- `Tracks/Playback/PlaybackClock`: a cycle's length, wrapping a clock into its cycle, whether a step took it past its cycle's end, and mapping a playback clock to a shot time and back.
- `Tracks/Playback/PlaylistTimeline`: each playlist entry's start, length and passes, the total, which entry the camera is on, and playlist time to and from an entry, pass and time.

### UI widgets

- `Ui/Widgets/Feedback`: the feedback form's link and label, and opening it.
- `Ui/Widgets/IconButton`: frameless icon buttons with tooltips, toggles, window toggles, row actions, row hover, icons drawn as text, the not-found warning, and icon and row widths.
- `Ui/Widgets/Layout`: the spacing and field and dialog widths the windows share, a size at Dalamud's scale, right-aligning, `CentreRemaining` to centre content in the space left in a window, `CentredText` to draw a line centred there, `Holding` for the width of a text with padding and `TextButton` for a button that wide, centring a window as it appears, `PadLikeWindowTop` to match the window's top padding, and minimum window sizes.
- `Ui/Widgets/WindowStyle`: a window's spacing, popup style and selected-row colours, or the popup style alone, and dimming what's drawn inside.
- `Ui/Widgets/ScrubBar`: what the scrub bars share: their smaller grab and zooming with the wheel.
- `Ui/Widgets/PlaylistBar`: the scrub bar over a playing shot, drawn by the Switchboard window for its Program shot and by the Vista window for Live's playlist.
- `Ui/Widgets/Tooltip` and `Menu`: a tooltip on the item just drawn, shown even while disabled, and a menu's items: plain, ticked, one of several choices, with an icon, and a labelled slider, number field or colour; and a menu ignoring the mouse while one is held.
- `Ui/Widgets/LiveUiMenu`: the choice of what playing in Live hides: its three icons and its menu, shared by the top row's button and the View menu.
- `Ui/Main/MenuSave`: saving the settings a menu's field changes once the field is let go, even when the menu closes first, shared by the View and Monitor menus.
- `Ui/Main/AddPointItems`: the three ways to add a point at the camera as menu items, shared by the Edit menu and the track row's add menu.
- `Ui/Widgets/PoseGrid`: the Point and Camera windows' shared layout and fields.
- `Ui/Widgets/BorderedField`, `PendingField`, `LiveDrag` and `TextEdit`: a bordered number field, a field drawn for a `PendingEdit` (with `DrawLabelled` and `Label` for an icon-labelled field, and optionally giving each value the mouse drags it to at once), a field previewed live as one undo step, and text edited in place; with `FieldDraw`, `PendingField` and `LiveDrag` run a field the caller draws.
- `Ui/Widgets/Compartments`: a window's side panels, as the Vista window's Hierarchy and Playlist and the Timeline's Inspector are: their show and hide toggles, the edge that drags a panel's width within its `Display/PanelWidth` range, and the window growing or shrinking by a panel's width as it shows or hides.
- `Ui/Widgets/NameStrip`: the band under a side panel's heading that names its open scene or selected playlist, and opens the list to choose another when clicked.
- `Ui/Widgets/DragRows` and `RowText`: dragging list rows, their drag source, the space under a list and reading a row's click, and a row's fitted name, inside the item just drawn or an explicit rectangle; text cut with an ellipsis to its room, a drop-down and its entries showing the whole of a text the user typed, and text's size at a height in a font.
- `Ui/Widgets/SearchBox`: the search at the top of a drop-down's list, emptied and focused as it opens, what it finds with Enter picking the first, and the line saying it found nothing.
- `Ui/Widgets/CharacterPicker` and `Refusal`: the character drop-down, and telling the player why an action was refused (the log and a notification).
- `Ui/Widgets/Notice`: a warning notification that fades, which `Refusal` and the scene files' unreadable-file notices show.
- `Ui/Widgets/PromptDialog`, `NamePrompt` and `DeleteConfirm`: a modal's begin, its Cancel (the button or Escape) and whether one is open, a name prompt (Ok or Replace, checked against a caller-given refusal and notice), and a delete confirmation; each instance keeps its own popup id.
- `Ui/Widgets/PresetSave`: saving a track as a preset, its name prompt shared by the Hierarchy row menu and the Scene menu.

### Colours

- `Ui/Widgets/UiColours`: the Vista window's colours, selected rows included, and a colour at a share of its opacity.
- `Choreography/ActorColours` and `ActionColours`: each actor's colour, and the timeline's other colours and the actors' in the world.
- `Editor/EditorColours`: the overlay's colours, the framing guides' shadow, and the slate's number.

### Gizmos

- `Editing/ShapeSelection`: which of a shape preview's marks, its anchor or its Look At point, has the gizmo.
- `Editing/GizmoEdit` and `ActorHandle`: a dragged gizmo turned into a point or anchor, when two angles are the same within round-off and keeping the one there so it doesn't flip, and what the actors' gizmo is put on.
- `Editor/Gizmo` and `GizmoHandle`: the ImGuizmo setup and calls the point, anchor and shape preview gizmos share, and waiting out a drag one of them dropped; one handle on an anchor (its move arrows or yaw ring, and the start, matrix and mode it keeps while dragged), shared by the anchor gizmo and the shape preview's.
- `Editor/Overlay`: the line thicknesses the overlay and the Timing window's key rings draw with.

### Play and scrub

- `Session/GameSession` (plugin): starting, pausing and restarting playback, going to its start, and Play/Pause as one toggle.
- `Session/Scrubber` (plugin): a scrub one control began, which only that control ends.
- `Ui/Main/EditCommands` (plugin): Undo, Redo, Play/Pause, Go to start and deleting points from the toolbar, menus and hotkeys, settling the held field first as the hotkey table says, and the debug self-test guard.

### Files

- `Scenes/SceneFolder`: scene and preset files, writing any file safely, backing up and upgrading older scene files, and which exceptions are the file errors callers expect.
- `Scenes/FileJson`: reading and writing a JSON file with a format number, and the lists and vectors in one.
- `Scenes/FormatVersions`: the settings' record of the format each kind of file was last upgraded to, and whether the scene upgrade pass is due.

### Game access

- `Game/CameraAccess`: reading and writing the world camera.
- `Game/FrameTime`: how long the frame is, as the game animates by; what everything Vista plays moves on by.
- `Game/CharacterTable` and `Ground`: the characters loaded nearby, which objects are characters, where one is seen to be when another plugin moved its model, the places GPose puts its copies of them in, a character's human model, and the ground under a point or the cursor.
- `Game/PhysicalKeys`: keys read from their physical state.
- `Game/HotkeyKeys`: mapping a bound hotkey's Core key to Dalamud's `VirtualKey`, the only place that does, and reading the modifiers held.

### Test fixtures

- `Fixtures`: what's used across test areas: control points and tracks through them, Guard and the tracks watching them, going Live through the playlist or by a switchboard cut, a scene with one playlist and the selected playlist's entries, a new scene and a new session with the playlist emptied, a scene with two tracks and two playlists and one with slots on air, resume lists, switchboard and Live assertions, generators (points, path tracks, target settings, frame steps), finite-difference slopes, the counterexample printer, checking or rewriting a committed generated file (`FileIsCurrent`), the well-formed frame assertion, a well-formed frame value, and vector assertions.
- `PathShapes`: the path shapes the movement sweep and the camera regression cases play, as positions, and the field of view their points are recorded at.
- `TrackRuns`: playing a track, a playlist entry through its passes, or hand-made motion, and measuring it: a run's frame at a time, length and point arrive and depart times; clocks (fixed steps, and the evaluator, a playback or the Director stepped within a frame budget); and measures: steps and snaps (through Core's `SnapFinder`), picture twist and tilt, the largest change or value over samples and when, world turn rate, speed, and well-formed on every frame.
- `Session/SessionFixtures`: the sessions the session tests start from, ones with the slate on included, the slate settings they use, track and entry ids by index, and a control point at head height.
- `Choreography/ChoreographyFixtures`: actions, the schedules they make and their emotes' runs, Wol and a scene whose selected choreography holds given actors, block and start assertions, whether two actors are in the same places, who a row's actor is, Live takes by name (cued, holding, paused, finished...), a session in View whose rows a follower keeps in step as the Timeline does and whose edits can be undone (`FollowedTimeline`), and generators of actions, actors, who they are and anchors.
- `Tracks/Timing/TimingFixtures`: key times, key drags, and asserting a track's key times within tolerance.
- `Tracks/Playback/PlaybackFixtures`: the tracks and playlist items the playback tests play, and generated played tracks and playlist scenes.
- `Scenes/SceneFixtures` and `TempFolder`: scenes told apart by name, format 1 scene and preset files, and a scene folder in a temporary directory, which can block its backups.
