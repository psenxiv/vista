# Changelog

## X.Y.Z.N

- Added ready-made shapes for new tracks, such as circles and loops.
- Added a size setting for the cameras drawn at each point.
- Added a highlight in the points table for the leg that's playing.
- Added a warning when a scene can't be saved automatically.
- Added a search to the Timeline's Target list.
- Added an action's start time to the Timeline, shown when you select or drag it.
- Added a warning to Timeline actors with a problem, and a list of who can take a missing actor's actions.
- Added a list of the selected actions to the Timeline's Inspector when there are several.
- Changed the slowest track speed to allow much longer pans.
- Changed the Timeline's fields to apply as they're dragged.
- Changed the Timeline's Inspector to keep Target, Expression and Sitting in one place.
- Changed the Timeline's rows to make the selected actor easier to see.
- Fixed a typed seat height going to the wrong actor in the Timeline.
- Fixed actors losing their target when the Timeline window is closed.
- Fixed walks in the Timeline going through rugs when you double-click them.
- Fixed cameras aiming at where a character was before another plugin moved them in GPose.
- Fixed characters raised by another plugin dropping to the ground when the Timeline moves them.
- Fixed Escape opening the game's menu instead of closing a prompt.
- Fixed various minor issues.

## 0.18.0.1

- Added sitting to the Timeline, replacing the Sit and Sit on Ground emotes.
- Added facial expressions to the Timeline.
- Added the weapon-drawn idle pose to the Timeline's emotes.
- Changed the line to who a character looks at to a dashed arrow.
- Changed the Timeline's actor rows to be easier to read.
- Fixed characters jumping to one side as they sit in a chair.
- Fixed characters twitching as they settle into a sit, and freezing when sent back to its start.
- Fixed characters sometimes walking and emoting like a slideshow.
- Fixed emotes set to play more than once not playing every time.
- Fixed emotes starting again when you let go of the playhead or edit them.

## 0.17.0.1

- The new Timeline window, in beta, directs characters in GPose to walk, run and emote, at each other or the camera, in step with your shots.
- Tracks can now sway like a handheld camera, bob like a walking one, or shake, set from any point.
- A point can now be linked to the camera, so it follows as you fly.
- Restart is now Go to start, and Ctrl+Space keeps a paused shot paused too.
- Only the last track in a playlist can loop now.
- Tracks and playlists no longer play slightly too slowly.
- The New button in the scene and playlist lists no longer cuts off its name.

## 0.16.0.1

- The new Monitor menu has framing guides for filming.
- Clean feed hides the guides and track drawings.
- Live can count in and flash the start and end of a take.

## 0.15.0.1

- A scene can now hold several playlists, and a new scene's playlist starts with its first track in it.
- The scene and playlist names under their headings now open their lists.
- The new Switchboard window cuts Live between tracks and playlists. See Switchboard in the User Guide.
- The eye button now has three choices for what hides in Live.
- The handles in the Timing window are larger.
- Vista updates older scene files to a new format, and keeps a copy of each in the backups folder inside vistaxiv.
- Vista now tells you when a scene file can't be read.
- Pressing Enter to confirm a name in Open scene no longer also opens the highlighted scene.
- The Vista window opens at the right size, and can't be shrunk too far, when Dalamud's UI scale isn't 100%.

## 0.14.0.1

- The Level camera roll and Camera window buttons are back on the top row, next to the fly speed slider.
- Choosing a new save folder after the old one has gone now keeps the scene you have open.
- Move anchor to me in the Scene menu puts the selected anchor where the camera is, with its points or on its own.
- Give feedback, on the top row and in the Help menu, opens a short form to tell us what's working and what isn't.

## 0.13.0.1

- The eye button is back on the top row, and its checkbox moved from the Scene menu to the View menu: turn it on to hide the game UI while Live plays.
- Scenes are opened, renamed, duplicated, deleted and created from the Scene menu and a searchable Open scene list, replacing the old drop-down at the top of the Hierarchy.
- Presets are added the same way, from Add preset in the Hierarchy's + menu or the Scene menu, which also has Save as preset and Open presets folder.
- The Vista window's title bar now shows the open scene's name.
- Save folder in the Scene menu is now Select save folder.
- An empty playlist, and a track with no points, now say how to add to them.
- Buttons with a hotkey now show it in their tooltip.
- The points table's headings stay in place while you scroll.

## 0.12.0.1

- Reworked how the camera moves and turns along a track, so shots flow more smoothly through points and at their start and end. Existing shots may look slightly different.
- Direction of travel's Look ahead is now a distance in yalms instead of seconds. Existing tracks keep their number, now in yalms, so check any track that uses it.
- The Vista window has a menu bar: Scene, Edit, View, Preview and Help. The buttons you use now and then moved into it.
- Hide the track names above track anchors, or change their size, from the View menu. Vista remembers both.
- The Preview menu has a ghost camera, which plays a track in Edit on a camera outline while you keep your own view, and a playback speed for watching a track slower or faster in Edit.
- In Live, the scrub bar covers the whole playlist, with a stretch for each entry. Drag it to move anywhere in the playlist.
- Scroll over the scrub bar to zoom in and out.
- Dragging the scrub bar to the end of a looping shot shows its last frame instead of its first.
- Duplicate points from their right-click menu or the Edit menu.
- Alt + R levels the camera's roll in Edit.
- Clicking a point's Duration, Speed or Hold field selects its row.
- In Edit, clicking a playlist entry edits its track.
- Names can be up to 100 characters long.

## 0.11.0.1

- Reworked the points table's rows, with flatter value fields and a handle for dragging a row.
- The plugin installer now says Vista works in GPose or out in the world.

## 0.10.0.1

- If something goes wrong inside Vista, or a game update breaks part of it, Vista gives the camera back and stops until you reload it, instead of risking a crash.
- Fixed dragging a key up to the end of its hold sometimes removing the hold.
- New tracks, copies and tracks placed from a preset no longer share a name with an existing track.
- Error messages say what failed, such as deleting a scene, instead of always saying it couldn't save.
- Fixed Direction of travel facing the wrong way for a moment as a shot starts, when its path comes back to where it began within the look ahead.
- Times show to a hundredth of a second everywhere, and the Follow Target angle to a tenth of a degree, so a number reads the same in every window.
- When Vista can't do something you asked, it now tells you why.
- A point recorded with a field of view under 5° or over 120° now plays at 5° or 120°, the range the Point window allows.

## 0.9.0.1

- Hide game UI when Live stays on or off between sessions.
- Fixed a shimmer with Direction of travel while the camera holds still at a sharp turn.
- The camera can look straight up, straight down or upside down, in Edit and in your shots.
- Direction of travel turns upside down over a loop, like a rollercoaster.
- The picture no longer flips when a shot goes straight up or down, or passes over or under what it's looking at. It turns round smoothly instead.
- Fixed the turn colours from G sometimes showing the very end of a path as hot.
- Dragging rows near the top or bottom of a list scrolls it.

## 0.8.0.1

- A demo scene, Demo - Limsa, is added to your save folder once, to show what Vista can do. It's set in Limsa Lominsa. Change it or delete it as you like.
- Drag the inner edge of the Hierarchy or the Playlist to make it wider or narrower. Vista remembers the widths, and the Hierarchy starts a little wider.
- Closing the welcome screen goes straight on to choosing a save folder, then opens the Vista window.
- You can close Vista Setup without choosing a folder. It comes back the next time you open Vista.
- Long track and playlist names end in ... and scroll when you hover over them.
- Typing a number into a playlist entry's Repeats cell now works when it shows a dash or ∞, and clearing it makes the entry follow its track again.
- Fixed a small shake with Direction of travel as the camera comes to a stop at a hold or the end of a track.

## 0.7.0.1

- The camera turns, rolls and zooms smoothly through each point, without a sudden change in speed.
- Direction of travel looks ahead along the path, turning into corners before it reaches them. Set how far with Look ahead in the aim menu. Saved tracks look ahead too; set it to 0 to face straight along the path.
- Press G in Edit or View to colour the path by how fast the camera turns.

## 0.6.0.1

- Select several tracks, points or playlist entries with Ctrl + click and Shift + click, then drag them together or right-click for a menu.
- Move points to another track: drag them onto a track in the Hierarchy or below the tracks, or right-click them and choose Move to.
- Pressing Delete deletes every selected point.
- The buttons on a Hierarchy row show when you hover over it.
- A selected track or playlist entry is highlighted across its whole row.
- The User Guide's tables have more room around each cell.

## 0.5.1.1

- Fixed the camera shaking slightly while holding at the start or end of a Direction of travel track.
- Number fields can now be dragged left or right to change them. Double-click to type.
- The Camera window can move the camera along your view: choose Move (local), then drag Right, Up or Forward.
- Move (local) now moves anchors along the way they face.
- Fly speed no longer has a feather icon.

## 0.5.0.1

- A test build, the same as 0.5.0, to try out testing builds.

## 0.5.0

- Scenes save as you work, and you can keep as many as you like. Vista asks for a save folder the first time you open it.
- Save any track as a preset and add it to any scene.
- A User Guide: click the ? at the top right of the Vista window.
- Zoom and pan the timing graph.
- Clearer menus, a welcome screen for testers, a new icon, and many small fixes.

## 0.4.0

- New keys: E and Q fly up and down, Ctrl + Q and Ctrl + E roll, Space plays and pauses.
- A Camera window, with buttons to level the roll and reset the field of view.
- Choose whether the gizmo moves along the world's axes or the point's own.
- Hold Ctrl while dragging a timing key to move every later key with it.
- Track names show above their anchors, and tracks you aren't editing are darker.

## 0.3.0

- Vista starts in Off, with View beside it to see your tracks without editing them.

## 0.2.0

- First closed beta: scenes with several tracks on movable anchors, a playlist to play in Live, and Look At, Watch Target and Follow Target aims.
