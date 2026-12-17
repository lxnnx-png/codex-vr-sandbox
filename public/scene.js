import * as T from "three";
import {
  CSS3DRenderer,
  CSS3DObject,
} from "three/addons/renderers/CSS3DRenderer.js";
import * as C from "/cannon.js";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
export const scene = new T.Scene(),
  rig = new T.Group(),
  cam = new T.PerspectiveCamera(69, 1, 0.04, 300),
  renderer = new T.WebGLRenderer({
    antialias: true,
    preserveDrawingBuffer: true,
  }),
  physics = new C.World({ gravity: new C.Vec3(0, -9.81, 0), allowSleep: true }),
  items = new Map();
renderer.xr.enabled = true;
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = T.PCFShadowMap;
document.body.append(renderer.domElement);
const css = new CSS3DRenderer(),
  portals = new T.Scene();
css.domElement.style.cssText +=
  ";position:fixed;inset:0;pointer-events:none;overflow:hidden";
document.body.append(css.domElement);
export function renderScreens(xr, playing) {
  css.domElement.hidden = xr;
  if (xr) return;
  for (let i of items.values())
    if (i.screen) {
      let s = i.screen;
      s.position.copy(i.mesh.position);
      s.quaternion.copy(i.mesh.quaternion);
      s.translateZ(i.o.size[2] / 2 + 0.003);
      s.element.style.pointerEvents = playing ? "none" : "auto";
      s.visible =
        cam
          .getWorldPosition(new T.Vector3())
          .sub(s.position)
          .dot(new T.Vector3(0, 0, 1).applyQuaternion(s.quaternion)) > 0;
    }
  css.render(portals, cam);
}
scene.background = new T.Color(0xe4ecfc);
scene.add(rig);
rig.add(cam);
cam.rotation.order = "YXZ";
rig.position.set(1, 0, 3.8);
rig.rotation.y = 0.27;
cam.rotation.x = -0.075;
cam.position.y = 1.65;
const sun = new T.DirectionalLight(0xfff6ea, 1.26);
sun.position.set(-4, 7, 3);
sun.castShadow = true;
sun.shadow.mapSize.set(2048, 2048);
Object.assign(sun.shadow.camera, {
  left: -10,
  right: 10,
  bottom: -10,
  top: 10,
});
sun.shadow.normalBias = 0.018;
sun.shadow.radius = 4;
scene.add(sun, new T.HemisphereLight(0xf7f9ff, 0xd7dcef, 1.7));
export function resize(scale = 1) {
  renderer.setPixelRatio(Math.min(devicePixelRatio, 1.5) * scale);
  renderer.setSize(innerWidth, innerHeight);
  css.setSize(innerWidth, innerHeight);
  cam.aspect = innerWidth / innerHeight;
  cam.updateProjectionMatrix();
  renderer.shadowMap.enabled = scale > 0.8;
}
resize();
function canvasMap(draw) {
  let c = document.createElement("canvas");
  c.width = c.height = 512;
  draw(c.getContext("2d"));
  let tex = new T.CanvasTexture(c);
  tex.colorSpace = T.SRGBColorSpace;
  return tex;
}
function grain(g) {
  let image = g.getImageData(0, 0, 512, 512);
  let seed = 37;
  for (let n = 0; n < image.data.length; n += 4) {
    seed = (Math.imul(seed, 1664525) + 1013904223) | 0;
    const noise = (seed / 2147483648) * 6;
    for (let k = 0; k < 3; k++) image.data[n + k] += noise;
  }
  g.putImageData(image, 0, 0);
}
const shade = canvasMap((g) => {
  g.fillStyle = "#f3f4f6";
  g.fillRect(0, 0, 512, 512);
  grain(g);
  for (let i = 0; i < 4; i++) {
    let l = g.createLinearGradient(0, 0, 0, 54);
    l.addColorStop(0, "#55638940");
    l.addColorStop(0.21, "#64719917");
    l.addColorStop(1, "#65749900");
    g.fillStyle = l;
    g.fillRect(0, 0, 512, 54);
    g.translate(512, 0);
    g.rotate(Math.PI / 2);
  }
});
const grid = canvasMap((g) => {
  g.fillStyle = "#dadde1";
  g.fillRect(0, 0, 512, 512);
  g.strokeStyle = "#a1a5ae";
  g.lineWidth = 2;
  g.strokeRect(0, 0, 512, 512);
  grain(g);
});
grid.wrapS = grid.wrapT = T.RepeatWrapping;
const listener = new T.AudioListener();
cam.add(listener);
function remove(i) {
  if (i.screen) portals.remove(i.screen);
  scene.remove(i.mesh);
  if (i.body) physics.removeBody(i.body);
  i.video?.pause();
  i.audio?.disconnect();
  i.mesh.traverse((m) => {
    m.geometry?.dispose();
    if (m.material) {
      if (m.material.map !== shade) m.material.map?.dispose();
      m.material.dispose?.();
    }
  });
}
function keyOf(o, w) {
  return JSON.stringify([o, ...w.objects.filter((c) => c.parent === o.id)]);
}
function placeParts() {
  for (let part of items.values()) {
    if (!part.o.parent) continue;
    let root = items.get(part.o.parent).mesh;
    part.mesh.position
      .fromArray(part.o.pos)
      .applyQuaternion(root.quaternion)
      .add(root.position);
    part.mesh.quaternion.copy(root.quaternion).multiply(part.local);
  }
}
export function sync(world, rebuild = false) {
  for (let [id, i] of items)
    if (rebuild || !world.objects.some((o) => o.id === id && keyOf(o, world) === i.key)) {
      remove(i);
      items.delete(id);
    }
  for (let o of world.objects) {
    if (items.has(o.id)) continue;
    let [x, y, z] = o.size,
      ball = o.kind === "sphere",
      wall = o.kind === "wall",
      floor = o.id.endsWith("_floor"),
      mat = new T.MeshStandardMaterial({
        color: o.color,
        roughness: wall ? Math.max(0.87, o.roughness) : o.roughness,
        map: wall ? shade : null,
      });
    if (floor) {
      mat.map = grid.clone();
      mat.map.repeat.set(x, z);
      mat.map.needsUpdate = true;
    }
    let geo = ball
      ? new T.SphereGeometry(0.5, 40, 28)
      : o.kind === "cylinder"
        ? new T.CylinderGeometry(0.5, 0.5, 1, 40)
        : new T.BoxGeometry();
    let mesh = new T.Mesh(geo, mat),
      i = { mesh, o, key: keyOf(o, world) };
    mesh.scale.set(x, y, z);
    mesh.position.fromArray(o.pos);
    mesh.rotation.set(...o.rot.map(T.MathUtils.degToRad));
    mesh.castShadow = !wall;
    mesh.receiveShadow = true;
    mesh.userData.id = o.id;
    scene.add(mesh);
    items.set(o.id, i);
    if (o.kind === "light") {
      mat.visible = false;
      mesh.castShadow = false;
      mesh.raycast = () => {};
      mesh.add(new T.PointLight(o.color, o.power, 16));
    }
    if (o.kind === "browser" && o.url) {
      let frame = document.createElement("iframe");
      frame.setAttribute("sandbox", "allow-scripts allow-forms");
      frame.referrerPolicy = "no-referrer";
      frame.style.cssText =
        "width:1200px;height:" +
        Math.round((1200 * y) / x) +
        "px;border:0;background:white;pointer-events:auto";
      frame.src = o.url;
      let screen = (i.screen = new CSS3DObject(frame));
      screen.scale.setScalar(x / 1200);
      portals.add(screen);
    }
    if (o.kind === "clock") {
      mat.map = canvasMap(() => {});
      i.tick = () => {
        let g = mat.map.image.getContext("2d");
        g.fillStyle = "#141928";
        g.fillRect(0, 0, 512, 512);
        g.fillStyle = "white";
        g.font = "86px monospace";
        g.fillText(new Date().toLocaleTimeString("de-DE"), 45, 290);
        mat.map.needsUpdate = true;
      };
      i.tick();
    }
    if (o.asset) {
      let url = "/assets/" + o.asset;
      if (o.asset.endsWith(".glb")) {
        let loader = new GLTFLoader(
          new T.LoadingManager().setURLModifier((u) =>
            u === url || u.startsWith("blob:") || u.startsWith("data:")
              ? u
              : "",
          ),
        );
        loader.load(
          url,
          (g) => {
            let b = new T.Box3().setFromObject(g.scene),
              s = b.getSize(new T.Vector3()),
              group = new T.Group();
            g.scene.position.sub(b.getCenter(new T.Vector3()));
            group.add(g.scene);
            group.scale.setScalar(1 / Math.max(...s.toArray()));
            mesh.add(group);
            mat.colorWrite = false;
            mat.depthWrite = false;
          },
          undefined,
          console.warn,
        );
      } else if (/mp4|webm/.test(o.asset)) {
        let v = (i.video = document.createElement("video"));
        v.src = url;
        v.loop = true;
        v.controls = true;
        v.playsInline = true;
        mat.map = new T.VideoTexture(v);
        let a = (i.audio = new T.PositionalAudio(listener));
        a.setMediaElementSource(v);
        a.setRefDistance(2);
        mesh.add(a);
        v.onplay = () => listener.context.resume();
      } else mat.map = new T.TextureLoader().load(url);
      if (mat.map) mat.map.colorSpace = T.SRGBColorSpace;
    }
    i.local = mesh.quaternion.clone();
    if (o.emission) {
      mat.emissive.set(o.color);
      mat.emissiveIntensity = o.emission;
    }
    if (o.kind !== "light" && !o.parent) {
      let body = (i.body = new C.Body({
        material: physics.defaultMaterial,
        mass: o.behavior === "none" ? o.mass : 0,
        shape: ball
          ? new C.Sphere(x / 2)
          : new C.Box(new C.Vec3(x / 2, y / 2, z / 2)),
      }));
      body.position.copy(mesh.position);
      body.quaternion.copy(mesh.quaternion);
      for (let c of world.objects.filter(
        (c) => c.parent === o.id && c.kind !== "light",
      )) {
        let half = c.size.map((n) => n / 2);
        let q = new T.Quaternion().setFromEuler(
          new T.Euler(...c.rot.map(T.MathUtils.degToRad)),
        );
        body.addShape(
          new C.Box(new C.Vec3(...half)),
          new C.Vec3(...c.pos),
          new C.Quaternion(...q.toArray()),
        );
      }
      physics.addBody(body);
    }
  }
}
export const player = new C.Body({
  collisionFilterGroup: 2,
  material: new C.Material({ friction: 0, restitution: 0 }),
  mass: 72,
  fixedRotation: true,
  shape: new C.Box(new C.Vec3(0.25, 0.82, 0.25)),
  allowSleep: false,
});
player.position.set(1, 0.83, 3.8);
physics.addBody(player);
physics.addContactMaterial(
  new C.ContactMaterial(player.material, physics.defaultMaterial, {
    friction: 0,
    restitution: 0,
  }),
);
export function step(dt, time, held) {
  physics.step(1 / 120, dt, 8);
  rig.position.copy(player.position);
  rig.position.y -= 0.82;
  if (player.position.y < -10) {
    player.position.set(0, 1, 0);
    player.velocity.setZero();
  }
  for (let i of items.values()) {
    let { mesh: m, body: b, o } = i;
    if (!b) continue;
    if (i === held || o.behavior === "none") {
      m.position.copy(b.position);
      m.quaternion.copy(b.quaternion);
      continue;
    }
    if (o.behavior === "float")
      m.position.y = o.pos[1] + Math.sin(time * 2) * 0.24;
    if (o.behavior === "slide") m.position.x = o.pos[0] + Math.sin(time) * 1.6;
    if (o.behavior === "spin") m.rotation.y = time;
    if (o.behavior === "door") {
      let a = T.MathUtils.degToRad(o.rot[1]);
      m.rotation.y = T.MathUtils.lerp(
        m.rotation.y,
        a + (i.open ? 1.57 : 0),
        dt * 6,
      );
      m.position.x =
        o.pos[0] + ((Math.cos(m.rotation.y) - Math.cos(a)) * o.size[0]) / 2;
      m.position.z =
        o.pos[2] - ((Math.sin(m.rotation.y) - Math.sin(a)) * o.size[0]) / 2;
    }
    b.position.copy(m.position);
    b.quaternion.copy(m.quaternion);
    b.aabbNeedsUpdate = true;
  }
  placeParts();
}
setInterval(() => items.forEach((i) => i.tick?.()), 1000);
