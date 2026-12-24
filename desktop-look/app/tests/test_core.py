"""Run: python -m unittest discover -s tests   (works on a temp copy, never touches the real desktop)"""
import hashlib, io, json, os, shutil, subprocess, sys, tempfile, time, unittest
TMP = tempfile.mkdtemp(prefix="photopicker-")
os.environ["PHOTOPICKER_ROOT"], os.environ["PHOTOPICKER_UI"] = TMP, os.path.join(TMP, "ui")
APP = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, APP)
import core, sources
from PIL import Image


def pic(path, colour, size=(320, 180)):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.new("RGB", size, colour).save(path)


def scr(s):
    return core.load()["screens"][s]


class Base(unittest.TestCase):
    def setUp(self):
        shutil.rmtree(TMP, ignore_errors=True)
        os.makedirs(TMP)
        os.environ["PHOTOPICKER_SCREENS"] = "left right"
        for i in range(5):
            pic(core.p("photos", "scenery", "s%d.jpg" % i), (i * 40, 90, 60))
        for i in range(3):
            pic(core.p("photos", "cars", "c%d.png" % i), (90, i * 60, 60))
        pic(core.p("photos", "space", "only.jpg"), "navy")
        with open(core.p("category.txt"), "w") as f: f.write("scenery\n")
        with open(core.p("state.txt"), "w") as f: f.write("1\n")

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(TMP, ignore_errors=True)


class Rotation(Base):
    def test_migrates_old_files(self):
        c = core.load()
        self.assertEqual((c["screens"]["left"]["photo"], c["screens"]["right"]["photo"], c["interval"]), ("s1.jpg", "s3.jpg", 30))
        with open(core.p("category.txt"), "w", encoding="utf-8-sig") as f: f.write("cars")
        self.assertEqual(core.load()["screens"]["right"]["type"], "cars")

    def test_goes_through_all_without_duplicates(self):
        seen = {"left": set(), "right": set()}
        for _ in range(10):
            self.assertEqual(core.rotate(), ["left", "right"])
            self.assertNotEqual(scr("left")["photo"], scr("right")["photo"])
            for s in seen: seen[s].add(scr(s)["photo"])
        self.assertEqual([len(v) for v in seen.values()], [5, 5])

    def test_two_photos_never_match(self):
        for n in ("s2.jpg", "s3.jpg", "s4.jpg"): core.remove("scenery", n)
        for w in (("left",), ("right",), core.SCREENS, core.SCREENS):
            core.rotate(w)
            self.assertNotEqual(scr("left")["photo"], scr("right")["photo"])

    def test_single_photo_on_both(self):
        core.set_type(core.SCREENS, "space")
        self.assertEqual(len(core.rotate()), 2)
        self.assertEqual(scr("left")["photo"], scr("right")["photo"])

    def test_keep(self):
        core.rotate(); core.set_keep("left", True)
        k = scr("left")["photo"]
        for _ in range(12):
            core.rotate(scheduled=True)
            self.assertEqual(scr("left")["photo"], k)
            self.assertNotEqual(scr("right")["photo"], k)
        core.set_keep("left", False); core.rotate()
        self.assertNotEqual(scr("left")["photo"], k)

    def test_types_per_screen(self):
        core.set_type(["right"], "cars"); core.rotate()
        self.assertEqual((scr("left")["type"], scr("right")["type"]), ("scenery", "cars"))
        log = open(core.p("applied.log")).read().splitlines()
        self.assertIn(os.path.join("ready", "cars", "right"), log[-1])
        self.assertIn(os.path.join("ready", "scenery", "left"), log[-2])

    def test_remove_and_restore(self):
        core.rotate(); core.set_keep("left", True); n = scr("left")["photo"]
        core.remove("scenery", n)
        self.assertTrue(os.path.exists(core.p("photos", "scenery", n)))
        self.assertNotEqual(scr("left")["photo"], n); self.assertFalse(scr("left")["keep"])
        for _ in range(8):
            core.rotate(); self.assertNotIn(n, (scr("left")["photo"], scr("right")["photo"]))
        core.restore("scenery", n)
        self.assertIn(n, core.photos(core.load(), "scenery"))

    def test_picking_other_screens_photo_moves_that_screen(self):
        core.rotate(); n = scr("right")["photo"]
        core.show_photo("left", "scenery", n)
        self.assertEqual(scr("left")["photo"], n); self.assertNotEqual(scr("right")["photo"], n)

    def test_never_and_interval(self):
        core.set_interval(0); a = scr("left")["photo"]
        self.assertEqual(core.rotate(scheduled=True), [])
        self.assertEqual(scr("left")["photo"], a)
        self.assertRaises(ValueError, core.set_interval, 7)


class Background(Base):
    """A slow wallpaper must not hold anything up."""
    def setUp(self):
        super().setUp()
        import photopicker, clips
        self.clips, self.slow, self.done, self.real = clips, True, [], core.apply

        def apply(c, which=core.SCREENS):
            for _ in range(60 if self.slow else 0):
                clips.check()
                time.sleep(.05)
            self.done.append({s: c["screens"][s]["photo"] for s in which})
            return list(which)
        core.apply = apply
        self.api = photopicker.Api()

    def tearDown(self):
        core.apply, core.later, self.clips.cancelled = self.real, core.settle, lambda: False

    def test_answers_at_once_and_newest_wins(self):
        for n in ("s2.jpg", "s0.jpg", "s4.jpg"):
            t = time.monotonic()
            r = self.api.show("left", "scenery", n)
            self.assertLess(time.monotonic() - t, .6)
            self.assertEqual((r["ok"], r["state"]["screens"]["left"]["photo"], r["state"]["working"]), (True, n, ["left"]))
            time.sleep(.3)
        t = time.monotonic()
        core.save(core.load())
        with core.locked(1): pass                         # the scheduled change can use the settings meanwhile
        self.assertLess(time.monotonic() - t, .5)
        self.slow = False
        while self.api.working() and time.monotonic() - t < 8: time.sleep(.05)
        self.assertEqual((self.done, self.api.working()), ([{"left": "s4.jpg"}], []))

    def test_unfinished_screen_is_not_forgotten(self):
        self.api.show("right", "cars", "c1.png")
        time.sleep(.3)
        self.api.show("left", "scenery", "s4.jpg")
        t = time.monotonic()
        while self.api.working() and time.monotonic() - t < 8: time.sleep(.05)
        self.assertEqual(self.done, [{"left": "s4.jpg", "right": "c1.png"}])


class Trouble(Base):
    def test_empty_type(self):
        self.assertRaises(ValueError, core.set_type, core.SCREENS, "anime")
        self.assertEqual(scr("left")["type"], "scenery")

    def test_missing_folder(self):
        core.rotate(); shutil.rmtree(core.p("photos"))
        self.assertEqual(core.rotate(scheduled=True), [])
        self.assertEqual(core.photos(core.load(), "scenery"), [])

    def test_one_screen_missing(self):
        core.rotate(); os.environ["PHOTOPICKER_SCREENS"] = "left"
        self.assertEqual(core.rotate(), ["left"])
        os.environ["PHOTOPICKER_SCREENS"] = ""
        self.assertEqual(core.rotate(), [])

    def test_broken_photo_is_skipped(self):
        with open(core.p("photos", "scenery", "s2.jpg"), "wb") as f: f.write(b"not a photo")
        for _ in range(6):
            self.assertEqual(core.rotate(), ["left", "right"])
            self.assertNotIn("s2.jpg", (scr("left")["photo"], scr("right")["photo"]))
            self.assertNotEqual(scr("left")["photo"], scr("right")["photo"])

    def test_config_recovery(self):
        core.set_type(["right"], "cars"); core.set_interval(60)
        with open(core.p("config.json"), "w") as f: f.write('{"interval": 6')
        self.assertEqual((core.load()["interval"], scr("right")["type"]), (60, "cars"))
        with open(core.p("config.json.bak"), "w") as f: f.write("")
        self.assertEqual(core.load()["interval"], 30)
        self.assertEqual(len(core.rotate()), 2)
        self.assertEqual(json.load(open(core.p("config.json")))["version"], 1)

    def test_bad_values(self):
        c = core.clean({"interval": True, "boxes": {"blur": 999, "tint": "x", "labels": ["a" * 50, 5]}, "removed": [], "screens": {"left": {"type": "nope", "photo": "../../x.jpg"}, "right": 3}})
        self.assertEqual((c["interval"], c["boxes"]["blur"], c["boxes"]["tint"], len(c["boxes"]["labels"][0]), c["boxes"]["labels"][1]), (30, 30, 50, 20, "Games"))
        self.assertEqual((c["screens"]["left"]["type"], c["screens"]["left"]["photo"]), ("scenery", ""))

    def test_parallel_changes(self):
        core.rotate(); before = scr("left")["photo"]
        ps = [subprocess.Popen([sys.executable, os.path.join(APP, "photopicker.py"), "--next"]) for _ in range(5)]
        self.assertEqual([x.wait() for x in ps], [0] * 5)
        self.assertEqual(scr("left")["photo"], before)          # five steps through five photos, none lost
        self.assertFalse([f for f in os.listdir(TMP) if f.endswith(".tmp")])


class Clips(Base):
    def setUp(self):
        super().setUp()
        import clips
        self.k = clips
        for n, col in (("a", "red"), ("b", "blue"), ("d", "green")):
            os.makedirs(core.p("photos", "games"), exist_ok=True)
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "lavfi", "-i", "color=%s:s=1920x1080:r=30:d=0.4" % col, "-pix_fmt", "yuv420p", core.p("photos", "games", n + ".mp4")], check=True)

    def log(self):
        return [l.split("|") for l in open(core.p("live.log")).read().splitlines()]

    def test_rotation_and_boxes(self):
        core.set_type(core.SCREENS, "games")
        for _ in range(4): core.rotate()
        log = self.log()
        self.assertEqual(sum(f == "None" for _, f in log), 3)     # once for each clip that had to be made: the still photo shows meanwhile
        for (s, f), after in zip(log, log[1:] + [None]):
            if f == "None":
                self.assertEqual((s, after[0], "left-boxed" in after[1]), ("left", "left", True)); continue
            self.assertTrue(f.endswith(".mp4") and os.path.exists(f)); self.assertEqual("left-boxed" in f, s == "left", f)
        core.set_type(["left"], "scenery"); self.assertEqual(self.log()[-1], ["left", "None"])

    def test_settings_change_makes_new_boxes_and_tidies(self):
        core.set_type(core.SCREENS, "games"); old = [f for s, f in self.log() if s == "left"][-1]
        core.set_boxes({**core.DEFAULT_BOXES, "blur": 9, "tint": 70}); new = self.log()[-1][1]
        self.assertNotEqual(old, new); self.assertEqual((os.path.exists(old), os.path.exists(new)), (False, True))
        core.set_boxes({**core.DEFAULT_BOXES, "on": False}); self.assertNotIn("left-boxed", self.log()[-1][1])

    def test_pretend_lively(self):
        """Every start state, both ways of numbering, slow and dead Lively: a plain clip never touches the left screen."""
        k, real = self.k, {n: getattr(self.k, n) for n in ("shown", "tell", "start", "lively", "running", "sweep", "FAKE")}
        mon, sleep = core.monitors, k.time.sleep
        core.monitors = lambda: {"left": "L", "right": "R"}
        k.FAKE, k.lively, k.running, k.start, k.sweep = True, lambda: "x", lambda: True, lambda: None, lambda: None
        c = core.load()
        try:
            for nums in ({1: "l", 2: "r"}, {1: "r", 2: "l"}):
                for before in ((), ("l",), ("r",), ("l", "r")):
                    for order in (("left", "right"), ("right",), ("right", "left")):
                        back, seen = {v: n for n, v in nums.items()}, []
                        state = {x: (back[x], "old.mp4", "") for x in before}
                        def tell(cmd, *a):
                            x = nums[int(a[-1])]
                            if cmd == "closewp": state.pop(x, None); return
                            state[x] = (int(a[-1]), os.path.basename(a[1]), ""); seen.append((x, a[1]))
                        k.tell, k.shown = tell, lambda: dict(state)
                        for s in order: self.assertTrue(k.show(c, s, "games", "a.mp4" if s == "left" else "b.mp4"))
                        self.assertTrue(all("left-boxed" in f for x, f in seen if x == "l"), (nums, before, order, seen))
                        self.assertEqual(state["r"][1], "b.mp4")
                        if "left" in order: self.assertTrue(state["l"][1].startswith("a~"))
            sent = []; k.tell = lambda *a: sent.append(a); k.shown = lambda: {"l": (1, "a~x.mp4", "")}
            t = [0.0]; k.time.sleep = lambda s: None; mono = k.time.monotonic
            k.time.monotonic = lambda: t.__setitem__(0, t[0] + 1) or t[0]
            try: self.assertFalse(k.show(c, "right", "games", "b.mp4"))
            finally: k.time.monotonic = mono
            self.assertFalse([a for a in sent if a[-1] == "1"])
        finally:
            for n, v in real.items(): setattr(k, n, v)
            core.monitors, k.time.sleep = mon, sleep


class Pictures(Base):
    def test_boxes(self):
        core.rotate(); d = core.p("ready", "scenery", "left-boxed")
        a = core.ready(core.load(), "left", "scenery", "s0.jpg")
        core.set_boxes({"on": True, "labels": ["One", "Two", ""], "blur": 0, "tint": 80})
        core.set_boxes({"on": True, "labels": ["One", "Two", ""], "blur": 20, "tint": 80})
        self.assertEqual(len(os.listdir(d)), 1); self.assertFalse(os.path.exists(a))
        core.set_boxes({**core.DEFAULT_BOXES, "on": False})
        self.assertIn(os.path.join("ready", "scenery", "right"), open(core.p("applied.log")).read().splitlines()[-1])

    def test_geometry(self):
        """Boxes at 415 to 1012, stats panel at 307 to 391, clock shade above, nothing on the right screen or when boxes are off."""
        pic(core.p("photos", "scenery", "s0.jpg"), (90, 140, 200), (1920, 1080)); c = core.load()
        at = lambda im, x, y: max(abs(a - b) for a, b in zip(im.getpixel((x, y)), (90, 140, 200))) > 8
        im = Image.open(core.ready(c, "left", "scenery", "s0.jpg"))
        self.assertEqual([at(im, *q) for q in ((340, 700), (950, 990), (1550, 440), (900, 330), (1800, 380), (960, 160), (646, 700), (100, 260), (1800, 260), (900, 1070))], [True] * 6 + [False] * 4)
        off = core.clean({"boxes": {"on": False}})
        for f in (core.ready(c, "right", "scenery", "s0.jpg"), core.ready(off, "left", "scenery", "s0.jpg")):
            im = Image.open(f)
            self.assertFalse(any(at(im, *q) for q in ((340, 700), (900, 330), (960, 160), (1800, 380))))

    def test_shade_strength(self):
        grey = lambda v: core.auto_shade(Image.new("RGB", (1920, 1080), (v, v, v)))
        self.assertEqual((grey(0), grey(110), grey(255)), (.2, .2, .45)); self.assertAlmostEqual(grey(165), .325)

    def test_old_geometry_is_never_reused(self):
        c = core.load(); new = core.ready(c, "left", "scenery", "s1.jpg"); y = core.Y0
        core.Y0 = 215
        try: old = core.ready(c, "left", "scenery", "s1.jpg")
        finally: core.Y0 = y
        pic(core.p("ready", "scenery", "left", "s1.jpg"), "red")      # left over from the old script
        self.assertNotEqual(old, new); self.assertEqual(core.ready(c, "left", "scenery", "s1.jpg"), new)
        core.tidy(c); self.assertEqual((os.path.exists(old), os.path.exists(new)), (False, True))

    def test_defaults_match_the_original_look(self):
        """The old build.py and the new code must draw identical boxes."""
        pic(core.p("photos", "scenery", "s0.jpg"), (200, 180, 90), (1920, 1080))
        shutil.rmtree(core.p("photos", "cars")); shutil.rmtree(core.p("photos", "space"))
        shutil.copy(os.path.join(os.path.dirname(APP), "build.py"), TMP)
        subprocess.run([sys.executable, core.p("build.py")], check=True, capture_output=True)
        old = Image.open(core.p("ready", "scenery", "left", "s0.jpg")).tobytes()
        self.assertEqual(old, Image.open(core.ready(core.load(), "left", "scenery", "s0.jpg")).tobytes())

    def test_import_copies(self):
        src = core.p("elsewhere", "deep", "Me.jpg"); pic(src, "red", (300, 500)); pic(core.p("elsewhere", "me.png"), "blue")
        with open(core.p("elsewhere", "fake.jpg"), "wb") as f: f.write(b"MZ")
        h = hashlib.sha1(open(src, "rb").read()).hexdigest(), os.path.getmtime(src)
        a, skipped = core.import_folder(core.p("elsewhere"))
        self.assertEqual((len(a), skipped, len({os.path.splitext(x)[0].lower() for x in a})), (2, 1, 2))
        self.assertEqual(h, (hashlib.sha1(open(src, "rb").read()).hexdigest(), os.path.getmtime(src)))
        self.assertEqual(core.import_files([src]), ([], 1))
        core.set_type(core.SCREENS, "my photos")
        self.assertEqual(Image.open(core.ready(core.load(), "right", "my photos", a[0])).size, (1920, 1080))


class Sources(unittest.TestCase):
    def test_addresses(self):
        for u in ("http://www.bing.com/x", "https://evil.example/x", "https://www.bing.com:8080/x", "file:///c:/x", "https://www.bing.com@evil.example/x"):
            self.assertRaises(ValueError, sources.check_url, u)
        sources.check_url("https://w.wallhaven.cc/full/a/b.jpg")

    def test_images(self):
        def b(size, fmt="JPEG"):
            o = io.BytesIO(); Image.effect_noise(size, 50).convert("RGB").save(o, fmt); return o.getvalue()
        self.assertEqual(sources.check_image(b((1920, 1080))), ".jpg")
        for bad in (b((1920, 1080))[:9000], b((800, 600)), b((1920, 1900)), b((1920, 1080), "GIF"), b"<html>", b""):
            self.assertRaises(ValueError, sources.check_image, bad)

    def test_tags(self):
        self.assertTrue(sources.tags_ok("anime", ["landscape", "sky", "Studio Ghibli"]))
        for t in ("anime girls", "bikini", "swimwear", "thighs", "blood", "long hair", "skirt", "gun", "cleavage", "Berserk"):
            self.assertFalse(sources.tags_ok("anime", ["landscape", "sky", t]), t)
        self.assertFalse(sources.tags_ok("cars", ["landscape", "mountains"]))

    def test_offline(self):
        real = sources._opener
        class Dead:
            def open(self, *a, **k): raise OSError("no network")
        sources._opener = Dead()
        try:
            for t in sources.ONLINE:
                self.assertRaises(sources.Offline, sources.find, t, set(), 1, None, os.path.join(TMP, "dl"))
        finally:
            sources._opener = real


if __name__ == "__main__":
    unittest.main()
