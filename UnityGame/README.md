# The Unity game (first playable version)

Two players take turns on one computer. Everything you see (table, balls, cue, camera,
scoreboard) is built automatically when you press Play; there is nothing to set up in
the Unity editor.

## Getting it running

1. **Install Unity Hub** from https://unity.com/download and sign in (a free Unity
   Personal account is fine).
2. In Unity Hub choose **Installs > Install Editor** and pick **Unity 6 (LTS)**. The
   default options are fine.
3. Choose **Projects > New project**, pick the **Universal 3D** template, call it
   `SnookerGame`, and press **Create project**. Wait for Unity to open.
4. Get this repository onto your computer (on GitHub: **Code > Download ZIP**, then unzip).
5. Find the folder `UnityGame/Assets/Snooker` in what you unzipped. Drag that `Snooker`
   folder into the **Assets** folder shown in Unity's **Project** window (bottom of the
   screen). Wait while Unity imports it.
6. Press the **Play** button (the triangle at the top of the Unity window).

You should see the table with the balls set up for a break-off.

## If the controls do not respond

This should not be needed (the game has been seen working in a fresh Unity 6 project),
but if the mouse and buttons ever do nothing, choose **Edit > Project Settings > Player >
Other Settings > Active Input Handling**, set it to **Both**, and let Unity restart.

## Tip

The game is easier to see full size: click the **Play Focused** drop-down above the game
picture, choose **Play Maximized**, then press Play.

## Controls

| Do this | To |
|---|---|
| Drag with the left mouse button | Aim (hold Shift for fine aim) |
| Left / Right arrow keys | Fine aim |
| Up / Down arrow keys, or the Power slider | Change power |
| Tip sliders | Hit the cue ball off-centre: low for back spin, high for top spin |
| Space, or the Shoot button | Play the shot |
| Mouse wheel | Zoom |
| T, or the Top view button | Switch between the view behind the cue and the view from above |
| The two extra sliders (when the cue ball is in hand) | Move the cue ball within the D |
| New frame button | Start again |

## If something goes wrong

Look at Unity's **Console** window (Window > General > Console). Anything in red is an
error. Copy the text of the first red message and send it over.

## What is in this folder

- `Assets/Snooker/Plugins/` holds `SnookerPhysics.dll` and `SnookerRules.dll`: the
  physics and rules libraries from the rest of this repository, built in the form Unity
  can load. They are rebuilt by running `sh build-unity-plugins.sh` from the top folder.
- `Assets/Snooker/Scripts/` holds the three game scripts:
  - `SnookerBootstrap.cs` starts the game when you press Play.
  - `TableView.cs` builds the table and balls and moves the balls.
  - `GameController.cs` handles aiming, shooting, the camera and the scoreboard.
- `CompileCheck/` is not part of the game. It lets the scripts be checked for typing
  mistakes without opening Unity.
