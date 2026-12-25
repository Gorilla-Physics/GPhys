# GPhys Filmmaker MCP

The stdio server controls the current project in one running GPhys instance on Windows. It uses the editor's undo history and render settings. Build and install the updated plugin first.

1. Add `-gphysFilmMcp` to the game's launch options and start the game.
2. Install uv and register this script in your MCP client. For Codex, add this block to your config.toml, adjusting the checkout path if needed.

   ```toml
   [mcp_servers.filmmaker]
   command = "uv"
   args = ["run", "--script", "D:/repos/GPhys/Tools/Filmmaker/server.py"]
   ```

3. Restart the client and call `film_status`. Use `film_open` to enter the editor. To work on an existing film, load it in the editor first.

Only enable the flag for trusted local sessions. Any process with write access to `%LOCALAPPDATA%\GPhys\FilmMcp` can issue these commands while the flag is active. No network listener is started. Remove the flag and restart the game to disable access.

## Example workflow

- Inspect `film_timeline` for existing cameras and shots. Times are seconds.
- Call `film_add_camera` with `{"name":"Wide"}` and use the returned ID in subsequent calls.
- Call `film_key_camera` with `{"camera_id":"cam1","time":0,"x":0,"y":2,"z":-4,"pitch":0,"yaw":0,"roll":0,"fov":60}`, replacing cam1 with that ID. Repeat at time 4 with z set to -2 for a push in.
- Call `film_add_shot` with the camera ID, start 0 and duration 4. Add an optional opening caption with `film_add_title`.
- Use `film_seek` and `film_playback` to review. Use `film_history` to undo or redo. The editor can group rapid edits with the same label.
- Use `film_render_still` for a local PNG, `film_save` to save the active project, or `film_export` to start rendering. Export can autosave. Poll `film_status` for mode, progress and the editor's last message.

Only status is available during recording or export. Keep the game updating while using tools. If a call times out after the game accepted it, inspect status and the timeline before repeating an edit.

## Verification

From the repository root, run `uv run --with mcp==2.3.0 Tests/Filmmaker/test_mcp.py` for the stdio client test with a simulated editor. Run `Tests/Filmmaker/Run.ps1` for the Unity player regression, including the game-side bridge.
