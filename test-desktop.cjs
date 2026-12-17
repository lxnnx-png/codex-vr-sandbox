const { spawn } = require("node:child_process"),
  path = require("node:path"),
  fs = require("node:fs");
let env = {
  ...process.env,
  SPATIAL_DATA: fs.mkdtempSync(
    path.join(require("node:os").tmpdir(), "spatial-desktop-"),
  ),
  SPATIAL_PORT: "19418",
};
const server = spawn(process.execPath, ["server.mjs"], {
  env,
  windowsHide: true,
});
const log = path.join(env.SPATIAL_DATA, "player.log");
server.stderr.pipe(process.stderr);
server.stdout.once("data", async () => {
  const { WebSocketServer, WebSocket: WS } = require("ws");
  const proxy = new WebSocketServer({ port: 19420, host: "127.0.0.1" });
  let client;
  proxy.on("connection", (c) => {
    client = c;
    let remote = new WS("ws://127.0.0.1:19418");
    remote.on("message", (m) => c.send(m.toString()));
    c.on("message", (m) => {
      if (remote.readyState === 1) remote.send(m.toString());
    });
    c.on("close", () => remote.close());
  });
  env.SPATIAL_PORT = "19420";
  let app = spawn(
    path.resolve("WindowsLive/Spatial.exe"),
    [
      "-batchmode",
      "-screen-width",
      "1100",
      "-screen-height",
      "660",
      "-logFile",
      log,
    ],
    { env, windowsHide: true },
  );
  try {
    for (let n = 0; n < 60; n++) {
      await new Promise((r) => setTimeout(r, 500));
      if (app.exitCode != null) throw Error("Player exit " + app.exitCode);
      let call = async (name, args = {}) =>
        (
          await fetch("http://127.0.0.1:19418/tool", {
            method: "POST",
            headers: { "x-spatial": "local" },
            body: JSON.stringify({ name, ...args }),
          })
        ).json();
      let context = await call("get_player_context");
      if (context.position) {
        console.log(context);
        const { Client } = require("@modelcontextprotocol/sdk/client/index.js");
        const {
          StdioClientTransport,
        } = require("@modelcontextprotocol/sdk/client/stdio.js");
        let mcp = new Client({ name: "regression", version: "1" });
        await mcp.connect(
          new StdioClientTransport({
            command: process.execPath,
            args: ["mcp.mjs"],
            env: { ...process.env, SPATIAL_PORT: "19418" },
          }),
        );
        try {
          client.send(JSON.stringify({ error: "Testfehler" }));
          client.send(JSON.stringify({ status: "Test", busy: true }));
          client.send(JSON.stringify({ status: "Ende", busy: false }));
          let ws = new WebSocket("ws://127.0.0.1:19418");
          await new Promise((r) => (ws.onopen = r));
          ws.send(JSON.stringify({ name: "delete_object", id: "missing" }));
          await new Promise((r) => setTimeout(r, 350));
          ws.close();
          for (const [name, args] of [
            ["bind_display", { id: "studio_ceiling", display: "desktop" }],
            ["bind_display", { id: "studio_front", display: "desktop" }],
            [
              "create_object",
              { id: "switch1", pos: [-1, 1, 1], size: [0.2, 0.2, 0.2] },
            ],
            [
              "bind_control",
              {
                id: "switch1",
                target: "studio_ceiling",
                switchAction: "toggle_display",
              },
            ],
            ["press_object", { id: "switch1" }],
          ]) {
            let response = await mcp.callTool({ name, arguments: args });
            if (response.isError) throw Error(response.content[0].text);
          }
          if (context.desktopEnabled !== false)
            throw Error("Bildschirm ohne lokale Freigabe");
          let reply = await mcp.callTool({
            name: "create_object",
            arguments: {
              id: "probe",
              pos: [0, 2, 0],
              mass: 1,
              color: "#4488cc",
            },
          });
          if (reply.isError) throw Error(reply.content[0].text);
          await new Promise((r) => setTimeout(r, 2000));
          let img = await mcp.callTool({
            name: "get_viewport_screenshot",
            arguments: {},
          });
          if (img.isError) throw Error(img.content[0].text);
          const shot = path.join(env.SPATIAL_DATA, "room.jpg");
          fs.writeFileSync(shot, Buffer.from(img.content[0].data, "base64"));
          console.log(shot);
        } finally {
          await mcp.close();
        }
        await new Promise((r) => setTimeout(r, 1600));
        let scene = await call("get_scene");
        let obj = scene.world.objects.at(-1);
        console.log(obj.id, obj.pos);
        if (obj.id !== "probe" || Math.abs(obj.pos[1] - 0.5) > 0.03)
          throw Error("Rigidbody");
        return;
      }
    }
    throw Error("Timeout");
  } finally {
    proxy.close();
    app.kill();
    server.kill();
  }
});
