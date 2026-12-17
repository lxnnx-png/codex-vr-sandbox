import { chromium } from "playwright-core";
import { z } from "zod";
import { action } from "./world.mjs";
const W = 1280,
  H = 720;
const input = z.object({
  tv: z.enum([
    "open",
    "stop",
    "reload",
    "back",
    "navigate",
    "text",
    "key",
    "click",
    "move",
    "wheel",
    "toggle",
    "mute",
  ]),
  id: z.string().max(64),
  text: z.string().max(2048).nullish(),
  x: z.number().min(0).max(1).default(0),
  y: z.number().min(0).max(1).default(0),
});
const keys = new Set([
  "Enter",
  "Backspace",
  "ArrowLeft",
  "ArrowRight",
  "ArrowUp",
  "ArrowDown",
  "Tab",
  "Delete",
  "Control+a",
]);
function navigate(url) {
  if (!url) throw Error("Adresse fehlt");
  if (!url.startsWith("https://")) url = "https://" + url;
  return action.shape.url.parse(url);
}
export class Television {
  constructor() {
    this.clients = new Set();
    this.queue = Promise.resolve();
    this.info = "TV aus";
  }
  notify(tvInfo) {
    this.info = tvInfo;
    for (let c of this.clients)
      if (c.readyState === 1) c.send(JSON.stringify({ tvInfo }));
  }
  detach(c) {
    this.clients.delete(c);
    if (!this.clients.size) this.stop().catch(() => {});
  }
  async stop() {
    const b = this.browser;
    this.page = null;
    this.browser = null;
    this.id = null;
    this.last = null;
    this.notify("TV aus");
    if (b) await b.close().catch(() => {});
  }
  async open(id, url) {
    if (!this.browser) {
      this.notify("TV · Chrome startet …");
      const browser = await chromium.launch({
        channel: "chrome",
        headless: true,
        chromiumSandbox: true,
        ignoreDefaultArgs: ["--mute-audio"],
        args: [
          "--disable-background-timer-throttling",
          "--disable-backgrounding-occluded-windows",
        ],
      });
      this.browser = browser;
      if (!this.clients.size) {
        await this.stop();
        return;
      }
      const ctx = await browser.newContext({
        viewport: { width: W, height: H },
        locale: "de-DE",
        acceptDownloads: false,
        serviceWorkers: "block",
      });
      await ctx.route("**/*", (route) => {
        let u = new URL(route.request().url());
        if (
          u.protocol !== "https:" ||
          !u.hostname.includes(".") ||
          /^[\d.]+$|\.localhost$|\.local$/.test(u.hostname)
        )
          return route.abort();
        return route.continue();
      });
      const page = (this.page = await ctx.newPage());
      ctx.on("page", (p) => {
        if (p !== page) p.close().catch(() => {});
      });
      page.on("dialog", (d) => d.dismiss().catch(() => {}));
      page.on("framenavigated", (frame) => {
        if (frame === page.mainFrame() && this.page === page)
          this.notify("TV · " + new URL(page.url()).hostname);
      });
      page.on("crash", () => {
        if (this.page === page) this.stop().catch(() => {});
      });
      const cdp = await ctx.newCDPSession(page);
      let next = 0,
        pending = null,
        timer;
      const flush = () => {
        timer = null;
        if (!pending || page !== this.page) return;
        next = Date.now() + 40;
        this.last = Buffer.from(pending, "base64");
        pending = null;
        for (let c of this.clients)
          if (c.readyState === 1 && c.bufferedAmount < 200000)
            c.send(this.last);
      };
      cdp.on("Page.screencastFrame", ({ data, sessionId }) => {
        cdp.send("Page.screencastFrameAck", { sessionId }).catch(() => {});
        pending = data;
        if (!timer) timer = setTimeout(flush, Math.max(0, next - Date.now()));
      });
      await cdp.send("Page.startScreencast", {
        format: "jpeg",
        quality: 78,
        maxWidth: W,
        maxHeight: H,
        everyNthFrame: 1,
      });
    }
    this.id = id;
    this.notify("TV · lädt …");
    await this.page.goto(navigate(url), {
      waitUntil: "commit",
      timeout: 15000,
    });
  }
  handle(c, m, world) {
    const run = async () => {
      if (c.readyState !== 1) return;
      const { tv, id, text, x, y } = input.parse(m);
      if (tv === "stop") {
        if (this.clients.has(c)) await this.stop();
        return;
      }
      const obj = world.objects.find(
        (o) => o.id === id && o.kind === "browser",
      );
      if (!obj) throw Error("Browser fehlt");
      if (tv === "open") {
        this.clients.add(c);
        if (this.page && id === this.id && obj.url === this.configured) {
          if (this.last) c.send(this.last);
          return;
        }
        this.configured = obj.url;
        await this.open(id, obj.url || "https://www.youtube.com/");
        return;
      }
      if (!this.clients.has(c) || id !== this.id || !this.page)
        throw Error("TV über F3 öffnen");
      const page = this.page;
      if (tv === "navigate") await this.open(id, text);
      if (tv === "reload")
        await page.reload({ waitUntil: "commit", timeout: 10000 });
      if (tv === "back")
        await page.goBack({ waitUntil: "commit", timeout: 10000 });
      if (tv === "text" && text) {
        if (text === " ") await page.keyboard.press("Space");
        else await page.keyboard.insertText(text);
      }
      if (tv === "key" && keys.has(text)) await page.keyboard.press(text);
      if (tv === "click") await page.mouse.click(x * W, y * H);
      if (tv === "move" || tv === "wheel") await page.mouse.move(x * W, y * H);
      if (tv === "wheel")
        await page.mouse.wheel(
          0,
          Math.max(-900, Math.min(900, (Number(text) || 0) * 80)),
        );
      if (tv === "toggle" || tv === "mute") await this.media(tv);
    };
    this.queue = this.queue.then(run).catch((e) => {
      this.notify("TV · " + e.message.split("\n")[0].slice(0, 116));
    });
  }
  async media(op) {
    const p = this.page;
    if (!p) throw Error("TV nicht aktiv");
    return p.evaluate(async (op) => {
      const v = document.querySelector("video");
      if (!v) throw Error("Kein HTML-Video auf dieser Seite");
      if (op === "mute") v.muted = !v.muted;
      else if (op === "pause" || (op === "toggle" && !v.paused)) v.pause();
      else
        await Promise.race([
          v.play(),
          new Promise((_, no) =>
            setTimeout(
              () => no(Error("Wiedergabe blockiert. Im TV auf Play klicken.")),
              4000,
            ),
          ),
        ]);
      return { paused: v.paused, muted: v.muted };
    }, op);
  }
  async command(args) {
    try {
      return await this.inspectPage(args);
    } catch (e) {
      if (
        /Execution context was destroyed|because of a navigation|Target page.*closed/.test(
          e.message,
        )
      )
        return {
          active: !!this.page,
          playing: false,
          info: "TV lädt, Status erneut prüfen",
        };
      throw e;
    }
  }
  async inspectPage({ operation, query }) {
    let p = this.page;
    if (!p) return { active: false, info: this.info };
    const consent = () =>
      p.evaluate(
        () =>
          location.hostname === "consent.youtube.com" ||
          (location.hostname.endsWith("youtube.com") &&
            /Bevor Sie zu YouTube weitergehen|Before you continue to YouTube/i.test(
              document.body?.innerText || "",
            )),
      );
    if (await consent())
      return {
        active: true,
        id: this.id,
        info: this.info,
        title: await p.title(),
        requiresUser: "YouTube: Bitte mit F3 die Cookie-Auswahl treffen.",
        playing: false,
      };
    if (operation === "youtube_search") {
      if (!query?.trim() || query.length > 300)
        throw Error("Suchbegriff fehlt");
      await p.goto(
        "https://www.youtube.com/results?search_query=" +
          encodeURIComponent(query),
        { waitUntil: "domcontentloaded", timeout: 8000 },
      );
    }
    if (await consent())
      return {
        active: true,
        id: this.id,
        info: this.info,
        requiresUser: "Cookie-Auswahl über F3",
        playing: false,
      };
    if (["play", "pause", "mute"].includes(operation))
      return this.media(operation);
    return {
      active: true,
      id: this.id,
      info: this.info,
      title: await p.title(),
      ...(await p.evaluate(() => {
        const v = document.querySelector("video");
        return {
          playing: !!v && !v.paused && !v.ended && v.readyState >= 2,
          video: v
            ? {
                paused: v.paused,
                seconds: v.currentTime,
                muted: v.muted,
                ready: v.readyState,
              }
            : null,
          results:
            location.hostname === "www.youtube.com"
              ? [...document.querySelectorAll("a#video-title")]
                  .slice(0, 8)
                  .map((a) => ({
                    title: a.textContent.trim().slice(0, 160),
                    url: a.href,
                  }))
              : [],
        };
      })),
    };
  }
}
