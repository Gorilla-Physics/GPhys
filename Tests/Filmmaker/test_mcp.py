"""Exercise MCP discovery and calls over stdio with an isolated game mailbox."""

import json
import sys
import tempfile
import time
import unittest
from pathlib import Path

import anyio
from mcp import ClientSession, StdioServerParameters, stdio_client

SERVER = Path(__file__).resolve().parents[2] / "Tools" / "Filmmaker" / "server.py"


class FilmmakerMcpTest(unittest.IsolatedAsyncioTestCase):
    async def test_stdio(self):
        with tempfile.TemporaryDirectory() as root:
            params = StdioServerParameters(command=sys.executable, args=[str(SERVER)],
                                           env={"LOCALAPPDATA": root})
            folder = Path(root) / "GPhys" / "FilmMcp"

            async def respond(expected, response):
                with anyio.fail_after(5):
                    while not (path := next(folder.glob("*.request"), None)):
                        await anyio.sleep(0.01)
                payload = json.loads(path.read_text())
                self.assertGreater(payload.pop("expires"), time.time() * 1000)
                self.assertEqual(payload, expected)
                path.unlink()
                temp = path.with_suffix(".writing")
                temp.write_text(json.dumps(response))
                temp.rename(path.with_suffix(".reply"))

            async with stdio_client(params) as streams, ClientSession(*streams) as client:
                await client.initialize()
                tools = {tool.name for tool in (await client.list_tools()).tools}
                self.assertTrue({"film_status", "film_add_shot", "film_export"} <= tools)
                async with anyio.create_task_group() as group:
                    group.start_soon(respond, {"command": "shot", "cameraId": "cam1",
                                               "start": 2, "duration": 3}, {"result": {"id": "shot1"}})
                    result = await client.call_tool("film_add_shot", {"camera_id": "cam1", "start": 2, "duration": 3})
                    self.assertFalse(result.is_error)
                    self.assertEqual(result.structured_content["id"], "shot1")
                    group.start_soon(respond, {"command": "undo"}, {"error": "Nothing to undo."})
                    result = await client.call_tool("film_history", {"action": "undo"})
                    self.assertTrue(result.is_error)
                    self.assertIn("Nothing to undo.", result.content[0].text)
                self.assertFalse(list(folder.iterdir()))


if __name__ == "__main__":
    unittest.main()
