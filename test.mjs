import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { StdioClientTransport } from "@modelcontextprotocol/sdk/client/stdio.js";
import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
process.env.SPATIAL_PORT = "19419";
let dir = fs.mkdtempSync(path.join(os.tmpdir(), "spatial-"));
let p = spawn(process.execPath, ["server.mjs"], {
  env: { ...process.env, SPATIAL_DATA: dir },
});
p.stderr.pipe(process.stderr);
let c = new Client({ name: "test", version: "1" });
try {
  await Promise.race([
    new Promise((r) => p.stdout.once("data", r)),
    new Promise((_, no) =>
      p.once("exit", () => no(Error("Server fehlgeschlagen"))),
    ),
  ]);
  await c.connect(
    new StdioClientTransport({
      command: process.execPath,
      env: { ...process.env },
      args: ["mcp.mjs"],
    }),
  );
  let call = async (name, args = {}) => {
    let r = await c.callTool({ name, arguments: args });
    if (r.isError) throw Error(r.content[0].text);
    return JSON.parse(r.content[0].text);
  };
  let count = async () => (await call("get_scene")).world.objects.length;
  assert.equal(await count(), 6);
  let steps = [
    { op: "create_object", id: "a" },
    { op: "delete_object", id: "missing" },
  ];
  await assert.rejects(call("batch", { steps }));
  assert.equal(await count(), 6);
  steps.pop();
  steps.push({ op: "resize_room", id: "studio", size: [14, 4, 14] });
  await call("batch", { steps });
  assert.equal(await count(), 7);
  await call("undo");
  assert.equal(await count(), 6);
  await call("redo");
  assert.equal(await count(), 7);
  await call("save_world", { slot: "Test" });
  await call("delete_object", { id: "a" });
  await call("load_world", { slot: "Studio" });
  assert.equal(await count(), 7);
  await call("batch", {
    steps: [
      { op: "create_object", id: "housing", mass: 3 },
      { op: "create_object", id: "lens", parent: "housing", emission: 2 },
      { op: "create_light", id: "lamp", parent: "housing" },
    ],
  });
  await assert.rejects(
    call("update_object", { id: "housing", parent: "lens" }),
  );
  await call("duplicate_object", { id: "housing" });
  assert.equal(await count(), 13);
  await call("delete_object", { id: "housing" });
  assert.equal(await count(), 10);
  await call("undo");
  assert.equal(await count(), 13);
  const item = async (id) =>
    (await call("get_scene")).world.objects.find((o) => o.id === id);
  await call("bind_display", { id: "studio_ceiling", display: "desktop" });
  await call("bind_control", {
    id: "a",
    target: "studio_ceiling",
    switchAction: "toggle_display",
  });
  await call("press_object", { id: "a" });
  assert.equal((await item("studio_ceiling")).displayOff, true);
  await call("undo");
  assert.equal((await item("studio_ceiling")).displayOff, false);
  await call("bind_control", {
    id: "a",
    target: "lamp",
    switchAction: "toggle_light",
  });
  await call("press_object", { id: "a" });
  assert.equal((await item("lamp")).lightOff, true);
  await call("bind_control", {
    id: "a",
    target: "housing",
    switchAction: "toggle_spin",
  });
  await call("press_object", { id: "a" });
  assert.equal((await item("housing")).behavior, "spin");
  await call("create_browser", {
    id: "tv",
    parent: "housing",
    url: "https://www.youtube.com",
  });
  await call("bind_display", { id: "housing", display: "desktop" });
  assert.equal((await item("tv")).display, "desktop");
  await assert.rejects(
    call("bind_control", { id: "a", switchAction: "shell" }),
  );
  await call("bind_control", { id: "a", switchAction: "media_play_pause" });
  await assert.rejects(call("press_object", { id: "a" }));
  console.log("MCP OK", (await c.listTools()).tools.length);
  if (process.argv[2])
    await new Promise((r) =>
      spawn(process.execPath, [process.argv[2]], { stdio: "inherit" }).on(
        "exit",
        (n) => {
          process.exitCode = n;
          r();
        },
      ),
    );
} finally {
  await c.close();
  p.kill();
}
