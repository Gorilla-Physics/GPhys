# /// script
# requires-python = ">=3.10"
# dependencies = ["mcp==2.3.0"]
# ///
"""Local stdio tools for the GPhys Filmmaker editor."""

import json
import os
import time
import uuid
from pathlib import Path
from typing import Any, Literal

import anyio
from mcp.server import MCPServer
from mcp.server.mcpserver.exceptions import ToolError

server = MCPServer("GPhys Filmmaker", instructions="Open the editor first. Times are in seconds.")
folder = Path(os.environ["LOCALAPPDATA"]) / "GPhys" / "FilmMcp"


async def send(command: str, **arguments) -> dict[str, Any]:
    folder.mkdir(parents=True, exist_ok=True)
    base = folder / uuid.uuid4().hex
    temporary = base.with_suffix(".tmp")
    request = base.with_suffix(".request")
    reply = base.with_suffix(".reply")
    timeout = 30 if command in {"export", "save", "still", "open"} else 5
    deadline = time.monotonic() + timeout
    try:
        payload = dict(command=command, expires=int((time.time() + timeout) * 1000), **arguments)
        temporary.write_text(json.dumps(payload, allow_nan=False), encoding="utf-8")
        temporary.rename(request)
        while not reply.exists():
            if time.monotonic() >= deadline:
                if request.exists():
                    raise ToolError("No response. Run GPhys with -gphysFilmMcp and keep the game active.")
                raise ToolError("Command may have run. Check status and timeline before retrying.")
            await anyio.sleep(0.05)
        response = json.loads(reply.read_text(encoding="utf-8-sig"))
        if "error" in response:
            raise ToolError(response["error"])
        return response["result"]
    finally:
        for path in (temporary, request, reply):
            path.unlink(missing_ok=True)


@server.tool()
async def film_status() -> dict[str, Any]:
    """Inspect editor mode, project, playback, save state and export progress."""
    return await send("status")


@server.tool()
async def film_open() -> dict[str, Any]:
    """Open the in-game editor on the current project, like pressing F9 when closed."""
    return await send("open")


@server.tool()
async def film_timeline() -> dict[str, Any]:
    """List camera IDs, shots, titles, recordings and clips in the open editor."""
    return await send("timeline")


@server.tool()
async def film_playback(action: Literal["play", "pause"]) -> dict[str, Any]:
    """Start or pause timeline playback."""
    return await send(action)


@server.tool()
async def film_seek(time: float) -> dict[str, Any]:
    """Pause and move to a time within the project, in seconds."""
    return await send("seek", time=time)


@server.tool()
async def film_add_camera(name: str) -> dict[str, Any]:
    """Create a camera from the current view and return its ID."""
    return await send("camera", name=name)


@server.tool()
async def film_key_camera(camera_id: str, time: float, x: float, y: float, z: float,
                          pitch: float, yaw: float, roll: float, fov: float) -> dict[str, Any]:
    """Set a camera key in Unity world coordinates. Euler angles are degrees (-360 to 360), FOV 1 to 179."""
    return await send("key", cameraId=camera_id, time=time, x=x, y=y, z=z,
                      pitch=pitch, yaw=yaw, roll=roll, fov=fov)


@server.tool()
async def film_add_shot(camera_id: str, start: float, duration: float) -> dict[str, Any]:
    """Cut to a camera for the given interval. Overlapping shots favor the latest start."""
    return await send("shot", cameraId=camera_id, start=start, duration=duration)


@server.tool()
async def film_add_title(text: str, start: float, duration: float) -> dict[str, Any]:
    """Add a centered title with default styling and fades."""
    return await send("title", text=text, start=start, duration=duration)


@server.tool()
async def film_history(action: Literal["undo", "redo"]) -> dict[str, Any]:
    """Undo or redo the editor's latest change, including manual edits."""
    return await send(action)


@server.tool()
async def film_save() -> dict[str, Any]:
    """Save the current project to disk using the editor's Save action."""
    return await send("save")


@server.tool()
async def film_render_still() -> dict[str, Any]:
    """Render the current view to PNG at the playhead and return its local path."""
    return await send("still")


@server.tool()
async def film_export() -> dict[str, Any]:
    """Start export using current project settings. May autosave. Poll film_status for completion."""
    return await send("export")


if __name__ == "__main__":
    server.run()
