"""Photo Picker logic: settings, photo lists, rotation, the frosted boxes and setting wallpapers. No UI in here."""
import contextlib, copy, hashlib, json, os, shutil, subprocess, sys, time

APP = os.path.dirname(os.path.abspath(__file__))
ROOT = os.environ.get("PHOTOPICKER_ROOT") or os.path.dirname(APP)   # tests point this at a temp copy
TEST = "PHOTOPICKER_ROOT" in os.environ
TASK = "Desktop Photo Rotation"
TYPES = ["scenery", "anime", "cars", "space", "games", "the rook", "my photos"]
SCREENS = ("left", "right")
INTERVALS = [0, 5, 15, 30, 60, 1440]
EXTS = (".jpg", ".jpeg", ".png", ".webp")
W, H = 1920, 1080
DEFAULT_BOXES = {"on": True, "labels": ["Work", "Games", "Other"], "blur": 9, "tint": 50}


def p(*a):
    return os.path.join(ROOT, *a)


# ---------- settings ----------
def defaults():
    return {"version": 1, "interval": 30, "boxes": copy.deepcopy(DEFAULT_BOXES), "removed": {},
            "screens": {s: {"type": "scenery", "photo": "", "keep": False} for s in SCREENS}}


def clean_boxes(b):
    d = copy.deepcopy(DEFAULT_BOXES)
    if isinstance(b, dict):
        d["on"] = bool(b.get("on", True))
        if isinstance(b.get("labels"), list):
            for i, t in enumerate(b["labels"][:3]):
                if isinstance(t, str):
                    d["labels"][i] = " ".join(t.split())[:20]
        for k, top in (("blur", 30), ("tint", 100)):
            if isinstance(b.get(k), (int, float)) and not isinstance(b.get(k), bool) and b[k] == b[k]:
                d[k] = int(max(0, min(top, b[k])))
    return d


def clean(raw):
    """Keeps every valid value and replaces the rest with defaults, so a hand edited file can never break rotation."""
    if not isinstance(raw, dict):
        raise ValueError("settings must be an object")
    c = defaults()
    if raw.get("interval") in INTERVALS and not isinstance(raw.get("interval"), bool):
        c["interval"] = raw["interval"]
    c["boxes"] = clean_boxes(raw.get("boxes"))
    if isinstance(raw.get("removed"), dict):
        c["removed"] = {t: sorted({n for n in v if isinstance(n, str)}) for t, v in raw["removed"].items() if t in TYPES and isinstance(v, list)}
    for s in SCREENS:
        r = (raw.get("screens") or {}).get(s) if isinstance(raw.get("screens"), dict) else None
        if isinstance(r, dict):
            if r.get("type") in TYPES:
                c["screens"][s]["type"] = r["type"]
            if isinstance(r.get("photo"), str) and os.path.basename(r["photo"]) == r["photo"]:
                c["screens"][s]["photo"] = r["photo"]
            c["screens"][s]["keep"] = r.get("keep") is True
    return c


def migrate():
    """First run: carry over the old category.txt and state.txt."""
    c = defaults()
    try:
        with open(p("category.txt"), encoding="utf-8-sig") as f:
            t = f.readline().strip().lower()
        if t in TYPES:
            for s in SCREENS:
                c["screens"][s]["type"] = t
    except OSError:
        pass
    ph = photos(c, c["screens"]["left"]["type"])
    try:
        with open(p("state.txt"), encoding="utf-8-sig") as f:
            i = int(f.readline().strip())
    except (OSError, ValueError):
        i = 0
    if ph:
        c["screens"]["left"]["photo"] = ph[i % len(ph)]
        c["screens"]["right"]["photo"] = ph[(i + len(ph) // 2) % len(ph)]
    return c


def load():
    for name in ("config.json", "config.json.bak"):
        try:
            with open(p(name), encoding="utf-8-sig") as f:
                return clean(json.load(f))
        except (OSError, ValueError):
            continue
    return migrate()


def _write(path, text):
    tmp = "%s.%d.tmp" % (path, os.getpid())
    with open(tmp, "w", encoding="utf-8") as f:
        f.write(text)
        f.flush()
        os.fsync(f.fileno())
    for n in range(20):                                   # another program may be reading the file for a moment
        try:
            return os.replace(tmp, path)
        except PermissionError:
            if n == 19:
                os.unlink(tmp)
                raise
            time.sleep(.05)


def save(c):
    text = json.dumps(clean(c), indent=2, ensure_ascii=False)
    _write(p("config.json"), text)
    _write(p("config.json.bak"), text)


_depth = __import__("threading").local()


@contextlib.contextmanager
def locked(timeout=120, name="config.lock"):
    """One change at a time, across the app and the scheduled rotation. config.lock is for the settings and only ever held for a moment,
    screens.lock is for changing the wallpapers, which can take long."""
    held = _depth.__dict__.setdefault("held", set())
    if name in held:
        yield
        return
    import msvcrt
    f = open(p(name), "a+b")
    end = time.monotonic() + timeout
    try:
        while True:
            try:
                f.seek(0)
                msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
                break
            except OSError:
                if time.monotonic() > end:
                    raise TimeoutError("Photo Picker is busy. Try again in a moment.")
                time.sleep(.05)
        held.add(name)
        try:
            yield
        finally:
            held.discard(name)
            f.seek(0)
            msvcrt.locking(f.fileno(), msvcrt.LK_UNLCK, 1)
    finally:
        f.close()


# ---------- photos ----------
def all_photos(t):
    try:
        names = sorted((f for f in os.listdir(p("photos", t)) if f.lower().endswith(EXTS + (".mp4",))), key=str.lower)
    except OSError:
        return []
    seen, out = set(), []
    for n in names:                                       # ready files are named after the stem, so stems must be unique
        k = os.path.splitext(n)[0].lower()
        if k not in seen:
            seen.add(k)
            out.append(n)
    return out


def photos(c, t):
    gone = set(c["removed"].get(t, []))
    return [n for n in all_photos(t) if n not in gone]


def next_name(names, current, avoid=None):
    """The photo after `current`, skipping `avoid` whenever another one exists."""
    if not names:
        return None
    if current in names:
        i = names.index(current)
    else:                                                 # the old one is gone: continue from where it was
        i = sum(n.lower() < current.lower() for n in names) - 1
    order = [names[(i + k) % len(names)] for k in range(1, len(names) + 1)]
    return next((n for n in order if n != avoid), order[0])


def advance(c, which=SCREENS):
    """Moves the given screens on (kept ones stay). Returns the screens that have a photo to show."""
    move = []
    for s in which:
        sc = c["screens"][s]
        have = photos(c, sc["type"])
        if sc["keep"] and sc["photo"] in have:
            continue
        sc["keep"] = False
        if have:
            move.append(s)
    done = []
    for s in move:
        sc, o = c["screens"][s], c["screens"]["right" if s == "left" else "left"]
        other_still = ("right" if s == "left" else "left") not in move or ("right" if s == "left" else "left") in done
        avoid = o["photo"] if o["type"] == sc["type"] and other_still else None
        sc["photo"] = next_name(photos(c, sc["type"]), sc["photo"], avoid)
        done.append(s)
    return done


# ---------- pictures ----------
BOX_X, BW, Y0, Y1, R, S = (62, 670, 1278), 560, 415, 1012, 26, 2      # must match the desktop icon grid, do not change
BAR = (62, 307, 1838, 391)                                            # PC stats panel, Rainmeter writes on top of it
SHADE, SHADE_AT, SHADE_BLUR = (560, 20, 1360, 290), (660, 40, 1260, 290), 70   # soft dark patch behind the big clock


def fitted(path):
    from PIL import Image, ImageFilter, ImageOps
    Image.MAX_IMAGE_PIXELS = 120_000_000
    if path.lower().endswith(".mp4"):
        import clips
        path = clips.poster(path, os.path.basename(os.path.dirname(path)), os.path.basename(path))
    with Image.open(path) as im:
        if im.format == "JPEG":
            im.draft("RGB", (W * 2, H * 2))               # decode huge photos at a smaller size, saves memory
        im = ImageOps.exif_transpose(im).convert("RGB")
    if im.width < im.height:                              # upright photo: show all of it over a soft copy of itself
        back = ImageOps.fit(im, (W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(40)).point(lambda v: int(v * .7))
        im = ImageOps.contain(im, (W, H), Image.LANCZOS)
        back.paste(im, ((W - im.width) // 2, (H - im.height) // 2))
        return back
    return ImageOps.fit(im, (W, H), Image.LANCZOS)


def auto_tint(im):
    """Brighter photos get slightly more tint so white icon names stay readable."""
    from PIL import Image
    lum = im.crop((BAR[0], BAR[1], BAR[2], Y1)).convert("L").resize((1, 1), Image.BOX).getpixel((0, 0))
    return min(.38, .10 + max(0, lum - 110) / 110 * .28)


def auto_shade(im):
    """How dark the patch behind the clock is: 0.20 on dark photos up to 0.45 on bright ones."""
    from PIL import Image
    lum = im.crop(SHADE_AT).convert("L").resize((1, 1), Image.BOX).getpixel((0, 0))
    return min(.45, .20 + max(0, lum - 110) / 110 * .25)


def boxed(im, b, tint=None, shade=None):
    from PIL import Image, ImageDraw, ImageFilter, ImageFont

    def mask(box, w=0):
        m = Image.new("L", (W * S, H * S), 0)
        d = ImageDraw.Draw(m)
        c = [v * S for v in box]
        if w:
            d.rounded_rectangle(c, R * S, outline=255, width=w * S)
        else:
            d.rounded_rectangle(c, R * S, fill=255)
        return m.resize((W, H), Image.LANCZOS)
    im = im.copy()
    blur = im.filter(ImageFilter.GaussianBlur(b["blur"])) if b["blur"] else im.copy()
    glass = Image.blend(blur, Image.new("RGB", (W, H), (18, 24, 40)), min(.85, auto_tint(blur) * b["tint"] / 50) if tint is None else tint)
    sh = Image.new("L", (W, H), 0)
    ImageDraw.Draw(sh).ellipse(SHADE, fill=int(255 * (auto_shade(im) if shade is None else shade)))
    im.paste((0, 0, 0), (0, 0), sh.filter(ImageFilter.GaussianBlur(SHADE_BLUR)))
    panels = [((x, Y0, x + BW, Y1), t) for x, t in zip(BOX_X, b["labels"])] + [(BAR, "")]
    for box, t in panels:
        x = box[0]
        im.paste((0, 0, 0), (0, 0), mask((x, box[1] + 8, box[2], box[3] + 8)).filter(ImageFilter.GaussianBlur(18)).point(lambda v: int(v * .22)))
        im.paste(glass, (0, 0), mask(box))
        im.paste((255, 255, 255), (0, 0), mask(box, 1).point(lambda v: int(v * .45)))
        if not t:
            continue
        size = 32
        font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", size)
        while font.getlength(t) > BW - 60 and size > 14:
            size -= 2
            font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", size)
        ts = Image.new("L", (W, H), 0)
        ImageDraw.Draw(ts).text((x + BW // 2, Y0 + 47), t, font=font, fill=170, anchor="mm")
        im.paste((0, 0, 0), (0, 0), ts.filter(ImageFilter.GaussianBlur(4)))
        ImageDraw.Draw(im).text((x + BW // 2, Y0 + 46), t, font=font, fill=(255, 255, 255), anchor="mm")
    return im


def _save_jpg(im, path, q=96):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = "%s.%d.tmp" % (path, os.getpid())
    im.save(tmp, "JPEG", quality=q, subsampling=0 if q > 90 else 2)
    os.replace(tmp, path)


def fresh(path, src):
    try:
        return os.path.getsize(path) > 0 and os.path.getmtime(path) >= os.path.getmtime(src)
    except OSError:
        return False


def box_id(b):
    """Changes with every setting and with the box geometry, so a picture drawn any other way is never reused."""
    return hashlib.sha1(json.dumps([BOX_X, BW, Y0, Y1, R, BAR, SHADE, SHADE_AT, SHADE_BLUR, b["labels"], b["blur"], b["tint"]]).encode()).hexdigest()[:8]


def ready(c, screen, t, name):
    """Path of the finished wallpaper, building it only when needed."""
    src, stem = p("photos", t, name), os.path.splitext(name)[0]
    plain = p("ready", t, "right", stem + ".jpg")
    b = c["boxes"]
    want = plain
    if screen == "left" and b["on"]:
        want = p("ready", t, "left-boxed", stem + "~" + box_id(b) + ".jpg")
    if fresh(want, src):
        return want
    im = fitted(src)
    _save_jpg(im if want == plain else boxed(im, b), want)
    return want


def tidy(c, keep=()):
    """Removes boxed copies made with older box settings or geometry. Only ever looks inside ready\\<type>\\left-boxed."""
    end = tuple("~" + box_id(c["boxes"]) + e for e in (".jpg", ".mp4"))
    for t in TYPES:
        d = p("ready", t, "left-boxed")
        for f in os.listdir(d) if os.path.isdir(d) else []:
            if not f.endswith(end) and os.path.join(d, f) not in keep:
                with contextlib.suppress(OSError):
                    os.unlink(os.path.join(d, f))


# ---------- screens ----------
def _com():
    import ctypes as C
    from ctypes import wintypes as wt
    ole = C.OleDLL("ole32")

    class GUID(C.Structure):
        _fields_ = [("a", C.c_ulong), ("b", C.c_ushort), ("c", C.c_ushort), ("d", C.c_ubyte * 8)]

    def guid(s):
        g = GUID()
        ole.CLSIDFromString(C.c_wchar_p(s), C.byref(g))
        return g
    C.windll.ole32.CoInitializeEx(None, 0)
    o = C.c_void_p()
    ole.CoCreateInstance(C.byref(guid("{C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD}")), None, 4,
                         C.byref(guid("{B92B56A9-8B55-4E14-9A89-0199BBB6F93B}")), C.byref(o))
    vt = C.cast(o, C.POINTER(C.POINTER(C.c_void_p)))[0]

    def call(i, *args):
        types = [type(a) if not isinstance(a, type(C.byref(C.c_int()))) else C.c_void_p for a in args]
        return C.WINFUNCTYPE(C.c_long, C.c_void_p, *types)(vt[i])(o, *args)
    return C, wt, call


def monitors():
    """{'left': device, 'right': device} for the screens that are really connected."""
    C, wt, call = _com()
    n = wt.UINT()
    call(6, C.byref(n))
    found = []
    for i in range(n.value):
        s, r = C.c_void_p(), wt.RECT()
        if call(5, wt.UINT(i), C.byref(s)) != 0 or not s:
            continue
        dev = C.wstring_at(s.value)
        C.windll.ole32.CoTaskMemFree(s)
        if call(7, C.c_wchar_p(dev), C.byref(r)) == 0 and r.right > r.left:
            found.append((r.left, dev))
    out = {}
    for left, dev in sorted(found):
        if left == 0:
            out["left"] = dev
        elif left > 0:
            out.setdefault("right", dev)
    call(2)                                               # Release
    return out


def connected():
    if TEST:
        return os.environ.get("PHOTOPICKER_SCREENS", "left right").split()
    try:
        return list(monitors())
    except OSError:
        return []


def set_wallpaper(screen, path):
    """True when the screen is there and took the photo."""
    if TEST:                                              # tests never touch the real desktop
        if screen not in connected():
            return False
        with open(p("applied.log"), "a", encoding="utf-8") as f:
            f.write(screen + "|" + path + "\n")
        return True
    try:
        dev = monitors().get(screen)
        if not dev:
            return False
        C, wt, call = _com()
        done = call(3, C.c_wchar_p(dev), C.c_wchar_p(path)) == 0
        call(2)
        return done
    except OSError:
        return False


def apply(c, which=SCREENS):
    """Shows the chosen photo on each screen. A photo that cannot be read is skipped in favour of the next one."""
    ok, there = [], connected()
    for s in which:
        sc = c["screens"][s]
        if s not in there:
            continue
        for _ in range(5):
            names = photos(c, sc["type"])
            if sc["photo"] not in names:
                break
            try:
                f = ready(c, s, sc["type"], sc["photo"])
            except Exception:
                sc["keep"] = False
                o = c["screens"]["right" if s == "left" else "left"]
                sc["photo"] = next_name(names, sc["photo"], o["photo"] if o["type"] == sc["type"] else None)
                continue
            if set_wallpaper(s, f):
                ok.append(s)
                import clips                              # the still photo stays underneath, the clip plays on top of it
                clips.show(c, s, sc["type"], sc["photo"])
            break
    return ok


def settle(which=SCREENS):
    """Makes the given screens show what the settings say. The settings are not held meanwhile, so the next choice never has to wait."""
    with locked(600, "screens.lock"):
        c = load()
        was = copy.deepcopy(c["screens"])
        shown = apply(c, which)
        if c["screens"] != was:                           # a photo could not be read and was skipped
            with locked():
                now = load()
                for s in which:
                    if now["screens"][s] == was[s]:
                        now["screens"][s] = c["screens"][s]
                save(now)
    return shown


later = settle                                            # the app puts this in the background


def log(msg):
    with contextlib.suppress(OSError):
        path = p("rotation.log")
        if os.path.exists(path) and os.path.getsize(path) > 100_000:
            os.replace(path, path + ".old")
        with open(path, "a", encoding="utf-8") as f:
            f.write(time.strftime("%Y-%m-%d %H:%M:%S ") + msg + "\n")


def rotate(which=SCREENS, scheduled=False):
    with locked():
        c = load()
        if scheduled and c["interval"] == 0:
            return []
        moved = advance(c, which)
        save(c)
    shown = later(moved)
    if scheduled:
        c = load()
        log("showing " + ", ".join("%s: %s/%s" % (s, c["screens"][s]["type"], c["screens"][s]["photo"]) for s in shown) if shown else "nothing to change")
    return shown


# ---------- actions used by the app ----------
def set_type(which, t):
    if t not in TYPES:
        raise ValueError("Unknown type")
    with locked():
        c = load()
        if not photos(c, t):
            raise ValueError("There are no photos of this type yet.")
        change = [s for s in which if c["screens"][s]["type"] != t]
        for s in change:
            c["screens"][s].update(type=t, keep=False, photo="")
        for s in advance(c, change):
            pass
        save(c)
    later(change)


def show_photo(screen, t, name):
    with locked():
        c = load()
        if t not in TYPES or name not in photos(c, t):
            raise ValueError("That photo is no longer there.")
        c["screens"][screen].update(type=t, photo=name, keep=False)
        o = "right" if screen == "left" else "left"
        moved = [screen]
        oc = c["screens"][o]
        if (oc["type"], oc["photo"]) == (t, name) and len(photos(c, t)) > 1:
            oc["keep"] = False
            moved += advance(c, [o])
        save(c)
    later(moved)


def set_keep(screen, on):
    with locked():
        c = load()
        c["screens"][screen]["keep"] = bool(on) and c["screens"][screen]["photo"] in photos(c, c["screens"][screen]["type"])
        save(c)


def remove(t, name):
    """Takes a photo out of the rotation. The file itself stays where it is."""
    with locked():
        c = load()
        if t not in TYPES or name not in all_photos(t):
            raise ValueError("That photo is no longer there.")
        c["removed"][t] = sorted(set(c["removed"].get(t, [])) | {name})
        hit = [s for s in SCREENS if (c["screens"][s]["type"], c["screens"][s]["photo"]) == (t, name)]
        for s in hit:
            c["screens"][s]["keep"] = False
        moved = advance(c, hit)
        save(c)
    later(moved)


def restore(t, name):
    with locked():
        c = load()
        c["removed"][t] = [n for n in c["removed"].get(t, []) if n != name]
        save(c)


def set_boxes(b):
    with locked():
        c = load()
        c["boxes"] = clean_boxes(b)
        save(c)
    if later(["left"]):
        tidy(c)


def set_interval(m):
    if m not in INTERVALS:
        raise ValueError("Unknown interval")
    with locked():
        c = load()
        old = c["interval"]
        c["interval"] = m
        save(c)
        try:
            schedule(m)
        except Exception:
            c["interval"] = old
            save(c)
            raise


def schedule(minutes):
    """Points the Windows scheduled task at the chosen interval. Works without admin rights."""
    if TEST:
        return
    if not minutes:
        cmd = "Disable-ScheduledTask -TaskName '%s' | Out-Null" % TASK
    else:
        every = "(New-TimeSpan -Minutes %d)" % minutes
        cmd = ("$tr=New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(%d) -RepetitionInterval %s;"
               "$ac=New-ScheduledTaskAction -Execute 'wscript.exe' -Argument '\"%s\"';"
               "if(Get-ScheduledTask -TaskName '%s' -ErrorAction SilentlyContinue){Set-ScheduledTask -TaskName '%s' -Trigger $tr | Out-Null; Enable-ScheduledTask -TaskName '%s' | Out-Null}"
               "else{Register-ScheduledTask -TaskName '%s' -Trigger $tr -Action $ac -Settings (New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries) | Out-Null}"
               ) % (minutes, every, p("next-hidden.vbs").replace("'", "''"), TASK, TASK, TASK, TASK)
    r = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", "$ErrorActionPreference='Stop';" + cmd],
                       capture_output=True, text=True, creationflags=0x08000000, timeout=60)
    if r.returncode:
        raise RuntimeError("Windows did not accept the new schedule.")


def import_files(paths):
    """Copies photos into 'my photos'. Originals are only read. Returns (added names, how many were skipped)."""
    from PIL import Image
    Image.MAX_IMAGE_PIXELS = 120_000_000
    d = p("photos", "my photos")
    os.makedirs(d, exist_ok=True)

    def digest(f):
        h = hashlib.sha1()
        with open(f, "rb") as fh:
            for part in iter(lambda: fh.read(1 << 20), b""):
                h.update(part)
        return h.hexdigest()
    known = {}
    for n in os.listdir(d):
        known.setdefault(os.path.getsize(os.path.join(d, n)), []).append(os.path.join(d, n))
    stems = {os.path.splitext(n)[0].lower() for n in os.listdir(d)}
    added, skipped = [], 0
    for src in paths:
        try:
            size = os.path.getsize(src)
            stem, ext = os.path.splitext(os.path.basename(src))
            if ext.lower() not in EXTS or not 0 < size <= 80 * 1024 * 1024:
                raise ValueError
            same = known.get(size)
            if same and digest(src) in map(digest, same):
                raise ValueError
            with Image.open(src, formats=("JPEG", "PNG", "WEBP")) as im:
                im.draft("RGB", (W, H))
                im.load()
            base, k = stem, 2
            while stem.lower() in stems:
                stem, k = "%s (%d)" % (base, k), k + 1
            dst = os.path.join(d, stem + ext.lower())
            shutil.copyfile(src, dst + ".part")
            os.replace(dst + ".part", dst)
            stems.add(stem.lower())
            known.setdefault(size, []).append(dst)
            added.append(stem + ext.lower())
        except Exception:
            skipped += 1
    return added, skipped


def import_folder(folder, limit=500):
    found = []
    for base, _, files in os.walk(folder):
        found += [os.path.join(base, f) for f in sorted(files) if f.lower().endswith(EXTS)]
        if len(found) >= limit:
            break
    return import_files(found[:limit])


def thumb(t, name):
    """Small preview used by the app, kept in app\\ui\\thumbs. Returns the address the page should load."""
    src = p("photos", t, name)
    base = os.path.join(os.environ.get("PHOTOPICKER_UI") or os.path.join(APP, "ui"), "thumbs", t)
    dst = os.path.join(base, name + ".jpg")
    if not fresh(dst, src):
        from PIL import Image
        _save_jpg(fitted(src).resize((960, 540), Image.LANCZOS), dst, 82)
    from urllib.parse import quote
    return "thumbs/%s/%s.jpg?v=%d" % (quote(t), quote(name), os.path.getmtime(dst))
