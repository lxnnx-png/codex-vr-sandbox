import { z } from "zod";
const id = z.string().regex(/^[a-zA-Z0-9_-]{1,64}$/),
  num = z.number().min(-1000).max(1000),
  vec = z.array(num).length(3),
  size = z.array(num.positive()).length(3);
const item = z.strictObject({
  id,
  kind: z.enum([
    "box",
    "sphere",
    "cylinder",
    "wall",
    "light",
    "model",
    "poster",
    "video",
    "clock",
    "switch",
    "browser",
  ]),
  pos: vec,
  size,
  rot: vec,
  color: z.string().regex(/^#[0-9a-f]{6}$/i),
  mass: z.number().min(0).max(500),
  grab: z.boolean(),
  behavior: z.enum(["none", "float", "spin", "slide", "door"]),
  power: z.number().min(0).max(30),
  url: z
    .string()
    .max(2048)
    .refine((s) => {
      try {
        let u = new URL(s);
        return (
          u.protocol === "https:" &&
          !u.username &&
          !u.password &&
          u.hostname.includes(".") &&
          !/^[0-9.]+$|\.local$|\.localhost$/.test(u.hostname)
        );
      } catch {
        return false;
      }
    }, "Öffentliche HTTPS-Adresse angeben")
    .optional(),
  parent: id.optional(),
  emission: z.number().min(0).max(10).optional(),
  target: id.optional(),
  display: z.enum(["normal", "desktop", "browser"]).optional(),
  displayOff: z.boolean().optional(),
  lightOff: z.boolean().optional(),
  switchAction: z
    .enum([
      "none",
      "toggle_display",
      "toggle_light",
      "toggle_spin",
      "toggle_float",
      "toggle_slide",
      "media_play_pause",
      "media_next",
      "media_previous",
      "play_pause",
      "mute",
    ])
    .optional(),
  asset: z
    .string()
    .regex(/^[a-f0-9-]+\.(jpg|jpeg|png|webp|glb|mp4|webm)$/)
    .optional(),
  roughness: z.number().min(0).max(1),
});
const room = z.object({ id, pos: vec, size });
export const schema = z
  .strictObject({
    objects: z.array(item).max(500),
    rooms: z.array(room).max(50),
  })
  .refine(
    (w) => new Set(w.objects.map((o) => o.id)).size === w.objects.length,
    "Doppelte ID",
  )
  .refine(
    (w) =>
      w.objects.every(
        (o) =>
          !o.parent ||
          w.objects.some(
            (r) => r.id === o.parent && !r.parent && r.kind !== "light",
          ),
      ),
    "Baugruppe benötigt einen gültigen Hauptkörper ohne parent",
  );
export const action = z.strictObject({
  op: z.enum([
    "create_object",
    "create_light",
    "create_browser",
    "create_wall",
    "import_model",
    "create_video_player",
    "delete_object",
    "duplicate_object",
    "update_object",
    "bind_display",
    "bind_control",
    "set_material",
    "set_texture",
    "set_physics",
    "set_interaction",
    "attach_behavior",
    "create_room",
    "resize_room",
  ]),
  ...item.partial().shape,
});
export function apply(w, steps) {
  let result = [];
  for (let a of z.array(action).min(1).max(100).parse(steps)) {
    let { op, id = crypto.randomUUID(), ...v } = a,
      o = w.objects.find((x) => x.id === id);
    if (op === "bind_display") {
      if (!o || o.kind === "light" || !v.display)
        throw Error("Fläche und display erforderlich");
      o = w.objects.find((x) => x.parent === id && x.kind === "browser") || o;
      id = o.id;
      o.display = v.display;
      o.displayOff = false;
    } else if (op === "bind_control") {
      if (!o || !v.switchAction)
        throw Error("Bedienobjekt und switchAction erforderlich");
      o.switchAction = v.switchAction;
      if (v.switchAction === "none") delete o.target;
      else if (
        [
          "play_pause",
          "mute",
          "media_play_pause",
          "media_next",
          "media_previous",
        ].includes(v.switchAction)
      )
        delete o.target;
      else {
        let dest = w.objects.find((x) => x.id === v.target);
        if (v.switchAction === "toggle_display")
          dest =
            w.objects.find(
              (x) => x.parent === v.target && x.kind === "browser" && v.target,
            ) || dest;
        if (!dest) throw Error("Ziel fehlt");
        if (v.switchAction === "toggle_light" && dest.kind !== "light")
          throw Error("Das Ziel ist kein Licht");
        if (
          v.switchAction === "toggle_display" &&
          dest.kind !== "browser" &&
          !["desktop", "browser"].includes(dest.display)
        )
          throw Error("Zuerst bind_display anwenden");
        o.target = dest.id;
      }
    } else if (op.endsWith("_room")) {
      let r = w.rooms.find((x) => x.id === id);
      if (op === "create_room") {
        if (r || id.length > 50) throw Error("Raum-ID belegt oder zu lang");
        r = { id, pos: [0, 0, 0], size: [10, 4, 12] };
        w.rooms.push(r);
      }
      if (!r) throw Error("Raum fehlt");
      Object.assign(r, { size: v.size || r.size, pos: v.pos || r.pos });
      let [x, y, t] = r.pos,
        [b, h, d] = r.size;
      for (let [side, pos, size] of [
        ["floor", [x, y - 0.1, t], [b, 0.2, d]],
        ["ceiling", [x, y + h + 0.1, t], [b, 0.2, d]],
        ["left", [x - b / 2 - 0.1, y + h / 2, t], [0.2, h, d]],
        ["right", [x + b / 2 + 0.1, y + h / 2, t], [0.2, h, d]],
        ["front", [x, y + h / 2, t - d / 2 - 0.1], [b, h, 0.2]],
        ["back", [x, y + h / 2, t + d / 2 + 0.1], [b, h, 0.2]],
      ]) {
        let key = id + "_" + side,
          wall = w.objects.find((i) => i.id === key);
        if (op === "create_room")
          apply(w, [
            {
              op: "create_wall",
              id: key,
              pos,
              size,
              color: v.color || "#fafafa",
            },
          ]);
        else if (wall) Object.assign(wall, { pos, size });
      }
    } else if (op.startsWith("create") || op === "import_model") {
      let kind =
        {
          create_browser: "browser",
          create_light: "light",
          create_wall: "wall",
          import_model: "model",
          create_video_player: "video",
        }[op] ||
        v.kind ||
        "box";
      w.objects.push({
        id,
        pos: [0, 1, 0],
        rot: [0, 0, 0],
        size: [1, 1, 1],
        color: "#a7bced",
        mass: 0,
        grab: kind !== "wall" && kind !== "light",
        behavior: "none",
        power: 3,
        roughness: 0.65,
        ...v,
        kind,
      });
    } else {
      if (!o) throw Error("Unbekannte ID " + id);
      if (op === "delete_object")
        w.objects = w.objects.filter((x) => x !== o && x.parent !== o.id);
      else if (op === "duplicate_object") {
        id = crypto.randomUUID();
        for (const child of w.objects.filter((x) => x.parent === o.id))
          w.objects.push({ ...child, parent: id, id: crypto.randomUUID() });
        w.objects.push({
          ...o,
          id,
          pos: [o.pos[0] + 1, ...o.pos.slice(1)],
          ...v,
        });
      } else Object.assign(o, v);
    }
    result.push(id);
  }
  schema.parse(w);
  return result;
}
export function fresh() {
  let w = { rooms: [], objects: [] };
  apply(w, [{ op: "create_room", id: "studio" }]);
  return w;
}
