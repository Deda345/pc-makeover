"""Moving wallpapers: checks and prepares looping clips, draws the boxes onto them, and plays them through Lively Wallpaper."""
import json, os, re, shutil, subprocess, time
import core

EXT = ".mp4"
QUIET = 0x08000000                                        # no console window
FF = ["ffmpeg", "-y", "-v", "error", "-nostdin"]
NVENC = ["-c:v", "h264_nvenc", "-preset", "p5", "-rc", "vbr", "-cq", "24", "-b:v", "0", "-maxrate", "25M", "-bufsize", "50M"]
X264 = ["-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-threads", "4"]
TAIL = ["-pix_fmt", "yuv420p", "-an", "-movflags", "+faststart", "-f", "mp4"]
FIT = "scale=1920:1080:force_original_aspect_ratio=increase:flags=lanczos,crop=1920:1080,setsar=1"


def is_clip(name):
    return name.lower().endswith(EXT)


class Cancelled(Exception):
    """Something newer was chosen."""


cancelled = lambda: False                                 # the app answers True here as soon as something newer was chosen


def check():
    if cancelled():
        raise Cancelled


def run(args, timeout=300):
    check()
    end = time.monotonic() + timeout
    with subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.PIPE, creationflags=QUIET | 0x4000) as r:   # below normal priority
        while True:
            try:
                out, err = r.communicate(timeout=.15)
                break
            except subprocess.TimeoutExpired:
                if cancelled() or time.monotonic() > end:
                    r.kill()
                    r.communicate()
                    check()
                    raise ValueError("ffmpeg took too long")
    if r.returncode:
        raise ValueError(err.decode("utf8", "replace")[-300:] or "ffmpeg failed")
    return out


def encode(before, dst):
    """Graphics card first, processor when that is not possible. The finished file only appears when it is complete."""
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    tmp = "%s.%d.tmp" % (dst, os.getpid())
    try:
        try:
            run(FF + before + NVENC + TAIL + [tmp])
        except ValueError:
            run(FF + before + X264 + TAIL + [tmp])
        os.replace(tmp, dst)
    finally:
        if os.path.exists(tmp):
            os.unlink(tmp)


def info(path):
    out = run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-count_packets", "-show_entries",
               "stream=width,height,r_frame_rate,nb_read_packets", "-of", "csv=p=0", path], 60).decode().strip().split(",")
    n, d = out[2].split("/")
    return int(out[0]), int(out[1]), float(n) / float(d), int(out[3])


def seam(path):
    """How visible the jump from the last frame to the first is, compared with normal movement. About 1 is perfect."""
    import numpy as np
    raw = run(["ffmpeg", "-v", "error", "-nostdin", "-i", path, "-vf", "scale=160:90", "-pix_fmt", "gray", "-f", "rawvideo", "-"], 120)
    f = np.frombuffer(raw, "uint8").reshape(-1, 90, 160).astype("int16")
    step = np.abs(np.diff(f, axis=0)).mean((1, 2))
    jump = float(np.abs(f[0] - f[-1]).mean())
    return jump / max(float(np.percentile(step, 95)), .15), jump


def prepare(src, dst):
    """Any clip in, a clean 1920x1080 silent loop out. Ends that do not meet are blended together."""
    w, h, fps, n = info(src)
    if w < 1280 or h < 720 or w < h * 1.2 or n < 24 or n / fps > 180:
        raise ValueError("Clip is too small, too short, too long or not landscape")
    rate = min(fps, 30)
    ratio, jump = seam(src)
    base = "fps=%g,%s,format=yuv420p" % (rate, FIT)
    if ratio > 2 and jump > 1.2 and n / fps > 3:
        length, x = n / fps, 1.0
        graph = ("[0:v]%s,split[a][b];[a]trim=%g:%g,setpts=PTS-STARTPTS[m];[b]trim=0:%g,setpts=PTS-STARTPTS[s];"
                 "[m][s]xfade=transition=fade:duration=%g:offset=%g[v]") % (base, x, length, x, x - 1 / rate, length - 2 * x)
    else:
        graph = "[0:v]%s[v]" % base
    encode(["-i", src, "-filter_complex", graph, "-map", "[v]"], dst)
    return round(ratio, 2)


def poster(src, t, name):
    """First frame of a clip. Used for previews and as the still photo underneath."""
    dst = core.p("ready", t, "poster", os.path.splitext(name)[0] + ".jpg")
    if not core.fresh(dst, src):
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        tmp = "%s.%d.tmp.jpg" % (dst, os.getpid())
        run(FF + ["-i", src, "-frames:v", "1", "-q:v", "2", tmp], 60)
        os.replace(tmp, dst)
    return dst


def overlay(b, tint, shade):
    """The boxes, shadows and labels as one see-through picture: drawn once on black and once on white, the difference is the transparency."""
    import numpy as np
    from PIL import Image
    flat = dict(b, blur=0)
    k, w = (np.asarray(core.boxed(Image.new("RGB", (core.W, core.H), c), flat, tint, shade), "float32") for c in ((0,) * 3, (255,) * 3))
    a = np.clip(1 - (w - k).mean(2) / 255, 0, 1)
    rgb = np.clip(k / np.maximum(a, 1 / 255)[..., None], 0, 255)
    return Image.fromarray(np.dstack([rgb, a * 255]).round().astype("uint8"), "RGBA")


def boxed_path(c, t, name):
    return core.p("ready", t, "left-boxed", "%s~%s%s" % (os.path.splitext(name)[0], core.box_id(c["boxes"]), EXT))


def boxed_clip(c, t, name):
    src, b, dst = core.p("photos", t, name), c["boxes"], boxed_path(c, t, name)
    if core.fresh(dst, src):
        return dst
    from PIL import Image, ImageDraw
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    still = core.fitted(src)
    png, mask = dst + ".%d.png" % os.getpid(), dst + ".%d.mask.png" % os.getpid()
    try:
        overlay(b, min(.85, core.auto_tint(still) * b["tint"] / 50), core.auto_shade(still)).save(png)
        if b["blur"]:
            m = Image.new("L", (core.W * 2, core.H * 2))
            for box in [(x, core.Y0, x + core.BW, core.Y1) for x in core.BOX_X] + [core.BAR]:
                ImageDraw.Draw(m).rounded_rectangle([v * 2 for v in box], core.R * 2, fill=255)
            m.resize((core.W, core.H), Image.LANCZOS).save(mask)
            g = ("[0:v]split[a][b];[b]gblur=sigma=%d,format=yuva420p[c];[2:v]format=gray[m];[c][m]alphamerge[g];[a][g]overlay=shortest=1[d];"
                 "[d][1:v]overlay=shortest=1[v]") % b["blur"]
            before = ["-i", src, "-loop", "1", "-i", png, "-loop", "1", "-i", mask]
        else:
            g, before = "[0:v][1:v]overlay=shortest=1[v]", ["-i", src, "-loop", "1", "-i", png]
        encode(before + ["-filter_complex", g, "-map", "[v]"], dst)
    finally:
        for f in (png, mask):
            if os.path.exists(f):
                os.unlink(f)
    return dst


def ready_clip(c, screen, t, name):
    return boxed_clip(c, t, name) if screen == "left" and c["boxes"]["on"] else core.p("photos", t, name)


# ---------- playing ----------
_exe = None
FAKE = False                                              # tests set this to talk to a pretend Lively


def lively():
    """Lively's program file. Its folder name changes with every update, so ask Windows once per run."""
    global _exe
    if _exe is None:
        r = subprocess.run(["powershell", "-NoProfile", "-NonInteractive", "-Command", "(Get-AppxPackage *LivelyWallpaper*).InstallLocation"],
                           capture_output=True, text=True, creationflags=QUIET, timeout=60)
        f = os.path.join(r.stdout.strip(), "Build", "Lively.exe")
        _exe = f if r.stdout.strip() and os.path.exists(f) else ""
    return _exe


def running():
    r = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Lively.exe", "/NH"], capture_output=True, text=True, creationflags=QUIET, timeout=30)
    return "Lively.exe" in r.stdout


DATA = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Packages", "12030rocksdanister.LivelyWallpaper_97hta09mmv6hy", "LocalCache", "Local", "Lively Wallpaper")


def shown():
    """What Lively says it is showing: {screen: (Lively's number for it, clip file name, its folder)}."""
    out = {}
    try:
        with open(os.path.join(DATA, "WallpaperLayout.json"), encoding="utf-8-sig") as f:
            for e in json.load(f):
                d = os.path.join(DATA, e["LivelyInfoPath"].split("Lively Wallpaper" + os.sep, 1)[1])   # the path it writes is its private view
                with open(os.path.join(d, "LivelyInfo.json"), encoding="utf-8-sig") as g:
                    name = os.path.basename(json.load(g)["FileName"])
                out[e["LivelyScreen"]["DeviceId"].lower()] = (e["LivelyScreen"]["Index"], name, d)
    except (OSError, ValueError, KeyError, TypeError):
        pass
    return out


def sweep():
    """Lively keeps a copy of every clip it is handed. Removes the copies of our own clips that are no longer on a screen."""
    base, used = os.path.join(DATA, "Library", "SaveData", "wptmp"), {os.path.normcase(v[2]) for v in shown().values()}
    ours = {n.lower() for t in core.TYPES for d in (core.p("photos", t), core.p("ready", t, "left-boxed")) if os.path.isdir(d) for n in os.listdir(d) if is_clip(n)}
    for n in os.listdir(base) if used and os.path.isdir(base) else []:
        d = os.path.join(base, n)
        if os.path.normcase(d) not in used and os.path.isdir(d):
            files = [f.lower() for f in os.listdir(d) if is_clip(f)]
            if files and all(f in ours or re.sub(r"~[0-9a-f]{8}\.mp4$", ".mp4", f) in ours for f in files):
                shutil.rmtree(d, ignore_errors=True)


def start():
    if running():
        return
    subprocess.Popen([lively()], creationflags=QUIET | 0x00000200, close_fds=True)
    for _ in range(40):
        time.sleep(.5)
        if running():
            break
    time.sleep(6)                                         # it first puts its previous clips back


def tell(*args):
    subprocess.run([lively()] + list(args), capture_output=True, creationflags=QUIET, timeout=60)


def _send(x, number, path, wait=12):
    """Hands Lively a clip and waits for its record. True: on the wanted screen. A number: it turned up on the other screen, which has that number."""
    check()
    name = os.path.basename(path)
    tell("setwp", "--file", path, "--monitor", str(number))
    end = time.monotonic() + wait
    while time.monotonic() < end:
        now = shown()
        if now.get(x, (0, ""))[1] == name:
            return True
        for k, v in now.items():
            if k != x and v[1] == name:
                return v[0]
        time.sleep(.25)
    return False


def play(screen, path, safe=None):
    """Shows a clip on a screen, or takes the clip away when path is None.
    Lively's numbering of the screens can change, so a number is only trusted when Lively's own record shows it. Until then the number is
    found with `safe`, which gives a clip that may land on either screen. A clip is never sent to a number that belongs to the other screen."""
    if core.TEST and not FAKE:
        with open(core.p("live.log"), "a", encoding="utf-8") as f:
            f.write("%s|%s\n" % (screen, path))
        return True
    if not lively():
        core.log("Lively Wallpaper is not installed, showing the still photo")
        return False
    x = core.monitors()[screen].lower()
    if path is None:
        if running() and x in shown():
            tell("closewp", "--monitor", str(shown()[x][0]))
        return True
    start()
    now = shown()
    number = now[x][0] if x in now else next((3 - v[0] for v in now.values()), None)
    if number is None:
        number = 1 if screen == "left" else 2
        got = _send(x, number, safe() if safe else path)
        if got is False:
            core.log("Lively did not answer")
            return False
        if got is not True:                               # that number is the other screen
            tell("closewp", "--monitor", str(got))
            number = 3 - got
    ok = _send(x, number, path) is True
    if ok:
        sweep()
    else:
        core.log("Lively did not show %s on the %s screen" % (os.path.basename(path), screen))
    return ok


def show(c, screen, t, name):
    """The only way a clip gets onto a screen. With the boxes on, the left screen gets a boxed clip or the boxed still photo, never a plain clip."""
    if not is_clip(name):
        return play(screen, None)
    try:
        on = c["boxes"]["on"]
        if screen == "left" and on and not core.fresh(boxed_path(c, t, name), core.p("photos", t, name)):
            play(screen, None)                            # making the clip takes a while: the still photo with the boxes shows meanwhile
        path = ready_clip(c, screen, t, name)
        if screen == "left" and on and os.path.basename(os.path.dirname(path)) != "left-boxed":
            raise ValueError("clip has no boxes")
        if play(screen, path, (lambda: ready_clip(c, "left", t, name)) if on else None):
            return True
    except Cancelled:
        raise
    except Exception as e:
        core.log("clip problem with %s: %r" % (name, e))
    try:
        play(screen, None)
    except Exception as e:
        core.log("could not close the clip: %r" % e)
    return False
