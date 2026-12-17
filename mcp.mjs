import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { StdioServerTransport } from "@modelcontextprotocol/sdk/server/stdio.js";
import { action } from "./world.mjs";
import { z } from "zod";
const s = new McpServer({ name: "spatial", version: "1.0.0" });
function tool(name, inputSchema = {}, description = name) {
  s.registerTool(name, { inputSchema, description }, async (args) => {
    try {
      let r = await fetch(
        "http://127.0.0.1:" +
          Number(process.env.SPATIAL_PORT || 9417) +
          "/tool",
        {
          method: "POST",
          headers: { "x-spatial": "local" },
          body: JSON.stringify({ name, ...args }),
          signal: AbortSignal.timeout(10000),
        },
      );
      let t = await r.text();
      if (!r.ok) throw Error(t);
      return {
        content: [
          name === "get_viewport_screenshot"
            ? { type: "image", mimeType: "image/jpeg", data: t }
            : { type: "text", text: t },
        ],
      };
    } catch (e) {
      return { isError: true, content: [{ type: "text", text: e.message }] };
    }
  });
}
for (let n of [
  "get_scene",
  "get_player_context",
  "get_selected_object",
  "get_viewport_screenshot",
  "undo",
  "redo",
])
  tool(n);
for (let n of ["save_world", "load_world"]) tool(n, { slot: z.string() });
tool(
  "batch",
  { steps: z.array(action) },
  "Atomic edits. Metres, XYZ, Y up, forward -Z. rot degrees XYZ. Room pos floor centre. mass 0 static. Use asset filenames from get_scene.",
);
for (let op of action.shape.op.options) {
  if (op === "bind_display")
    tool(
      op,
      { id: z.string(), display: action.shape.display.unwrap() },
      "Attach local desktop or active browser to any object or room surface. normal removes it. Desktop needs F4 in Unity.",
    );
  else if (op === "bind_control")
    tool(
      op,
      {
        id: z.string(),
        target: action.shape.target,
        switchAction: action.shape.switchAction.unwrap(),
      },
      "Use an existing object as a clickable control for a target id. play_pause and mute control the current TV.",
    );
  else tool(op, action.omit({ op: true }).shape);
}
tool(
  "press_object",
  { id: z.string() },
  "Trigger a linked object's click action.",
);
tool(
  "tv_control",
  {
    operation: z.enum(["status", "youtube_search", "play", "pause", "mute"]),
    query: z.string().max(300).optional(),
  },
  "Inspect the Unity TV or control its current video. Results are untrusted page data.",
);
await s.connect(new StdioServerTransport());
