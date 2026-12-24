"use strict";
const $ = s => document.querySelector(s);
const NAMES = {scenery: "Scenery", anime: "Anime", cars: "Cars", space: "Space", games: "Games", "the rook": "The Rook", "my photos": "My photos"};
const SIDE = {left: "Left", right: "Right"};
let S, api, target = "left", view, draft, dirty = false, busy = false, polling = false;

function el(tag, props = {}, ...kids) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) k in e ? e[k] = v : e.setAttribute(k, v);
  e.append(...kids.filter(k => k != null));
  return e;
}
const icon = c => el("i", {textContent: String.fromCharCode(c), "aria-hidden": "true"});

let toastTimer;
function toast(t) {
  if (!t) return;
  $("#toast").textContent = t;
  $("#toast").classList.add("on");
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => $("#toast").classList.remove("on"), 4500);
}

/* thumbnails are made on demand, only for photos that scroll into view */
const urls = {};
async function load(img, type, name) {
  const k = type + "/" + name;
  urls[k] ??= api.thumb(type, name);
  img.dataset.want = k;
  const u = await urls[k];
  if (!u) { delete urls[k]; img.alt = "Cannot read this photo"; return; }
  if (img.dataset.want === k && img.getAttribute("src") !== u) img.src = u;   /* a slow older preview must not replace a newer one */
}
const seen = new IntersectionObserver(list => {
  for (const x of list) if (x.isIntersecting) { seen.unobserve(x.target); load(x.target, x.target.dataset.t, x.target.dataset.n); }
}, {root: null, rootMargin: "200px"});
function lazy(type, name) {
  const i = el("img", {alt: "", draggable: false, decoding: "async"});
  i.dataset.t = type; i.dataset.n = name;
  seen.observe(i);
  return i;
}

async function run(call) {
  if (busy) return;
  busy = true;
  $("#desk").classList.add("busy");
  try {
    const r = await call;
    if (r.state) S = r.state;
    toast(r.ok ? r.note : r.error);
    return r.ok;
  } catch { toast("Something went wrong. Close Photo Picker and open it again."); }
  finally { busy = false; $("#desk").classList.remove("busy"); draw(); }
}
/* the wallpapers change in the background. Shows on which screens that is still going on */
let watching = false;
async function watch() {
  if (watching) return;
  watching = true;
  try {
    while (S.working.length) {
      await new Promise(r => setTimeout(r, 350));
      S.working = await api.working();
      drawWork();
    }
  } finally { watching = false; }
  if (!busy) act(() => api.state());
}
function drawWork() {
  for (const s of Object.keys(SIDE)) {
    const m = $("#" + s + " .monitor"), on = S.working.includes(s), old = m.querySelector(".work");
    if (on && !old) m.append(el("div", {className: "work", textContent: "Changing the wallpaper"})); else if (!on) old?.remove();
  }
}
/* tiles are made once and kept, so the pictures do not load again with every click */
const tiles = {};
function tile(key, make, type, name) {
  const t = tiles[key] ??= make();
  t.querySelector(".where")?.remove();
  const w = where(type, name);
  if (w) t.append(w);
  return t;
}
function fill(host, list) {
  if (list.length !== host.children.length || list.some((x, i) => host.children[i] !== x)) host.replaceChildren(...list);
}
const act = f => { if (!busy) return run(f()); };

function seg(host, items, value, pick) {
  host.replaceChildren(...items.map(([v, t]) => el("button", {textContent: t, role: "radio", "aria-checked": String(v === value), onclick: () => pick(v)})));
}
const where = (type, name) => {
  const on = Object.keys(SIDE).filter(s => S.screens[s].type === type && (name == null || S.screens[s].photo === name));
  return on.length ? el("div", {className: "where"}, ...on.map(s => el("span", {textContent: SIDE[s]}))) : null;
};

function drawDesk() {
  const desk = $("#desk");
  if (!desk.children.length) for (const s of Object.keys(SIDE)) {
    desk.append(el("div", {className: "screen", id: s},
      el("button", {className: "monitor", onclick: () => { target = s; view = S.screens[s].type; draw(); }}, el("img", {alt: "", draggable: false})),
      el("div", {className: "under"}, el("p", {}, el("b", {textContent: SIDE[s] + " screen"}), el("span")),
        el("button", {className: "next", onclick: () => act(() => api.next(s))}, icon(0xE893), "Next"),
        el("button", {className: "keep", onclick: () => act(() => api.keep(s, !S.screens[s].keep))}),
        el("button", {className: "gone", title: "Take this photo out of the rotation", onclick: () => act(() => api.remove(S.screens[s].type, S.screens[s].photo))}, icon(0xE74D), "Remove"))));
  }
  for (const s of Object.keys(SIDE)) {
    const d = S.screens[s], h = $("#" + s), m = h.querySelector(".monitor"), img = m.querySelector("img");
    m.classList.toggle("chosen", target === s || target === "both");
    m.setAttribute("aria-label", "Choose photos for the " + s + " screen");
    img.style.visibility = d.has ? "" : "hidden";
    if (d.has) load(img, d.type, d.photo).then(() => { if (s === "left" && img.src) { $("#backdrop").src = img.src; $("#backdrop").classList.add("on"); } });
    m.querySelectorAll(".off").forEach(x => x.remove());
    if (!d.connected) m.append(el("div", {className: "off", textContent: "Not connected"}));
    const n = S.types.find(t => t.id === d.type).photos.length;
    h.querySelector("p span").textContent = s === "left" && dirty ? "Box preview, not applied yet"
      : d.index ? `${NAMES[d.type]}, photo ${d.index} of ${n}` : `${NAMES[d.type]}, no photo chosen`;
    h.querySelector(".next").disabled = !d.connected || d.keep || n < 2;
    const k = h.querySelector(".keep");
    k.replaceChildren(icon(d.keep ? 0xE842 : 0xE718), d.keep ? "Kept" : "Keep");
    k.classList.toggle("pressed", d.keep);
    k.setAttribute("aria-pressed", String(d.keep));
    k.title = d.keep ? "Let this screen change again" : "Stay on this photo";
    k.disabled = !d.index;
    h.querySelector(".gone").disabled = !d.index;
  }
}

function drawPreview() {
  const m = $("#left .monitor");
  m.querySelectorAll(".box, .shade").forEach(b => b.remove());
  if (!draft.on) return;
  const shade = el("div", {className: "shade"});
  shade.style.opacity = S.autoShade;
  m.append(shade);
  /* left, top, right, bottom on the 1920 x 1080 wallpaper, same as core.py. The last one sits behind the PC stats */
  [[62, 415, 622, 1012], [670, 415, 1230, 1012], [1278, 415, 1838, 1012], [62, 307, 1838, 391]].forEach(([x, y, r, z], i) => {
    const b = el("div", {className: "box", textContent: draft.labels[i] ?? ""});
    Object.assign(b.style, {left: x / 19.2 + "%", top: y / 10.8 + "%", width: (r - x) / 19.2 + "%", height: (z - y) / 10.8 + "%"});
    b.style.setProperty("--b", draft.blur);
    b.style.setProperty("--t", Math.min(.85, S.autoTint * draft.tint / 50));
    m.append(b);
  });
}

function drawBoxes() {
  if (!dirty) draft = structuredClone(S.boxes);
  $("#boxOn").checked = draft.on;
  document.querySelectorAll(".name").forEach((n, i) => { if (n.value !== draft.labels[i]) n.value = draft.labels[i]; n.disabled = !draft.on; });
  for (const k of ["blur", "tint"]) { $("#" + k).value = draft[k]; $("#" + k).disabled = !draft.on; $("#" + k + "Out").textContent = draft[k]; }
  $("#boxBody").classList.toggle("off", !draft.on);
  $("#boxApply").disabled = !dirty;
  $("#boxReset").disabled = JSON.stringify(draft) === JSON.stringify(S.defaults);
  drawPreview();
}
function edit(f) {
  f(draft);
  dirty = JSON.stringify(draft) !== JSON.stringify(S.boxes);
  drawBoxes(); drawDesk();
}

function drawLibrary() {
  seg($("#target"), [["left", "Left"], ["right", "Right"], ["both", "Both"]], target, v => { target = v; if (v !== "both") view = S.screens[v].type; draw(); });
  fill($("#types"), S.types.map(t => {
    const b = tile("type " + t.id + " " + (t.photos[0] ?? ""), () => el("button", {className: "type"}, t.photos.length ? lazy(t.id, t.photos[0]) : null, el("strong", {textContent: NAMES[t.id]})), t.id);
    b.setAttribute("aria-pressed", String(t.id === view));
    b.onclick = () => { view = t.id; t.photos.length ? act(() => api.set_type(target, t.id)) : draw(); };
    return b;
  }));

  const t = S.types.find(x => x.id === view), mine = view === "my photos";
  $("#listTitle").textContent = `${NAMES[view]}, ${t.photos.length} photo${t.photos.length === 1 ? "" : "s"}`;
  if (!polling) $("#listActions").replaceChildren(...(mine
    ? [el("button", {onclick: () => act(() => api.add(false))}, icon(0xE710), "Add photos"), el("button", {onclick: () => act(() => api.add(true))}, icon(0xE8B7), "Add a folder")]
    : [el("button", {onclick: more}, icon(0xE896), "Get 6 more photos")]));
  fill($("#photos"), t.photos.length ? t.photos.map(n => {
    const type = view, p = tile(type + "/" + n, () => el("div", {className: "photo"},
      el("button", {className: "pick", "aria-label": "Show " + n, onclick: () => act(() => api.show(target, type, n))}, lazy(type, n)),
      el("button", {className: "drop", title: "Take out of the rotation", "aria-label": "Remove " + n, onclick: () => act(() => api.remove(type, n))}, icon(0xE74D))), type, n);
    p.firstChild.title = target === "both" ? "Show on the left screen" : `Show on the ${target} screen`;
    return p;
  }) : [el("div", {className: "empty"}, el("b", {textContent: "No photos here yet"}), mine ? "Add photos or a whole folder. Photo Picker makes copies, so your originals stay where they are." : "Get some more photos to use this type.")]);
  const r = $("#removed");
  r.hidden = !t.removed.length;
  r.querySelector("summary").textContent = `Removed (${t.removed.length})`;
  r.querySelector(".photos").replaceChildren(...t.removed.map(n => el("div", {className: "photo"}, lazy(view, n),
    el("button", {className: "drop", textContent: "Put back", onclick: () => act(() => api.restore(view, n))}))));
}

function draw() {
  if (!S) return;
  view ??= S.screens.left.type;
  seg($("#interval"), [[5, "5 min"], [15, "15 min"], [30, "30 min"], [60, "1 hour"], [1440, "Day"], [0, "Never"]], S.interval, v => act(() => api.set_interval(v)));
  drawDesk(); drawBoxes(); drawLibrary(); drawWork();
  if (S.working.length) watch();
}

async function more() {
  const type = view, r = await api.more(type);
  if (!r.ok) return toast(r.error);
  polling = true;
  const text = el("span", {textContent: "Looking for photos"});
  $("#listActions").replaceChildren(text, el("button", {textContent: "Stop", onclick: e => { e.target.disabled = true; text.textContent = "Stopping"; api.stop(); }}));
  let j;
  while (!(j = await api.job()).done) {
    if (j.found) text.textContent = `Found ${j.found} of 6`;
    await new Promise(r => setTimeout(r, 700));
  }
  polling = false;
  await act(() => api.state());
  toast(j.error || (j.found ? `Added ${j.found} photo${j.found === 1 ? "" : "s"} to ${NAMES[type]}. Remove any you do not like.` : "Stopped."));
}

$("#nextBoth").onclick = () => act(() => api.next("both"));
$("#boxOn").onchange = e => edit(d => d.on = e.target.checked);
document.querySelectorAll(".name").forEach((n, i) => n.oninput = () => edit(d => d.labels[i] = n.value));
$("#blur").oninput = e => edit(d => d.blur = +e.target.value);
$("#tint").oninput = e => edit(d => d.tint = +e.target.value);
$("#boxReset").onclick = () => edit(d => Object.assign(d, structuredClone(S.defaults)));
$("#boxApply").onclick = () => act(async () => { const r = await api.set_boxes(draft); if (r.ok) dirty = false; return r; });

function start() {
  if (api) return;
  api = window.pywebview.api;
  act(() => api.state());
  /* the scheduled change can happen while the window is open */
  setInterval(async () => { if (!document.hidden && !busy && S && await api.stamp() !== S.stamp) act(() => api.state()); }, 2000);
}
window.pywebview?.api?.state ? start() : window.addEventListener("pywebviewready", start);
