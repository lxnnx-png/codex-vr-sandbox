import { providers, makeImage } from "./images.js";
import * as T from "three";
import {
  renderScreens,
  sync,
  scene,
  cam,
  rig,
  renderer,
  items,
  player,
  step,
  resize,
} from "./scene.js";
const $ = (s) => document.querySelector(s),
  socket = new WebSocket("ws://" + location.host),
  send = (m) => socket.readyState === 1 && socket.send(JSON.stringify(m)),
  cmd = (name, args = {}) => send({ name, ...args }),
  msg = (t) => ($("#status").textContent = t);
let selected = null,
  held,
  dist = 2,
  hit,
  world,
  slots,
  saves = [],
  generation,
  slot,
  ref,
  busy,
  tab = 0,
  quality = 1,
  smooth = false,
  playing = false,
  keys = {},
  xr = false,
  hand,
  turnReady = true;
const ray = new T.Raycaster(),
  outline = new T.BoxHelper(new T.Mesh(), 0x6478ff);
scene.add(outline);
outline.visible = false;
function choose(id) {
  selected = id;
  let i = items.get(id),
    a = $("aside");
  a.hidden = !i;
  a.replaceChildren();
  outline.visible = !!i;
  if (!i) return;
  let o = i.o;
  a.innerHTML =
    "<h3></h3><div class=row><input type=color><button>Schließen</button></div>";
  a.querySelector("h3").textContent = id.slice(0, 22);
  a.querySelector("button").onclick = () => choose(null);
  let color = a.querySelector("input");
  color.value = o.color;
  color.onchange = () => cmd("update_object", { id, color: color.value });
  for (let [k, label] of Object.entries({
    pos: o.parent ? "Position relativ zu " + o.parent : "Position",
    size: "Größe",
    rot: "Rotation °",
    ...(!o.parent && o.kind !== "light"
      ? { mass: "Masse in kg · 0 fixiert" }
      : {}),
    ...(o.emission !== undefined ? { emission: "Leuchtstärke" } : {}),
    roughness: "Rauheit",
    ...(o.kind === "light" ? { power: "Lichtstärke" } : {}),
  })) {
    let row = document.createElement("div");
    row.className = "row";
    a.insertAdjacentHTML("beforeend", "<label>" + label + "</label>");
    a.append(row);
    for (let v of [o[k]].flat()) {
      let el = document.createElement("input");
      el.type = "number";
      el.step = 0.1;
      el.value = +v.toFixed(3);
      row.append(el);
      el.onchange = () =>
        cmd("update_object", {
          id,
          [k]:
            row.children.length === 1
              ? +el.value
              : [...row.children].map((c) => +c.value),
        });
    }
  }
  a.insertAdjacentHTML(
    "beforeend",
    "<div class=row><select><option>none<option>float<option>spin<option>slide<option>door</select><button id=grab>Greifbar</button></div><div class=row><button id=copy>Kopieren</button><button id=del>Löschen</button></div>",
  );
  let s = a.querySelector("select");
  s.value = o.behavior;
  s.onchange = () => cmd("attach_behavior", { id, behavior: s.value });
  if (o.parent || o.kind === "light") {
    s.hidden = true;
    $("#grab").hidden = true;
  }
  $("#grab").classList.toggle("dark", o.grab);
  $("#grab").onclick = () => cmd("set_interaction", { id, grab: !o.grab });
  $("#copy").onclick = () => cmd("duplicate_object", { id });
  $("#del").onclick = () => cmd("delete_object", { id });
  if (i.video) a.append(i.video);
  if (o.kind === "browser") {
    let b = document.createElement("button");
    b.textContent = "Adresse ändern";
    b.onclick = () => {
      let url = prompt("HTTPS-Adresse", o.url);
      if (url) cmd("update_object", { id, url });
    };
    a.append(b);
  }
}
socket.onmessage = (e) => {
  let m = JSON.parse(e.data);
  if (m.world) {
    const changed = generation != null && generation !== m.roomGeneration;
    generation = m.roomGeneration;
    saves = m.saves || [];
    world = m.world;
    slot = m.slot;
    slots = m.slots;
    $("#badge").textContent = slot + "　·　Lokal";
    if (changed) {
      held = selected = null;
      const room = world.rooms[0];
      const [x,y,z] = room?.pos || [0,0,0];
      player.position.set(x,y+.84,z+Math.min(3,(room?.size[2] || 12)/4));
      player.velocity.setZero();
    }
    sync(world,changed);
    if (held && items.get(held.o.id) !== held) held = null;
    choose(selected);
    if (tab === 2 || tab === 1) menu(tab);
  }
  if (m.roomInfo) msg(m.roomInfo);
  if (m.error) msg(m.error);
  if ("status" in m) {
    busy = m.busy;
    msg(m.status);
    $("#go").textContent = busy ? "■" : "↑";
  }
  if (m.shot && !xr)
    send({
      shot: m.shot,
      image: renderer.domElement.toDataURL("image/jpeg", 0.65).split(",")[1],
    });
};
socket.onclose = () => {
  $("#badge").textContent = "Getrennt";
  msg("Server starten und Seite neu laden.");
};
function context() {
  return {
    position: cam.getWorldPosition(new T.Vector3()).toArray(),
    direction: ray.ray.direction.toArray(),
    selected,
    pointed: hit?.object.userData.id,
    point: hit?.point.toArray(),
  };
}
setInterval(() => send({ context: context() }), 350);
function ask() {
  let q = $("#query");
  if (busy) return send({ cancel: true });
  if (q.value.trim()) {
    send({ context: context() });
    send({ prompt: q.value, ref });
    q.value = "";
  }
}
$("form").onsubmit = (e) => {
  e.preventDefault();
  ask();
};
$("#undo").onclick = () => cmd("undo");
$("#redo").onclick = () => cmd("redo");
function create(kind, extra = {}) {
  let pos = ray.ray.at(2.7, new T.Vector3()).toArray();
  pos[1] = Math.max(0.7, pos[1] - 0.5);
  let id = kind + "_" + crypto.randomUUID().slice(0, 6);
  selected = id;
  cmd("create_object", {
    kind,
    id,
    pos,
    size: [0.75, 0.75, 0.75],
    mass: 1,
    color: "#889fee",
    ...extra,
  });
}
const labels = ["✦　Assistent", "Objekte", "Welt", "Medien", "Einstellungen"];
function menu(n) {
  tab = n;
  let p = $("#panel");
  p.replaceChildren();
  $("nav").replaceChildren();
  function button(label, fn, parent = p) {
    let b = document.createElement("button");
    b.textContent = label;
    b.onclick = fn;
    parent.append(b);
    return b;
  }
  labels.forEach((v, j) =>
    button(v, () => menu(j), $("nav")).classList.toggle("on", j === n),
  );
  if (n === 1) {
    for (let [k, v] of Object.entries({
      box: "Würfel",
      sphere: "Kugel",
      cylinder: "Zylinder",
      light: "Licht",
      clock: "Uhr",
      door: "Tür",
    }))
      button(v, () =>
        create(
          k === "door" ? "box" : k,
          k === "door"
            ? { behavior: "door", mass: 0, size: [1, 2, 0.1] }
            : k === "light"
              ? { mass: 0, color: "#ffe1ad", size: [0.2, 0.2, 0.2], power: 12 }
              : k === "clock"
                ? { mass: 0, size: [1, 0.5, 0.1], color: "#ffffff" }
                : {},
        ),
      );
    let s = document.createElement("select");
    s.style.maxWidth = "100%";
    s.add(new Option("Objekt auswählen", ""));
    items.forEach((i, id) => s.add(new Option(id, id)));
    s.onchange = () => choose(s.value);
    p.append(s);
  }
  if (n === 2 && world) {
    let s = document.createElement("select");
    slots.forEach((v) => s.add(new Option(v, v)));
    s.value = slot;
    s.onchange = () => cmd("load_world", { slot: s.value, generation });
    p.append(s);
    button("Spielstand speichern", () => {
      const key = prompt("Name des Spielstands")?.trim();
      if (!key) return;
      const existing = saves.find(v => v.toLowerCase() === key.toLowerCase());
      if (existing && !confirm("„"+existing+"“ überschreiben?")) return;
      cmd("save_checkpoint", { slot:existing || key, overwrite:!!existing, generation, steps:poses() });
    });
    if (saves.length) {
      const saved = document.createElement("select");
      saves.forEach(v => saved.add(new Option(v,v)));
      p.append(saved);
      button("Spielstand laden", () => {
        if (confirm("Aktuellen Raum durch „"+saved.value+"“ ersetzen?"))
          cmd("restore_checkpoint", {slot:saved.value,generation,steps:poses()});
      });
    }
    button("Raum zurücksetzen", () => {
      if (confirm("Alle Gegenstände entfernen und den Standardraum herstellen?"))
        cmd("reset_world",{generation,steps:poses()});
    });
    button("Kopie", () => {
      let v = prompt("Neuer Weltname");
      if (v && !slots.includes(v)) cmd("save_world", { slot: v });
    });
    button("Export", () => {
      let a = document.createElement("a");
      a.href = URL.createObjectURL(new Blob([JSON.stringify(world, null, 2)]));
      a.download = slot + ".json";
      a.click();
    });
    button("Import", () => $("#file").click());
    for (let r of world.rooms) {
      let row = document.createElement("div");
      row.className = "row";
      p.append(row);
      row.append(r.id + " ");
      let fields = r.size.map((v) => {
        let f = document.createElement("input");
        f.type = "number";
        f.value = v;
        row.append(f);
        return f;
      });
      button(
        "Ändern",
        () =>
          cmd("resize_room", { id: r.id, size: fields.map((f) => +f.value) }),
        row,
      );
    }
  }
  if (n === 3) {
    for (let name of providers.keys())
      button(name, async () => {
        try {
          let q = prompt("Bildbeschreibung");
          if (q)
            await upload(
              await makeImage(
                name,
                q,
                ref
                  ? new File(
                      [await (await fetch("/assets/" + ref)).blob()],
                      ref,
                    )
                  : null,
              ),
            );
        } catch (e) {
          msg(e.message);
        }
      });
    button("Browser", () => {
      let url = prompt("Öffentliche HTTPS-Adresse");
      if (url)
        create("browser", {
          url,
          size: [2.4, 1.35, 0.05],
          mass: 0,
          color: "#252835",
        });
    });
    button("Bild, GLB oder Video öffnen", () => $("#file").click());
    if (ref) {
      button("Als Poster", () =>
        create("poster", {
          asset: ref,
          mass: 0,
          color: "#ffffff",
          size: [2, 1.3, 0.04],
        }),
      );
      button(
        "Als Textur",
        () =>
          selected &&
          cmd("set_texture", { id: selected, asset: ref, color: "#ffffff" }),
      );
    }
  }
  if (n === 4) {
    button("Sparsam", () => resize((quality = 0.7)));
    button("Hoch", () => resize((quality = 1)));
    button(smooth ? "Drehung · fließend" : "Drehung · 30°", () => {
      smooth = !smooth;
      menu(4);
    });
    button("Position zurücksetzen", () => player.position.set(0, 1, 0));
  }
}
menu(0);
$("#add").onclick = () => $("#file").click();
async function upload(f) {
  if (!f) return;
  let ext = f.name.split(".").pop().toLowerCase();
  if (ext === "json") {
    if (confirm("Aktuelle Szene ersetzen?"))
      cmd("import", { data: JSON.parse(await f.text()) });
    return;
  }
  let r = await fetch("/upload/" + ext, {
      method: "POST",
      headers: { "x-spatial": "local" },
      body: f,
    }),
    asset = await r.text();
  if (!r.ok) return msg(asset);
  if (/png|webp|jpe?g/.test(ext)) {
    ref = asset;
    $("#ref").hidden = false;
    $("#ref").textContent = f.name + " ×";
    menu(3);
  } else
    create(ext === "glb" ? "model" : "video", {
      asset,
      color: "#ffffff",
      mass: 0,
      size: ext === "glb" ? [1, 1, 1] : [2, 1.125, 0.05],
    });
}
$("#ref").onclick = () => {
  ref = null;
  $("#ref").hidden = true;
  menu(tab);
};
$("#file").onchange = (e) => {
  upload(e.target.files[0]).catch((e) => msg(e.message));
  e.target.value = "";
};
window.ondragover = (e) => e.preventDefault();
window.ondrop = (e) => {
  e.preventDefault();
  upload(e.dataTransfer.files[0]).catch((e) => msg(e.message));
};
let rec;
function talk() {
  if (rec) return;
  let R = window.SpeechRecognition || window.webkitSpeechRecognition;
  if (!R) return msg("Keine Spracherkennung. Nutze Win + H im Textfeld.");
  rec = new R();
  rec.lang = "de-DE";
  rec.onresult = (e) => {
    $("#query").value = e.results[0][0].transcript;
    if (xr) {
      msg($("#query").value);
      return;
    }
    document.exitPointerLock();
    $("#query").focus();
  };
  rec.onerror = (e) => {
    document.exitPointerLock();
    msg("Sprache: " + e.error + " · Alternative Win + H");
  };
  rec.onend = () => {
    rec = null;
    $("#mic").classList.remove("active");
  };
  rec.start();
  $("#mic").classList.add("active");
}
$("#mic").onpointerdown = (e) => {
  e.target.setPointerCapture(e.pointerId);
  talk();
};
$("#mic").onpointerup = () => rec?.stop();
function interact() {
  if (xr && panel3.visible) {
    let h = ray.intersectObject(panel3)[0];
    if (h) {
      let row = Math.floor((1 - h.uv.y) * 6),
        col = Math.floor(h.uv.x * 2);
      actions[(row - 1) * 2 + col]?.[1]();
      return;
    }
  }
  let i = items.get(hit?.object.userData.id);
  if (i?.o.parent) i = items.get(i.o.parent);
  choose(i?.o.id);
  if (!i) return;
  if (i.video) {
    i.video.paused ? i.video.play() : i.video.pause();
    return;
  }
  if (i.o.behavior === "door") {
    i.open = !i.open;
    return;
  }
  if (i.o.kind === "switch") {
    let l = items.get(i.o.target);
    if (l) cmd("update_object", { id: l.o.id, power: l.o.power ? 0 : 8 });
    return;
  }
  if (i.o.grab && i.body && hit.distance < 6) {
    held = i;
    grabRotation.copy(i.mesh.quaternion);
    if (xr && hand) hand.getWorldQuaternion(lastHand);
    grabOffset
      .copy(i.mesh.position)
      .sub(ray.ray.at(Math.max(1.3, hit.distance), new T.Vector3()));
    dist = Math.max(1.3, hit.distance);
    const body = i.body;
    body.collisionFilterMask = ~player.collisionFilterGroup;
    body.type = body.constructor.DYNAMIC;
    body.mass = i.o.mass || 1;
    body.updateMassProperties();
    body.wakeUp();
  }
}
function release(force = 0) {
  if (!held) return;
  let { mesh, body, o } = held;
  held = null;
  body.collisionFilterMask = -1;
  if (!o.mass || o.behavior!=="none") {
    body.mass = 0;
    body.type = body.constructor.STATIC;
    body.velocity.setZero();
    body.angularVelocity.setZero();
    body.updateMassProperties();
    cmd("update_object", {
      id: o.id,
      pos: mesh.position.toArray(),
      rot: mesh.rotation.toArray().slice(0, 3).map(T.MathUtils.radToDeg),
    });
  } else if (force) body.velocity.copy(ray.ray.direction.clone().multiplyScalar(force));
}
let canvas = renderer.domElement;
$("#play").onclick = () => canvas.requestPointerLock();
canvas.onmousedown = (e) => {
  if (!playing) {
    canvas.requestPointerLock();
    return;
  }
  if (e.button === 0) interact();
  else release(9);
};
canvas.oncontextmenu = (e) => e.preventDefault();
window.onmouseup = () => release();
function rotateHeld(x, y, roll) {
  const view = cam.getWorldQuaternion(new T.Quaternion());
  const turn = new T.Quaternion().setFromEuler(new T.Euler(x, y, roll, "ZYX"));
  grabRotation.premultiply(view.clone().multiply(turn).multiply(view.invert())).normalize();
}
window.onwheel = (e) => {
  if (!xr && playing && held && keys.KeyR) {
    rotateHeld(0, 0, Math.sign(e.deltaY) * Math.PI / 12);
    return;
  }
  if (held) dist = T.MathUtils.clamp(dist - e.deltaY * 0.003, 1.3, 8);
};
document.onpointerlockchange = () => {
  playing = !!document.pointerLockElement;
  document.body.classList.toggle("play", playing);
  keys = {};
  release();
  $("#tip").textContent = playing
    ? "WASD · Linksklick greifen · R + Maus/Mausrad drehen · Rechtsklick werfen · Esc Menü"
    : "Klick in den Raum zum Bewegen　 ·　 Esc für das Menü　 ·　 V zum Sprechen";
};
window.onmousemove = (e) => {
  if (playing) {
    if (!xr && held && keys.KeyR) {
      const sensitivity = T.MathUtils.degToRad(.35);
      rotateHeld(e.movementY * sensitivity, e.movementX * sensitivity, 0);
      return;
    }
    rig.rotation.y -= e.movementX * 0.002;
    cam.rotation.x = T.MathUtils.clamp(
      cam.rotation.x - e.movementY * 0.002,
      -1.5,
      1.5,
    );
  }
};
window.onkeydown = (e) => {
  if (e.target.matches("input,select")) return;
  keys[e.code] = 1;
  if (e.code === "KeyV" && !e.repeat) talk();
  if (playing && e.code === "Space" && Math.abs(player.velocity.y) < 0.06)
    player.velocity.y = 5;
};
window.onkeyup = (e) => {
  keys[e.code] = 0;
  if (e.code === "KeyV") rec?.stop();
};
window.onblur = () => (keys = {});
window.onresize = () => resize(quality);
$("#vr").onclick = async () => {
  try {
    let session = await navigator.xr.requestSession("immersive-vr", {
      requiredFeatures: ["local-floor"],
    });
    await renderer.xr.setSession(session);
    xr = true;
    cam.position.set(0, 0, 0);
    cam.rotation.x = 0;
    session.onend = () => {
      xr = false;
      cam.position.y = 1.65;
      release();
    };
  } catch {
    msg("Kein WebXR-Headset verfügbar. SteamVR und OpenXR prüfen.");
  }
};
for (let j = 0; j < 2; j++) {
  let c = renderer.xr.getController(j);
  rig.add(c);
  let line = new T.Line(
    new T.BufferGeometry().setFromPoints([
      new T.Vector3(),
      new T.Vector3(0, 0, -3),
    ]),
    new T.LineBasicMaterial({ color: 0x677dff }),
  );
  c.add(line);
  c.addEventListener("connected", (e) => {
    if (e.data.handedness === "right") hand = c;
    else if (e.data.handedness === "left") {
      c.add(panel3);
      panel3.position.set(0, 0.15, -0.34);
      panel3.rotation.x = -0.25;
    }
  });
  c.addEventListener("selectstart", () => {
    if (c === hand) interact();
  });
  c.addEventListener("selectend", () => {
    if (c === hand) release();
  });
}
const lastHand = new T.Quaternion(),
  grabRotation = new T.Quaternion(),
  grabOffset = new T.Vector3();
let lastPaint = 0;
const surface = document.createElement("canvas");
surface.width = 768;
surface.height = 720;
const texture = new T.CanvasTexture(surface);
texture.colorSpace = T.SRGBColorSpace;
const panel3 = new T.Mesh(
  new T.PlaneGeometry(0.38, 0.356),
  new T.MeshBasicMaterial({
    map: texture,
    transparent: true,
    side: T.DoubleSide,
  }),
);
panel3.visible = false;
function videoTime(d) {
  let v = items.get(selected)?.video;
  if (v) v.currentTime = Math.max(0, v.currentTime + d);
}
const actions = [
  ["Würfel", () => create("box")],
  ["Kugel", () => create("sphere")],
  ["Zurück", () => cmd("undo")],
  ["Wiederholen", () => cmd("redo")],
  ["− 10 Sekunden", () => videoTime(-10)],
  ["+ 10 Sekunden", () => videoTime(10)],
  [
    "Leiser",
    () => {
      let v = items.get(selected)?.video;
      if (v) v.volume = Math.max(0, v.volume - 0.1);
    },
  ],
  [
    "Lauter",
    () => {
      let v = items.get(selected)?.video;
      if (v) v.volume = Math.min(1, v.volume + 0.1);
    },
  ],
  ["Diktat", () => (rec ? rec.stop() : talk())],
  ["Senden", ask],
];
function updatePanel(ms) {
  panel3.visible = !!panel3.parent;
  if (ms - lastPaint < 160) return;
  lastPaint = ms;
  let g = surface.getContext("2d");
  g.clearRect(0, 0, 768, 720);
  g.fillStyle = "#192137ed";
  g.beginPath();
  g.roundRect(0, 0, 768, 720, 48);
  g.fill();
  g.fillStyle = "white";
  g.font = "34px Segoe UI";
  g.fillText(
    (
      $("#query").value ||
      $("#status").textContent ||
      "Spatial   /   " + slot
    ).slice(0, 40),
    30,
    72,
    708,
  );
  actions.forEach(([label], j) => {
    let x = 16 + (j % 2) * 384,
      y = 125 + Math.floor(j / 2) * 120;
    g.fillStyle = "#ffffff22";
    g.beginPath();
    g.roundRect(x, y, 352, 98, 22);
    g.fill();
    g.fillStyle = "white";
    g.fillText(
      j === 9 && busy ? "Abbrechen" : j === 8 && rec ? "Stopp" : label,
      x + 25,
      y + 62,
    );
  });
  texture.needsUpdate = true;
}

let last = 0;
renderer.setAnimationLoop((ms) => {
  let dt = Math.min(0.05, (ms - last) / 1000);
  last = ms;
  if (!playing && !xr) keys = {};
  let x = (keys.KeyD || 0) - (keys.KeyA || 0),
    z = (keys.KeyS || 0) - (keys.KeyW || 0);
  if (xr) updatePanel(ms);
  else panel3.visible = false;
  if (xr)
    for (let s of renderer.xr.getSession().inputSources) {
      let a = s.gamepad?.axes;
      if (!a) continue;
      if (s.handedness === "left") {
        x = a[2] || 0;
        z = a[3] || 0;
      } else {
        let t = a[2] || 0;
        if (Math.abs(t) < 0.3) turnReady = true;
        else if (smooth) rig.rotation.y -= t * dt * 2;
        else if (turnReady) {
          rig.rotation.y -= (Math.sign(t) * Math.PI) / 6;
          turnReady = false;
        }
      }
    }
  let v = new T.Vector3(x, 0, z)
    .clampLength(0, 1)
    .applyQuaternion(rig.quaternion)
    .multiplyScalar(3.6);
  player.velocity.x = v.x;
  player.velocity.z = v.z;
  if (xr && hand) {
    ray.ray.origin.setFromMatrixPosition(hand.matrixWorld);
    ray.ray.direction.set(0, 0, -1).transformDirection(hand.matrixWorld);
  } else ray.setFromCamera({ x: 0, y: 0 }, cam);
  hit = ray.intersectObjects(
    [...items.values()].map((i) => i.mesh),
    false,
  )[0];
  if (held) {
    if (xr && hand) {
      let pose = hand.getWorldQuaternion(new T.Quaternion());
      let delta = pose.clone().multiply(lastHand.invert());
      lastHand.copy(pose);
      grabOffset.applyQuaternion(delta);
      grabRotation.premultiply(delta);
    }
    const body = held.body;
    const gain = (1-Math.exp(-34*dt))/Math.max(.001,dt);
    const target = ray.ray.at(dist,new T.Vector3()).add(grabOffset);
    const velocity = target.sub(held.mesh.position).multiplyScalar(gain).clampLength(0,10);
    const error = grabRotation.clone().multiply(held.mesh.quaternion.clone().invert());
    const axis = new T.Vector3(error.x,error.y,error.z);
    const angle = 2*Math.atan2(axis.length(),Math.abs(error.w))*Math.sign(error.w);
    body.wakeUp();
    body.velocity.copy(velocity);
    body.velocity.y += 9.81*Math.min(dt,1/15);
    body.angularVelocity.copy(axis.normalize().multiplyScalar(angle*gain).clampLength(0,8));
  }
  step(dt, ms / 1000, held);
  if (items.has(selected)) outline.setFromObject(items.get(selected).mesh);
  renderer.render(scene, cam);
  renderScreens(xr, playing);
});
function poses(onlyResting = false) {
  let steps = [];
  for (let { body: b, o, mesh } of items.values())
    if (
      b &&
      o.mass &&
      o.behavior === "none" &&
      (!onlyResting || (b.sleepState === 2 && b !== held?.body &&
      (mesh.position.distanceTo(new T.Vector3(...o.pos)) > 0.01 ||
        mesh.quaternion.angleTo(
          new T.Quaternion().setFromEuler(
            new T.Euler(...o.rot.map(T.MathUtils.degToRad)),
          ),
        ) > 0.01)))
    )
      steps.push({
        op: "update_object",
        id: o.id,
        pos: mesh.position.toArray(),
        rot: mesh.rotation.toArray().slice(0, 3).map(T.MathUtils.radToDeg),
      });
  return steps;
}
setInterval(() => {
  const steps = poses(true);
  if (steps.length) cmd("settle", { steps: steps.slice(0, 100), generation });
}, 1500);
