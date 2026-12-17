const { spawn } = require("node:child_process"),
  path = require("node:path"),
  fs = require("fs");
const port = "19421",
  dir = fs.mkdtempSync(path.join(require("os").tmpdir(), "spatial-tv-"));
let env = { ...process.env, SPATIAL_DATA: dir, SPATIAL_PORT: port };
let server = spawn(process.execPath, ["server.mjs"], {
  env,
  windowsHide: true,
});
server.stderr.pipe(process.stderr);
server.stdout.once("data", async () => {
  let app;
  try {
    const call = async (name, args = {}) => {
      let r = await fetch("http://127.0.0.1:" + port + "/tool", {
        method: "POST",
        headers: { "x-spatial": "local" },
        body: JSON.stringify({ name, ...args }),
      });
      if (!r.ok) throw Error(await r.text());
      return name === "get_viewport_screenshot" ? r.text() : r.json();
    };
    await call("batch", {
      steps: [
        {
          op: "create_object",
          id: "tv",
          pos: [0, 1.3, 0],
          size: [3.35, 1.95, 0.1],
          color: "#151517",
        },
        {
          op: "create_browser",
          parent: "tv",
          id: "yt",
          pos: [0, 0, 0.056],
          size: [3.2, 1.8, 0.01],
          url: "https://www.youtube.com/",
        },
      ],
    });
    app = spawn(
      path.resolve("WindowsLive/Spatial.exe"),
      [
        "-batchmode",
        "-screen-width",
        "1100",
        "-screen-height",
        "660",
        "-logFile",
        path.join(dir, "player.log"),
      ],
      { windowsHide: true, env },
    );
    for (let i = 0; i < 10; i++) {
      await new Promise((r) => setTimeout(r, 1500));
      let result = await call("tv_control", { operation: "status" });
      console.log(
        result.info,
        result.title,
        result.requiresUser,
        result.playing,
      );
      if (i >= 4 && result.title) break;
    }
    const dest = path.join(dir, "tv.jpg");
    fs.writeFileSync(
      dest,
      Buffer.from(await call("get_viewport_screenshot"), "base64"),
    );
    console.log(dest);
  } finally {
    app?.kill();
    server.kill();
  }
});
