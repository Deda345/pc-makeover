"""Finds new photos online. HTTPS only, fixed hosts, family friendly filters, and every file must decode as a real image."""
import io, json, os, random, re, time, urllib.error, urllib.parse, urllib.request

HOSTS = {"www.bing.com", "images-api.nasa.gov", "images-assets.nasa.gov", "wallhaven.cc", "w.wallhaven.cc"}
UA = "PhotoPicker/1.0"
MAX_BYTES = 25 * 1024 * 1024
MIN_W, MIN_H, MAX_PIXELS = 1920, 1080, 90_000_000
ONLINE = ("scenery", "anime", "cars", "space", "games")

# Any of these words in the tags or title rejects a photo.
BAD = re.compile(r"\b(" + "|".join(r"""
swim\w* bikinis? lingerie underwear bras? panties thong thighs?\w* cleavage breasts? boobs? big\ boobs ass butts? nude\w* naked nipples? topless
sex\w* erotic ecchi hentai suggestive nsfw seductive sensual fetish bondage latex stockings? pantyhose garter upskirt miniskirt short\ skirt skirts?
bare\ shoulders belly midriff armpits? crop\ tops? tight\ clothing legs feet barefoot lying\ on\ back spread\ legs lolis? shota yuri yaoi
gore\w* blood\w* corpses? dead death skulls? skeletons? horror zombies? demons? devil hell satan\w* torture execution violence murder suicide
guns? rifles? pistols? weapons? shotguns? smoking cigarettes? cigars? weed marijuana drugs? alcohol beer wine whisk\w* drunk nazis? swastika
berserk evangelion attack\ on\ titan tokyo\ ghoul chainsaw\ man resident\ evil dark\ souls bloodborne elden\ ring doom diablo manga quotes? typography text politic\w* trump putin isis terror\w* 18\+ adult playboy pin\-?up models? women woman girls? babes? ai\ art ai\ generated""".replace("\\ ", "\0").split()).replace("\0", " ") + r")\b", re.I)
PEOPLE = re.compile(r"\b(men|man|boys?|couples?|people|face|portraits?|long hair|short hair|\d ?girls?|\d ?boys?|hair|\w+ hair|horns|cosplay|actor|actress|celebrity|singer)\b", re.I)
ANIMALS = re.compile(r"""\b(animals?|birds?|owls?|eagles?|penguins?|puffins?|flamingos?|parrots?|ducks?|swans?|geese|cranes?|herons?|robins?|finch\w*|hummingbirds?|kingfishers?
|bears?|cubs?|fox\w*|wolf|wolves|deer|elk|moose|reindeer|caribou|bison|buffalo|horses?|pon(y|ies)|zebras?|giraffes?|elephants?|rhino\w*|hippo\w*|lions?|tigers?|leopards?|cheetahs?|jaguars?|lynx|cats?|dogs?|pupp\w*|kitten\w*
|monkeys?|macaques?|lemurs?|gorillas?|orangutans?|pandas?|koalas?|kangaroos?|sloths?|otters?|seals?|sea lions?|whales?|dolphins?|orcas?|sharks?|rays?|manta|fish\w*|octopus\w*|jellyfish|turtles?|tortoises?|frogs?|lizards?|chameleons?|snakes?|crocodiles?
|butterfl\w*|bees?|insects?|beetles?|dragonfl\w*|spiders?|squirrels?|chipmunks?|hedgehogs?|rabbits?|hares?|mouse|mice|goats?|ibex|sheep|cows?|cattle|yaks?|camels?|alpacas?|llamas?|marmots?|stoats?|badgers?|bats?|crabs?|snails?|mushrooms?|ornaments?|cookies?|cakes?|food|fruit|candles?|books?|toys?|library|museum|sculpture|statue|redpoll|wildlife|birdwatch\w*|poinsettia|closeup|close-up|macro)\b""".replace("\n", ""), re.I)
NASA_BAD = re.compile(r"\b(astronauts?|crew\w*|portraits?|people|staff|engineers?|technicians?|ceremony|conference|president|meeting|diagram|chart|graph|logo|poster|infographic|spectrum|spectra|compass|annotated|labell?ed|scale bar|side[- ]by[- ]side|comparison|mosaic of|panels?|artist.?s? (concept|rendering)|animation|mosaic|maps?|overlay|inset|x-?rays?|briefing|press|first images|infrared light curve|clean ?room|launch pad)\b", re.I)

ANIME_OK = re.compile(r"\b(landscape|scenery|clouds?|sky|night sky|mountains?|cityscape|city|field|sea|ocean|forest|nature|sunset|sunrise|water|train|building|stars|trees?|house|village|street|environment|architecture)\b", re.I)
CAR_OK = re.compile(r"\b(cars?|vehicle|supercars?|sports? cars?)\b", re.I)
GAME_OK = re.compile(r"\b(video games?|video game art|pc gaming|games? art|screen ?shot|in-game|landscape|environment|scenery|nature|sky|city)\b", re.I)

QUERIES = {
    "anime": [("010", "landscape"), ("010", "anime landscape clouds"), ("010", "Studio Ghibli landscape"), ("010", "scenery sky"), ("010", "Makoto Shinkai"), ("010", "cityscape night")],
    "cars": [("100", "car sports car"), ("100", "supercars"), ("100", "car road"), ("100", "BMW car"), ("100", "Porsche car"), ("100", "car mountains")],
    "games": [("100", "video game landscape"), ("100", "Minecraft"), ("100", "video games nature"), ("100", "The Legend of Zelda"), ("100", "Forza Horizon"), ("100", "No Man's Sky"), ("100", "Firewatch"), ("100", "Ghost of Tsushima landscape")],
}
NASA_QUERIES = ["hubble nebula", "webb nebula", "spiral galaxy hubble", "star cluster hubble", "earth from space station", "milky way", "jupiter juno", "saturn cassini", "aurora space station", "carina nebula", "spitzer nebula", "galaxy cluster"]
BING_MARKETS = ["en-US", "en-GB", "de-DE", "ja-JP", "zh-CN", "fr-FR", "en-CA", "en-IN", "es-ES", "it-IT", "pt-BR", "en-AU"]


class Offline(Exception):
    pass


def check_url(url):
    u = urllib.parse.urlsplit(url)
    if u.scheme != "https" or u.hostname not in HOSTS or u.port not in (None, 443):
        raise ValueError("Address not allowed: " + str(u.hostname))


class _Redirects(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        check_url(newurl)
        return super().redirect_request(req, fp, code, msg, headers, newurl)


_opener = urllib.request.build_opener(_Redirects)
_last = {}


def get(url, cap=MAX_BYTES, retry=True):
    check_url(url)
    host = urllib.parse.urlsplit(url).hostname
    gap = 1.5 if host == "wallhaven.cc" else 0.3          # wallhaven allows 45 API calls a minute
    wait = _last.get(host, 0) + gap - time.monotonic()
    if wait > 0:
        time.sleep(wait)
    _last[host] = time.monotonic()
    try:
        with _opener.open(urllib.request.Request(url, headers={"User-Agent": UA}), timeout=30) as r:
            if int(r.headers.get("Content-Length") or 0) > cap:
                raise ValueError("File too large")
            data = r.read(cap + 1)
    except urllib.error.HTTPError as e:
        if e.code == 429 and retry:
            time.sleep(20)
            return get(url, cap, False)
        raise ValueError("The site answered with error %d" % e.code)
    except (urllib.error.URLError, OSError) as e:
        raise Offline(str(e))
    if len(data) > cap:
        raise ValueError("File too large")
    return data


def get_json(url):
    return json.loads(get(url, 4 * 1024 * 1024))


def check_image(data, min_w=MIN_W, min_h=MIN_H, landscape=True):
    """Returns '.jpg' or '.png' when the bytes are a complete, large enough image, otherwise raises ValueError."""
    from PIL import Image
    try:
        im = Image.open(io.BytesIO(data), formats=("JPEG", "PNG"))
        w, h = im.size
        if w * h > MAX_PIXELS:
            raise ValueError("Image too large")
        im.load()
        kind = im.format
    except ValueError:
        raise
    except Exception as e:
        raise ValueError("Not a readable image: %s" % e)
    if w < min_w or h < min_h or (landscape and w < h * 1.2):
        raise ValueError("Image too small or not landscape")
    if landscape and has_bars(im):
        raise ValueError("Image has black bars")
    return ".png" if kind == "PNG" else ".jpg"


def has_bars(im):
    """True for film stills with black bars above and below a bright picture."""
    g = im.convert("L").resize((64, 72))
    rows = [max(g.crop((0, y, 64, y + 1)).tobytes()) for y in (0, 71)]
    return max(rows) < 24 and sum(g.tobytes()) / 4608 > 60


def rejected():
    """Photos already looked at and turned down."""
    try:
        with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "rejected.json"), encoding="utf-8") as f:
            return {str(n).lower() for n in json.load(f)}
    except (OSError, ValueError):
        return set()


def _bing():
    seen, ok = set(), 0
    for idx in (0, 7):
        for m in BING_MARKETS:
            try:
                j = get_json("https://www.bing.com/HPImageArchive.aspx?format=js&idx=%d&n=8&mkt=%s" % (idx, m))
            except ValueError:
                continue
            for i in j.get("images", []):
                mt = re.search(r"OHR\.([A-Za-z0-9]+)_", i.get("urlbase", ""))
                if not mt or mt[1] in seen:
                    continue
                seen.add(mt[1])
                text = " ".join([re.sub(r"([a-z])([A-Z])", r"\1 \2", mt[1]), i.get("title", ""), i.get("copyright", "").split("(©")[0]])
                if ANIMALS.search(text) or BAD.search(text) or PEOPLE.search(text):
                    continue
                yield mt[1], "https://www.bing.com" + i["urlbase"] + "_UHD.jpg", text


def _nasa():
    qs = NASA_QUERIES[:]
    random.shuffle(qs)
    for q in qs:
        j = get_json("https://images-api.nasa.gov/search?" + urllib.parse.urlencode({"q": q, "media_type": "image", "page_size": 40}))
        items = j["collection"]["items"]
        random.shuffle(items)
        n = 0
        for it in items:
            d = it["data"][0]
            text = " ".join([d.get("title", ""), " ".join(d.get("keywords") or []), (d.get("description") or "")[:600]])
            if NASA_BAD.search(text) or re.match(r"(NHQ|KSC|JSC|ARC|AFRC|MSFC|GRC|LRC|iss\d+e.*crew)", d["nasa_id"], re.I) or n >= 4:
                continue
            good = [l for l in it.get("links", []) if l["href"].lower().endswith((".jpg", ".png")) and (l.get("width") or 0) >= MIN_W
                    and (l.get("height") or 0) >= MIN_H and l["width"] >= 1.2 * l["height"] and (l.get("size") or 0) <= MAX_BYTES and l["width"] * l["height"] <= MAX_PIXELS]
            if not good:
                continue
            best = min(good, key=lambda l: abs(l["width"] - 3840))
            n += 1
            url = re.sub(r"^http:", "https:", best["href"])
            yield "nasa-" + re.sub(r"[^A-Za-z0-9_-]+", "-", d["nasa_id"])[:60], urllib.parse.quote(url, safe=":/~%"), d.get("title", "")


def tags_ok(cat, tags):
    """tags: list of names. True only when nothing is doubtful and the photo is clearly of the right kind."""
    text = " , ".join(tags)
    if len(tags) < 2 or BAD.search(text) or PEOPLE.search(text):
        return False
    return bool({"anime": ANIME_OK, "cars": CAR_OK, "games": GAME_OK}[cat].search(text))


def _wallhaven(cat):
    qs = QUERIES[cat][:]
    random.shuffle(qs)
    for c, q in qs:
        j = get_json("https://wallhaven.cc/api/v1/search?" + urllib.parse.urlencode({
            "q": q + " -women -girl -bikini", "categories": c, "purity": "100", "atleast": "1920x1080", "ratios": "16x9,16x10",
            "sorting": "favorites", "ai_art_filter": "1", "page": random.choice((1, 1, 2, 3))}))
        items = j.get("data", [])
        random.shuffle(items)
        n = 0
        for w in items:
            if n >= 3:
                break
            if w.get("purity") != "sfw" or w.get("file_size", 0) > MAX_BYTES or w.get("file_type") not in ("image/jpeg", "image/png"):
                continue
            yield "wh-" + re.sub(r"\W", "", w["id"]), w, None
            n += 1


def find(cat, have, want=6, on_photo=None, folder=None, stop=lambda: False):
    """Downloads up to `want` new photos of a type into `folder`. `have` holds lower case names to skip. Returns the new file names."""
    if cat not in ONLINE:
        raise ValueError("This type has no online source")
    os.makedirs(folder, exist_ok=True)
    got, tries = [], 0
    have = set(have) | rejected()
    src = _bing() if cat == "scenery" else _nasa() if cat == "space" else _wallhaven(cat)
    for name, url, text in src:
        if stop() or len(got) >= want or tries >= want * 8:
            break
        if name.lower() in have:
            continue
        have.add(name.lower())
        tries += 1
        try:
            if isinstance(url, dict):                    # wallhaven: read the full tag list before downloading
                w = get_json("https://wallhaven.cc/api/v1/w/" + url["id"])["data"]
                if w.get("purity") != "sfw" or any(t.get("purity") != "sfw" for t in w.get("tags", [])) or not tags_ok(cat, [t["name"] for t in w["tags"]]):
                    continue
                url, text = w["path"], ", ".join(t["name"] for t in w["tags"])
            data = get(url)
            ext = check_image(data)
        except ValueError:
            continue
        path = os.path.join(folder, name + ext)
        with open(path + ".part", "wb") as f:
            f.write(data)
        os.replace(path + ".part", path)
        got.append(name + ext)
        if on_photo:
            on_photo(name + ext, text)
    return got
