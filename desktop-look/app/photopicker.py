"""Photo Picker. No arguments opens the app, --rotate is what the scheduled task runs, --build prepares every photo in advance."""
import os, subprocess, sys, threading

APP = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, APP)
import core


def _which(which):
    return [s for s in core.SCREENS if which in (s, "both")]


def prepare_all():
    """Makes the clips that are still missing, in a process of its own that also goes on when the window is closed."""
    if not core.TEST:
        subprocess.Popen([sys.executable, os.path.join(APP, "photopicker.py"), "--build"], creationflags=0x08000000 | 0x4000, close_fds=True)


class Worker:
    """Changes the wallpapers in the background. Only the newest choice counts: work on an older one is dropped."""

    def __init__(self):
        self.todo, self.doing, self.build, self.cv = set(), set(), False, threading.Condition()
        threading.Thread(target=self._loop, daemon=True).start()

    def add(self, which):
        there = core.connected()
        which = [s for s in which if s in there]
        with self.cv:
            self.todo |= set(which)
            self.cv.notify()
        return which

    def working(self):
        with self.cv:
            return sorted(self.todo | self.doing)

    def _loop(self):
        import clips
        clips.cancelled = lambda: threading.current_thread().name == "wallpapers" and bool(self.todo)
        threading.current_thread().name = "wallpapers"
        while True:
            with self.cv:
                while not self.todo:
                    if self.build:
                        self.build = False
                        prepare_all()
                    self.cv.wait()
                self.doing, self.todo = self.todo, set()
            try:
                core.settle([s for s in core.SCREENS if s in self.doing])
            except clips.Cancelled:
                with self.cv:
                    self.todo |= self.doing
            except Exception as e:
                core.log("could not change the wallpaper: %r" % e)
            with self.cv:
                self.doing = set()


class Api:
    """Everything the page can ask for. Each call answers {ok, state} or {ok: false, error}."""

    def __init__(self):
        self._window = None
        self._job = None
        self._stop = False
        self._tint = {}
        self._worker = Worker()
        core.later = self._worker.add

    def _do(self, fn, *a):
        note = None
        try:
            note = fn(*a)
        except (ValueError, TimeoutError, RuntimeError) as e:
            return {"ok": False, "error": str(e), "state": self._state()}
        except Exception as e:
            core.log("app error: %r" % e)
            return {"ok": False, "error": "That did not work. Details are in rotation.log.", "state": self._state()}
        return {"ok": True, "note": note, "state": self._state()}

    def _auto_tint(self, t, n):
        key = (t, n)
        if key not in self._tint:
            try:
                from PIL import Image
                core.thumb(t, n)
                ui = os.environ.get("PHOTOPICKER_UI") or os.path.join(APP, "ui")
                with Image.open(os.path.join(ui, "thumbs", t, n + ".jpg")) as im:
                    big = im.resize((core.W, core.H))
                    self._tint[key] = (core.auto_tint(big), core.auto_shade(big))
            except Exception:
                return .2, .3
        return self._tint[key]

    def _state(self):
        c = core.load()
        there = core.connected()
        lists = {t: core.photos(c, t) for t in core.TYPES}
        out = {"interval": c["interval"], "boxes": c["boxes"], "defaults": core.DEFAULT_BOXES, "stamp": self.stamp(), "working": self._worker.working(), "screens": {}, "types": []}
        for s in core.SCREENS:
            sc = c["screens"][s]
            has = sc["photo"] in core.all_photos(sc["type"])
            out["screens"][s] = {**sc, "connected": s in there, "has": has,
                                 "index": lists[sc["type"]].index(sc["photo"]) + 1 if sc["photo"] in lists[sc["type"]] else 0}
        left = out["screens"]["left"]
        out["autoTint"], out["autoShade"] = self._auto_tint(left["type"], left["photo"]) if left["has"] else (.2, .3)
        for t in core.TYPES:
            have = set(core.all_photos(t))
            out["types"].append({"id": t, "photos": lists[t], "removed": [n for n in c["removed"].get(t, []) if n in have]})
        return out

    def stamp(self):
        try:
            return os.path.getmtime(core.p("config.json"))
        except OSError:
            return 0

    def working(self):
        return self._worker.working()

    def state(self):
        return self._do(lambda: None)

    def thumb(self, t, name):
        if t not in core.TYPES or os.path.basename(name) != name:
            return None
        try:
            return core.thumb(t, name)
        except Exception:
            return None

    def next(self, which):
        def go():
            if not core.rotate(_which(which)):
                raise ValueError("Nothing changed. The photo is being kept, or the screen is not connected.")
        return self._do(go)

    def keep(self, screen, on):
        return self._do(core.set_keep, screen, on)

    def set_type(self, which, t):
        return self._do(core.set_type, _which(which), t)

    def show(self, which, t, name):
        return self._do(core.show_photo, "right" if which == "right" else "left", t, name)

    def remove(self, t, name):
        return self._do(core.remove, t, name)

    def restore(self, t, name):
        return self._do(core.restore, t, name)

    def set_boxes(self, b):
        self._worker.build = True                          # every clip needs the new boxes
        return self._do(core.set_boxes, b)

    def set_interval(self, m):
        return self._do(core.set_interval, m)

    def add(self, folder):
        import webview

        def go():
            if folder:
                r = self._window.create_file_dialog(webview.FileDialog.FOLDER)
            else:
                r = self._window.create_file_dialog(webview.FileDialog.OPEN, allow_multiple=True, file_types=("Photos (*.jpg;*.jpeg;*.png;*.webp)",))
            if not r:
                return None
            r = [r] if isinstance(r, str) else list(r)
            a, skipped = core.import_folder(r[0]) if folder else core.import_files(r)
            if not a:
                raise ValueError("No new photos were added. They may already be here, or are not jpg, png or webp.")
            return "Added %d photo%s." % (len(a), "" if len(a) == 1 else "s") + (" Skipped %d." % skipped if skipped else "")
        return self._do(go)

    def more(self, t):
        if self._job and not self._job["done"]:
            return {"ok": False, "error": "Already looking for photos."}
        if any(n.endswith(".mp4") for n in core.photos(core.load(), t)):
            return {"ok": False, "error": "This group has moving wallpapers now, so still photos are not added to it."}
        self._stop = False
        job = self._job = {"type": t, "found": 0, "done": False, "error": None}

        def work():
            import sources
            have = {os.path.splitext(n)[0].lower() for n in core.all_photos(t)}

            def found(*_):
                job["found"] += 1
            try:
                sources.find(t, have, 6, found, core.p("photos", t), lambda: self._stop)
                if not job["found"] and not self._stop:
                    job["error"] = ("Bing has no new scenery right now. It adds photos every day." if t == "scenery" else "No new photos this time. Try again.")
            except sources.Offline:
                job["error"] = "No internet connection. Your photos keep rotating as usual."
            except Exception as e:
                core.log("download error: %r" % e)
                job["error"] = "The photo site is not answering. Try again later."
            job["done"] = True
        threading.Thread(target=work, daemon=True).start()
        return {"ok": True}

    def job(self):
        return self._job

    def stop(self):
        self._stop = True


def _already_open():
    """Brings a running Photo Picker forward instead of opening a second one."""
    import msvcrt
    f = open(os.path.join(APP, "cache", "app.lock"), "a+b")
    try:
        f.seek(0)
        msvcrt.locking(f.fileno(), msvcrt.LK_NBLCK, 1)
        return f, False
    except OSError:
        import ctypes
        u = ctypes.windll.user32
        u.FindWindowW.restype = ctypes.c_void_p
        h = u.FindWindowW(None, "Photo Picker")
        if h:
            u.ShowWindow(ctypes.c_void_p(h), 9)
            u.SetForegroundWindow(ctypes.c_void_p(h))
        return f, True


def _dress(window):
    """Dark title bar and our own icon."""
    import ctypes as C
    try:
        h = C.c_void_p(window.native.Handle.ToInt64())
        on = C.c_int(1)
        C.windll.dwmapi.DwmSetWindowAttribute(h, 20, C.byref(on), 4)
        colour = C.c_int(0x2A1B12)                         # 0x00BBGGRR, matches the page
        C.windll.dwmapi.DwmSetWindowAttribute(h, 35, C.byref(colour), 4)
        u = C.windll.user32
        u.LoadImageW.restype = C.c_void_p
        for which, size in ((0, 16), (1, 32)):
            ico = u.LoadImageW(None, os.path.join(APP, "photopicker.ico"), 1, size, size, 0x10)
            if ico:
                u.SendMessageW(h, 0x80, which, C.c_void_p(ico))
    except Exception as e:
        core.log("window style: %r" % e)


def gui():
    os.makedirs(os.path.join(APP, "cache"), exist_ok=True)
    lock, twice = _already_open()
    if twice:
        return
    sys.path.insert(1, os.path.join(APP, "lib"))
    import ctypes
    ctypes.windll.shell32.SetCurrentProcessExplicitAppUserModelID("PhotoPicker.App")
    import webview
    with core.locked():
        if not os.path.exists(core.p("config.json")):
            core.save(core.load())
    api = Api()
    api._window = webview.create_window("Photo Picker", os.path.join(APP, "ui", "picker.html"), js_api=api, width=1200, height=860,
                                        min_size=(900, 640), background_color="#121B2A")
    api._window.events.shown += lambda: _dress(api._window)
    prepare_all()
    webview.start(http_server=True, private_mode=False, storage_path=os.path.join(APP, "cache", "webview"))


def build():
    """Prepares everything in advance, two at a time and at low priority. The kinds on the screens go first."""
    from concurrent.futures import ThreadPoolExecutor
    import clips
    with core.locked(300, "build.lock"):                  # one at a time. An older one stops by itself when the boxes were changed
        _build(core.load(), clips, ThreadPoolExecutor)


def _build(c, clips, ThreadPoolExecutor):
    core.tidy(c)
    first = [c["screens"][s]["type"] for s in core.SCREENS]
    mine = core.box_id(c["boxes"])
    clips.cancelled = lambda: core.box_id(core.load()["boxes"]) != mine

    def one(x):
        t, n = x
        if clips.cancelled():
            return
        try:
            core.ready(c, "left", t, n)
            core.ready(c, "right", t, n)
            core.thumb(t, n)
            if clips.is_clip(n) and c["boxes"]["on"]:
                clips.ready_clip(c, "left", t, n)
        except clips.Cancelled:                            # the boxes were changed: a newer build does it
            return
        except Exception as e:
            core.log("cannot prepare %s/%s: %r" % (t, n, e))
    with ThreadPoolExecutor(2) as ex:
        list(ex.map(one, [(t, n) for t in sorted(core.TYPES, key=lambda t: t not in first) for n in core.photos(c, t)]))


if __name__ == "__main__":
    try:
        if "--rotate" in sys.argv:
            core.rotate(scheduled=True)
        elif "--resume" in sys.argv:                       # after signing in: put the same clips back
            core.settle()
        elif "--next" in sys.argv:
            core.rotate()
        elif "--build" in sys.argv:
            build()
        else:
            gui()
    except Exception as e:
        core.log("stopped: %r" % e)
        sys.exit(1)
