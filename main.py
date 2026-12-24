"""Island Search: a bar that drops out of Fenn's island and finds apps, files,
settings and chats, does sums, and runs small actions.

The bar is a program of its own (bar.cs, run by bar.py). This part decides
what is found and in which order, and what happens with what you choose.
Files come from the fastest index on the PC (Arke, Everything, Windows
Search), chats from the Notifications plugin when it is installed."""

import ctypes
import datetime
import json
import os
import re
import sys
import threading
import time
import urllib.parse
import urllib.request

import actions
import bar
import calc
import fenn
import finds
import link
import memtrim

for _stream in (sys.stdout, sys.stdin):
    try:
        _stream.reconfigure(encoding="utf-8")
    except (AttributeError, ValueError):
        pass

HERE = os.path.dirname(os.path.abspath(__file__))
HOME = os.path.expanduser("~").lower()
app = fenn.Plugin()

DEFAULTS = {"key": "Alt+Space", "look": "glass", "files": "auto", "web": "Google", "paste": True, "history": True, "chats": True, "clipboard": True, "quick": {}, "opened": 0,
            "key_chosen": False, "welcomed": ""}         # until you choose a shortcut yourself, a taken one is replaced by the next free one
LOOKS = ["glass", "tinted", "solid"]
WELCOME = "1"                   # the welcome window comes up once for each of these
SOURCES = [("auto", "Fastest there is"), ("arke", "Arke"), ("everything", "Everything"), ("windows", "Windows Search")]
settings = {**DEFAULTS, **app.load("settings", {})}
habits = finds.Habits(os.path.join(app.data_dir, "habits.json"))
state = {1: "", 2: ""}          # each shortcut: "" or "taken"
trouble = ""
engine = ""                     # what the last file search used


def save():
    app.save("settings", settings)


# ---------------------------------------------------------------------------
# Where Fenn's island is

FENN_CONFIG = os.path.join(os.environ.get("APPDATA", ""), "Fenn", "config.toml")
placed = None


def place_line():
    cfg = {}
    try:
        with open(FENN_CONFIG, encoding="utf-8") as f:
            for line in f:
                if line.startswith("["):
                    break           # only the keys at the top
                m = re.match(r'\s*(\w+)\s*=\s*"?([^"#\n]*)"?', line)
                if m:
                    cfg[m[1]] = m[2].strip()
    except OSError:
        pass
    monitor = cfg.get("monitor", "primary").lower().replace("_", "").replace("-", "")
    try:
        margin = max(0.0, min(64.0, float(cfg.get("margin", 0))))
    except ValueError:
        margin = 0.0
    side = cfg.get("placement", "center").lower()

    def percent(key):
        try:
            return max(40.0, min(300.0, float(cfg.get(key, 100))))
        except ValueError:
            return 100.0
    return "place|%s|%s|%g|%s|%d|%g|%g" % (side if side in ("left", "right") else "center", "cursor" if "cursor" in monitor or "follow" in monitor else "secondary" if "second" in monitor else "primary", margin,
                                           "notch" if cfg.get("shape", "pill").lower() == "notch" else "pill", cfg.get("auto_hide", "").lower() == "true", percent("notch_size"), percent("notch_length"))


@app.every(3)
def follow_fenn():
    global placed
    line = place_line()
    if line != placed:
        placed = line
        window.send(line)


# ---------------------------------------------------------------------------
# The bar

MODES = [("apps", "Applications", "ECA5"), ("files", "Files", "E8B7"), ("actions", "Actions", "E945"), ("clipboard", "Clipboard", "E77F"), ("chats", "Messages", "E8BD")]


def modes():
    return [m for m in MODES if (m[0] != "chats" or line_on()) and (m[0] != "clipboard" or settings["clipboard"])]


def line_on():
    return settings["chats"] and notes.on


def first_words():
    mods, key = bar.KEYS.get(settings["key"], (1, 0x20))
    return ["look|" + settings["look"], place_line(), "modes|" + bar.table(modes()), "hotkey|1|%d|%d" % (mods, key), chat_key(), "history|" + bar.table([[x] for x in habits.past] if settings["history"] else [])]


def chat_key():
    """Notifications' own shortcut opens the same bar, right at the messages, as long as both are there."""
    k = notes.hello.get("hotkey") if line_on() else None
    return "hotkey|2|%d|%d" % (tuple(k) if k and k != list(bar.KEYS.get(settings["key"], ())) else (0, 0))


now = {"n": 0, "mode": "", "chip": "", "text": "", "files": None, "chats": None, "sure": "", "more": "", "hwnd": ""}
apps, recent, clips, clips_state = [], [], [], ""
rates = app.load("rates", {})
rates_asked = 0


def row(key, name, sub="", right="", icon="", badge="", enter="Open", tab="", flags="", quick="", kind="row"):
    return [key, kind, name, sub, right, icon, badge, enter, tab, flags, quick]


def head(name):
    return row("h:" + name, name, kind="head", enter="")


def when(t):
    try:
        d = datetime.datetime.fromtimestamp(float(t))
    except (ValueError, OSError, OverflowError):
        return ""
    days = (datetime.date.today() - d.date()).days
    if days == 0:
        return d.strftime("%H:%M")
    if days == 1:
        return "Yesterday"
    if 0 < days < 7:
        return d.strftime("%A")
    return "%d %s" % (d.day, d.strftime("%b" if d.year == datetime.date.today().year else "%b %Y"))


def size(n):
    try:
        n = float(n)
    except ValueError:
        return ""
    for u in ("B", "KB", "MB", "GB", "TB"):
        if n < 1000 or u == "TB":
            return ("%.0f %s" if n >= 100 or u == "B" else "%.1f %s") % (n, u)
        n /= 1000.0


def app_row(a, kind="row", mark=""):
    return row("app:" + a[0] + mark, a[1], "App" if kind == "row" else "", icon="app:" + a[0], kind=kind, quick=quick_of("app:" + a[0]), flags="k" if kind == "row" and now["mode"] == "actions" else "")


def file_row(path, folder, bytes_, t, kind="row"):
    name = path.rstrip("\\").rsplit("\\", 1)[-1] or path
    where = path.rstrip("\\").rsplit("\\", 2)[-2] if path.count("\\") > 1 else path[:3]
    ext = "Folder" if folder else name.rsplit(".", 1)[-1].upper() if "." in name[1:] else "File"
    return row("file:" + path, name, "  \u00b7  ".join(x for x in (ext, size(bytes_) if bytes_ and not folder else "", where) if x), when(t) if t else "", icon="file:" + path, tab="More", flags="f", kind=kind)


def quick_of(key):
    return next((k for k, v in settings["quick"].items() if v == key), "") or next((a[5] for a in actions.ACTIONS if key == "act:" + a[0] and a[5] not in settings["quick"] and settings["quick"].get("-" + a[5]) is None), "")


def action_row(a, with_keys=False):
    k = "act:" + a[0]
    if now["sure"] == k:
        return row(k, actions.SURE[a[0]], a[1], icon="glyph:%s:%s" % (a[3], a[4]), enter="Yes")
    return row(k, a[1], a[2], icon="glyph:%s:%s" % (a[3], a[4]), enter="Run", quick=quick_of(k), flags="k" if with_keys else "")


def setting_row(s):
    return row("set:" + s[1], s[0], "Windows settings", icon="glyph:E713:" + actions.GREY, enter="Open")


def chat_row(c):
    return row("chat:" + c["key"], c["name"], c["sub"], c["time"], "face:" + c["img"] if c["img"] else "", "net:" + c["net"], "Open", "Message" if c["can"] else "", "p" + ("u" if c["unread"] else ""))


def clip_row(c):
    i, kind, text, t = c
    line = " ".join(text.split())
    if kind == "files":
        names = [p.rsplit("\\", 1)[-1] for p in text.split("\n") if p]
        line, icon = ", ".join(names), "file:" + text.split("\n")[0]
    else:
        icon = "clip:" + i if kind == "picture" else "glyph:E71B:" + actions.BLUE if re.match(r"https?://\S+$", line) else "glyph:E8A5:" + actions.GREY
    what = {"files": "Files" if "\n" in text else "File", "picture": "Picture", "text": "Link" if "E71B" in icon else "Text"}[kind]
    ago = max(0, time.time() - float(t))
    said = "just now" if ago < 60 else "%d min ago" % (ago // 60) if ago < 3600 else when(t)
    return row("clip:" + i, (line or "Picture")[:200], what + "  \u00b7  Copied " + said, icon=icon, enter="Paste" if settings["paste"] else "Copy")


def actions_now():
    return [a for a in actions.ACTIONS if a[0] != "message" or line_on()]


def find_apps(q, toks, limit):
    hits = []
    for a in apps:
        s = finds.fit(a[2], q, toks)
        if s:
            hits.append((s + habits.bonus("app:" + a[0], q) - (6 if a[3] == "Windows tools" else 0), a))
    hits.sort(key=lambda h: (-h[0], h[1][2]))
    return hits[:limit]


def find_actions(q, toks, limit):
    hits = []
    for a in actions_now():
        k = "act:" + a[0]
        s = 99 if quick_of(k) == q else finds.fit(finds.fold(a[1]), q, toks, a[6])
        if s:
            hits.append((s + habits.bonus(k, q) - (0 if s == 99 else 4), a))
    hits.sort(key=lambda h: -h[0])
    return hits[:limit]


def find_settings(q, toks, limit):
    hits = [(finds.fit(finds.fold(s[0]), q, toks, s[2]) - 5 + habits.bonus("set:" + s[1], q), s) for s in actions.SETTINGS]
    hits = sorted((h for h in hits if h[0] > 12 and finds.fit(finds.fold(h[1][0]), q, toks, h[1][2])), key=lambda h: -h[0])
    return hits[:limit]


SITE = re.compile(r"(?:https?://)?(?:[\w-]+\.)+[a-z]{2,12}(?::\d+)?(?:/\S*)?", re.I)


def web_rows(text):
    t, out = text.strip(), []
    if SITE.fullmatch(t) and not re.search(r"\.(exe|txt|pdf|png|jpe?g|docx?|zip|py|js|json|md|toml|log|dll|mp[34])$", t, re.I) or re.match(r"https?://\S+$", t):
        out.append(row("url:" + (t if "://" in t else "https://" + t), "Open " + t, "Website", icon="glyph:E774:" + actions.BLUE, enter="Open"))
    out.append(row("web:" + t, "Search for \u201c%s\u201d" % t, settings["web"], icon="glyph:E721:" + actions.BLUE, enter="Search"))
    return out


CHIPS = {"": [("apps", "Apps"), ("files", "Files"), ("folders", "Folders"), ("chats", "Messages"), ("actions", "Actions"), ("settings", "Settings"), ("pdf", "PDFs"), ("images", "Images"), ("documents", "Documents"), ("web", "Web")],
         "files": [(k, v[0]) for k, v in finds.FILE_KINDS.items()]}


def chips():
    m, t = now["mode"], now["text"]
    if m == "apps":
        return [(k, k) for k, _ in finds.KINDS if sum(a[3] == k for a in apps) > 1]
    if m == "chats":
        return [("unread", "Unread")] + [(x, x) for x in notes.hello.get("nets") or []]
    if m == "clipboard":
        return [("text", "Text"), ("link", "Links"), ("picture", "Pictures"), ("files", "Files")]
    if m == "":
        return [c for c in CHIPS[""] if c[0] != "chats" or line_on()] if t.strip() else []
    return CHIPS.get(m, [])


def send_chips():
    line = "chips|" + bar.table(chips())
    if line != now.get("chips"):
        now["chips"] = line
        window.send(line)


def slash(text):
    """"/pdf invoice": only that kind. -> (kind or None, the rest, kinds that could be meant)"""
    if not text.startswith("/"):
        return None, text, []
    word, _, rest = text[1:].partition(" ")
    w = finds.fold(word)
    could = [(k, v[0]) for k, v in list(finds.FILE_KINDS.items()) + [("apps", ("Apps",)), ("settings", ("Settings",))] if finds.fold(v[0]).startswith(w) or k.startswith(w)]
    if " " in text and could:
        return could[0][0], rest, []
    return None, "", could


def on_question(n, mode, chip, text):
    now.update(n=n, mode=mode, chip=chip, text=text, files=None, chats=None, sure="", more="")
    send_chips()
    ask_for_more()
    answer()


def ask_for_more():
    """What takes a moment: files and chats. The rest is shown meanwhile."""
    kind, text, could = slash(now["text"])
    chip = kind or now["chip"]
    t, n, mode = text.strip(), now["n"], now["mode"]
    want = mode == "files" and (t or chip) or mode == "" and (len(t) > 1 and chip in ("", "files", "folders") or chip in finds.FILE_KINDS and (t or chip not in ("folders",)))
    if want and not could:
        ends = (finds.FILE_KINDS.get(chip) or ("", None))[1] or ""
        window.send("files|%d|%s|%s|%s|%s|%d" % (n, settings["files"], bar.e64(t), bar.e64(ends), "folder" if chip == "folders" else "", 90 if mode == "files" or chip else 60))
    else:
        now["files"] = []
    if line_on() and (mode == "chats" or mode == "" and (t and chip in ("", "chats") or chip == "chats")):
        threading.Thread(target=get_chats, args=(n, t, chip if mode == "chats" else "", 40 if mode == "chats" or chip == "chats" else 5), daemon=True).start()
    else:
        now["chats"] = []


def get_chats(n, text, only, limit):
    r = notes.ask(do="search", text=text, only=only, limit=limit) or {}
    app._inbox.put({"type": "chats", "n": n, "rows": r.get("rows") or []})
    miss = [c["key"] for c in r.get("rows") or [] if not c["img"]][:12]
    for wait in (0.5, 1.5):         # pictures that weren't at hand yet
        if not miss or now["n"] != n:
            return
        time.sleep(wait)
        got = (notes.ask(do="faces", keys=miss) or {}).get("faces") or {}
        for k, path in got.items():
            window.send("img|%s|%s" % (bar.e64("chat:" + k), bar.e64("face:" + path)))
            miss.remove(k)


def answer():
    rows, after, none = compose()
    window.send("rows|%d|%s|%s|%s" % (now["n"], bar.e64(after), bar.e64(none), bar.table(rows)))


def compose():
    """The panel's lines, what is shown behind the typed words, and what to say when there is nothing."""
    mode, chip = now["mode"], now["chip"]
    kind, text, could = slash(now["text"])
    if could or kind is None and now["text"].startswith("/"):
        return [row("kind:" + k, v, "Only this kind", icon="glyph:E71C:" + actions.GREY, enter="Choose") for k, v in could], could[0][1] if could else "", "No kind of that name"
    chip = kind or chip
    q = finds.fold(text)
    toks = finds.words(q) or ([q] if q else [])
    if now["more"]:
        return more_rows(now["more"]), "", ""
    if mode == "apps":
        return apps_panel(q, toks, chip)
    if mode == "files":
        return files_panel(q, chip)
    if mode == "actions":
        return actions_panel(q, toks)
    if mode == "clipboard":
        return clips_panel(q, chip)
    if mode == "chats":
        c = now["chats"]
        return [chat_row(x) for x in c or []], "", "" if c is None else "Nothing unread" if chip == "unread" and not q else "No chats found"
    if not q and not chip:
        return (tips() if settings["opened"] <= 1 else []), "", ""
    return everything(q, toks, chip, text)


def tips():
    G = actions
    return [head("Good to know"),
            row("tip:1", "Type anything", "Apps, files, settings, chats, sums like 15% of 85, or 5 miles in km", icon="glyph:E721:" + G.BLUE, enter="", flags="x"),
            row("tip:2", "The round buttons", "Ctrl+1 apps, Ctrl+2 files, Ctrl+3 actions, Ctrl+4 clipboard" + (", Ctrl+5 messages" if line_on() else ""), icon="glyph:ECA5:" + G.PURPLE, enter="", flags="x"),
            row("tip:3", "Look into a file", "Choose it with the arrows and press Space. Tab has more, Ctrl+Enter shows its folder", icon="glyph:E890:" + G.GREEN, enter="", flags="x"),
            row("tip:4", "Only one kind", "/pdf, /images, /folders, then what you look for", icon="glyph:E71C:" + G.ORANGE, enter="", flags="x")]


def apps_panel(q, toks, chip):
    pool = [a for a in apps if not chip or a[3] == chip]
    if q:
        hits = [a for s, a in find_apps(q, toks, 60) if not chip or a[3] == chip]
        return [app_row(a, "tile") for a in hits], hits[0][1] if hits and hits[0][2] != q else "", "No app of that name"
    by = {a[0]: a for a in pool}
    often = [by[k[4:]] for k in habits.most("app:", 40) if k[4:] in by][:7]
    rows = [head("Often used")] + [app_row(a, "tile", "#o") for a in often] + [head("All apps")] if len(often) > 2 and not chip else []
    return rows + [app_row(a, "tile") for a in pool], "", "No apps yet"


def ranked(q, limit):
    lately = {r[0].lower(): float(r[2] or 0) for r in recent}
    return finds.rank_files(now["files"] or [], q, habits, lately, HOME, limit)


def files_panel(q, chip):
    if not q and not chip:
        return [head("Lately")] + [file_row(p, d == "1", "", t, "ftile") for p, d, t in recent[:40]] if recent else [], "", "Type the name of a file"
    if now["files"] is None:
        return [], "", ""
    f = ranked(q, 60)
    rows = [file_row(p, d, s, t, "ftile" if chip in ("images", "videos") else "row") for _, p, d, s, t in f]
    return rows, rows[0][2] if rows and q and finds.fold(rows[0][2]) != q else "", "No files found"


def actions_panel(q, toks):
    if q:
        hits = [action_row(a, True) for _, a in find_actions(q, toks, 20)] + [app_row(a) for _, a in find_apps(q, toks, 6)]
        return hits, hits[0][2] if hits else "", "No action of that name"
    used = [k[4:] for k in habits.most("act:", 5)]
    top = [actions.BY_ID[i] for i in used if i in actions.BY_ID and (i != "message" or line_on())] or actions_now()[:5]
    return [head("Suggestions")] + [action_row(a, True) for a in top] + [head("All actions")] + [action_row(a, True) for a in actions_now() if a not in top], "", ""


def clips_panel(q, chip):
    if clips_state == "off":
        return [row("set:clipboard", "Switch on the clipboard history", "Windows keeps it, this only shows it. Opens Windows\u2019 settings", icon="glyph:E77F:" + actions.GREY)], "", ""
    c = [x for x in clips if (not q or all(t in finds.fold(x[2]) for t in q.split())) and (not chip or x[1] == chip or chip == "link" and x[1] == "text" and re.match(r"\s*https?://\S+\s*$", x[2]))]
    return [clip_row(x) for x in c], "", "" if clips_state == "" else "Nothing copied" + (" with these words" if q else " yet")


def money():
    return rates.get("rates") if rates.get("rates") and time.time() - rates.get("at", 0) < 5 * 86400 else None


def sums(text):
    c = calc.calculate(text)
    if not c:
        c = calc.convert(text, money(), home_money())
        if c == "rates" or c and re.search(r"\b[A-Z]{3}$", c[1]) and time.time() - rates.get("at", 0) > 20 * 3600:
            get_rates()
        if c == "rates":
            return None
    return c


def home_money():
    b = ctypes.create_unicode_buffer(8)
    try:
        ctypes.windll.kernel32.GetLocaleInfoEx(None, 0x15, b, 8)      # the currency of this PC's region
    except (OSError, AttributeError):
        pass
    return b.value if re.fullmatch(r"[A-Z]{3}", b.value or "") else "EUR"


def get_rates():
    """The day's exchange rates, when a currency is asked for. Only the list is fetched, never what was typed."""
    global rates_asked
    if time.time() - rates_asked < 60:
        return
    rates_asked = time.time()

    def go():
        try:
            with urllib.request.urlopen(urllib.request.Request("https://api.frankfurter.dev/v1/latest?base=EUR", headers={"User-Agent": "python"}), timeout=8) as r:
                d = json.loads(r.read(1 << 20).decode("utf-8"))
            app._inbox.put({"type": "rates", "rates": {k: float(v) for k, v in d["rates"].items()}, "day": str(d.get("date") or "")})
        except (OSError, ValueError, KeyError, TypeError):
            pass
    threading.Thread(target=go, daemon=True).start()


def everything(q, toks, chip, text):
    t = text.strip()
    if chip == "web":
        return web_rows(t) if t else [], "", "Type what to search for"
    if chip == "apps":
        return [app_row(a) for _, a in find_apps(q, toks, 40)] if q else [app_row(a) for a in apps], "", "No app of that name"
    if chip == "actions":
        return [action_row(a) for _, a in find_actions(q, toks, 30)] if q else [action_row(a) for a in actions_now()], "", "No action of that name"
    if chip == "settings":
        return [setting_row(s) for _, s in find_settings(q, toks, 40)] if q else [setting_row(s) for s in actions.SETTINGS], "", "No setting of that name"
    if chip == "chats":
        return [chat_row(c) for c in now["chats"] or []], "", "" if now["chats"] is None else "No chats found"
    if chip:
        rows = [file_row(p, d, s, w) for _, p, d, s, w in ranked(q, 60)]
        return rows, "", "" if now["files"] is None else "No files found"

    rows, after = [], ""
    c = sums(t)
    if c:
        rows.append(row("sum:" + calc.plain(c[1]), c[1], c[0], kind="card", enter="Copy"))
        after = "=  " + c[1]
    if re.search(r"\b[A-Z]{3}$", c[1]) if c else False:
        rows[0][3] += "  \u00b7  rates of " + (rates.get("day") or "today")
    A, X, S = find_apps(q, toks, 5), find_actions(q, toks, 3), find_settings(q, toks, 4)
    if len(q) < 3:
        S = [s for s in S if s[0] > 70][:2]
    M = now["chats"] or []
    F = ranked(q, 8)
    # The best of all first, on its own; then each kind under its name, the better kinds first.
    M_ = [(chat_fit(m, q, toks) + 1, m) for m in M]
    best = sorted([(s + 6, "app", a) for s, a in A[:1]] + [(s, "act", a) for s, a in X[:1]] + [(s, "set", s_) for s, s_ in S[:1]] + [(s, "chat", m) for s, m in M_[:1]] + [(f[0] - 20, "file", f) for f in F[:1]], key=lambda b: -b[0])
    make = {"app": app_row, "act": action_row, "set": setting_row, "chat": chat_row, "file": lambda f: file_row(*f[1:])}
    done = None
    webby = web_rows(t)
    if best and best[0][0] > 34:
        done = make[best[0][1]](best[0][2])
        if len(webby) == 2:
            rows.append(webby.pop(0))
        rows.append(done)
        if not after and finds.fold(done[2]) != q:
            after = done[2]
    elif len(webby) == 2:
        rows.append(webby.pop(0))
    parts = [("Apps", [app_row(a) for s, a in A if s > 34], A[0][0] + 6 if A else 0), ("Messages", [chat_row(m) for m in M], M_[0][0] if M_ else 0), ("Actions", [action_row(a) for _, a in X], X[0][0] if X else 0),
             ("Settings", [setting_row(s) for _, s in S], S[0][0] if S else 0), ("Files", [file_row(*f[1:]) for f in F], (F[0][0] - 20) if F else 0)]
    for name, lines, _ in sorted(parts, key=lambda p: -p[2]):
        lines = [x for x in lines if not done or x[0] != done[0]]
        if lines:
            rows += [head(name)] + lines
    rows += ([head("Web")] if rows else []) + webby
    return rows, after, ""


def chat_fit(m, q, toks):
    return finds.fit(finds.fold(m["name"]), q, toks) or 45


def more_rows(path):
    """Tab on a file: what else can be done with it."""
    name, D = path.rstrip("\\").rsplit("\\", 1)[-1], os.path.isdir(path)
    G = actions
    r = [row("file:" + path, name, path, icon="file:" + path, flags="f")]
    r += [row("do:reveal", "Show in Folder", "", icon="glyph:E8B7:" + G.YELLOW, enter="Do it"), row("do:path", "Copy Path", "", icon="glyph:E8C8:" + G.BLUE, enter="Do it"), row("do:copy", "Copy File" if not D else "Copy Folder", "", icon="glyph:E8C8:" + G.GREEN, enter="Do it")]
    if not D:
        r.append(row("do:with", "Open With\u2026", "", icon="glyph:E7AC:" + G.PURPLE, enter="Do it"))
    else:
        r.append(row("do:terminal", "Open in Terminal", "", icon="glyph:E756:" + G.DARK, enter="Do it"))
    return r


# ---------------------------------------------------------------------------
# What happens with what you choose

def start(what, with_="", where=""):
    window.send("start|%s|%s|%s" % (bar.e64(what), bar.e64(with_), bar.e64(where)))


def note(ok, text, ms=900):
    window.send("note|%s|%s|%d" % ("ok" if ok else "no", bar.e64(text), ms if ok else max(ms, 2200)))


def took(key):
    if settings["history"]:
        habits.took(key, now["text"] if not now["text"].startswith("/") else "")
        window.send("history|" + bar.table([[x] for x in habits.past]))


def search_web(text):
    start(actions.ENGINES[settings["web"]] + urllib.parse.quote_plus(text.strip()))
    window.send("close")


def on_go(key, how):
    kind, _, what = key.partition(":")
    if how == "copy":
        text = {"sum": what, "file": what, "url": what, "web": what}.get(kind)
        if kind == "clip":
            window.send("clip|%s|0" % bar.e64(what))
        elif text:
            window.send("copy|" + bar.e64(text))
        if text or kind == "clip":
            note(True, "Copied")
        return
    if how == "delete":
        if kind == "clip":
            window.send("dropclip|" + bar.e64(what))
            clips[:] = [c for c in clips if c[0] != what]
            answer()
        return
    if kind == "app":
        what = what[:-2] if what.endswith("#o") else what
        took("app:" + what)
        start("shell:AppsFolder\\" + what)
        window.send("close")
    elif kind == "file":
        took(key)
        window.send("reveal|" + bar.e64(what)) if how == "ctrl" else start("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + what) if how == "shift" else start(what)
        window.send("close")
    elif kind == "do":
        do_file(what, now["more"])
    elif kind == "set":
        took(key)
        start("ms-settings:" + what)
        window.send("close")
    elif kind == "act":
        run_action(what)
    elif kind == "sum":
        window.send("copy|" + bar.e64(what))
        note(True, "Copied  " + what)
    elif kind == "web":
        took("web:")
        search_web(what)
    elif kind == "url":
        took(key)
        start(what)
        window.send("close")
    elif kind == "clip":
        window.send("clip|%s|%d" % (bar.e64(what), 1 if settings["paste"] else 0))
        if not settings["paste"]:
            note(True, "Copied. Paste it with Ctrl+V")
    elif kind == "chat":
        took(key)
        threading.Thread(target=lambda: notes.ask(do="open", key=what, other=how == "shift"), daemon=True).start()
        window.send("close")
    elif kind == "kind":
        window.send("text|" + bar.e64("/" + what + " "))


def do_file(what, path):
    if what == "path":
        window.send("copy|" + bar.e64(path))
        note(True, "Path copied")
    elif what == "copy":
        window.send("copyfile|" + bar.e64(path))
        note(True, "Copied. Paste it with Ctrl+V")
    else:
        took("file:" + path)
        window.send("reveal|" + bar.e64(path)) if what == "reveal" else start("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + path) if what == "with" else start("wt.exe", '-d "%s"' % path.rstrip("\\"))
        window.send("close")


def on_tab(key):
    kind, _, what = key.partition(":")
    if kind == "file":
        now["more"] = what
        answer()
    elif kind == "chat":
        c = next((x for x in now["chats"] or [] if x["key"] == what), None)
        if c:
            people[c["key"]] = c
            open_form("message", {"who": (c["name"], c["key"])}, "net:" + c["net"])


def open_form(i, values=None, sign=None):
    a = actions.BY_ID[i]
    spec = []
    for p in actions.form(a[7]):
        v = (values or {}).get(p[3], ("", "")) if p[0] == "f" else None
        spec.append(["w", p[1]] if p[0] == "w" else ["f", p[1], p[2], v[0], v[1]])
    window.send("form|%s|%s|%s" % (i, bar.e64(sign or "glyph:%s:%s" % (a[3], a[4])), bar.table(spec)))


def run_action(i):
    a = actions.BY_ID.get(i)
    if not a:
        return
    if a[7]:
        took("act:" + i)
        open_form(i)
        return
    if i in actions.SURE and now["sure"] != "act:" + i:
        now["sure"] = "act:" + i
        answer()
        return
    if i not in actions.SURE:
        took("act:" + i)
    now["sure"] = ""
    if i in actions.PRESSES:
        window.send("close")
        threading.Timer(0.35, lambda: window.send("press|" + actions.PRESSES[i])).start()
    elif i in actions.STARTS:
        window.send("close")
        start(*actions.STARTS[i])
    elif i == "notes":
        start(notes_file(True))
        window.send("close")
    elif i == "dark":
        note(True, "Light mode" if switch_dark() else "Dark mode")
    elif i == "bin":
        r = ctypes.windll.shell32.SHEmptyRecycleBinW(None, None, 7)
        note(True, "The recycle bin is empty") if r in (0, -2147418113) else note(False, "Windows couldn\u2019t empty it")


def switch_dark():
    """Apps and Windows itself, like the switch in Windows' settings. -> is it light now?"""
    import winreg
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", 0, winreg.KEY_READ | winreg.KEY_WRITE) as k:
        try:
            light = not winreg.QueryValueEx(k, "AppsUseLightTheme")[0]
        except OSError:
            light = False
        for n in ("AppsUseLightTheme", "SystemUsesLightTheme"):
            winreg.SetValueEx(k, n, 0, winreg.REG_DWORD, int(light))
    threading.Thread(target=lambda: ctypes.windll.user32.SendMessageTimeoutW(0xFFFF, 0x1A, 0, ctypes.c_wchar_p("ImmersiveColorSet"), 2, 400, None), daemon=True).start()
    return light


def notes_file(make=False):
    b = ctypes.create_unicode_buffer(300)
    ctypes.windll.shell32.SHGetFolderPathW(None, 5, None, 0, b)
    path = os.path.join(b.value or os.path.expanduser("~"), "Quick notes.txt")
    if make and not os.path.exists(path):
        open(path, "a", encoding="utf-8").close()
    return path


# ---- actions with something to fill in

SPAN = re.compile(r"(\d+(?:[.,]\d+)?)\s*(hours?|hrs?|h|hod\w*|minutes?|mins?|m|seconds?|secs?|s|sek\w*)?(?![a-z])", re.I)


def span(text):
    """"1h 30m tea" -> (5400, "tea"). A bare number is minutes."""
    total = 0.0
    for n, u in SPAN.findall(text):
        u = u.lower()
        total += float(n.replace(",", ".")) * (3600 if u.startswith("h") else 1 if u.startswith("s") else 60)
    return int(total), " ".join(SPAN.sub(" ", text).replace("for", " ").split())


def long(s):
    h, m, s = int(s) // 3600, int(s) % 3600 // 60, int(s) % 60
    return " ".join(x for x in ("%d h" % h if h else "", "%d min" % m if m else "", "%d s" % s if s else "") if x) or "0 s"


def on_form(n, i, at, values, keys):
    """A field changed: who it could be for, or what Enter will do."""
    fields = actions.names(actions.BY_ID[i][7])
    v = dict(zip(fields, values))
    rows, none = [], ""
    a = actions.BY_ID[i]
    icon = "glyph:%s:%s" % (a[3], a[4])
    now.update(n=n)
    full = all(x.strip() or f in ("about", "from") for f, x in v.items())
    if i == "message":
        k = keys[fields.index("who")]
        if at == fields.index("who") and not k:
            threading.Thread(target=get_people, args=(n, v["who"]), daemon=True).start()
            return
        c = people.get(k)
        rows = [row("run", v["who"] or "Nobody yet", "Send with " + c["net"] if c and v["message"].strip() else "Write a message first" if c else "Then Tab, and a name", icon="face:" + c["img"] if c and c["img"] else "", badge="net:" + c["net"] if c else "", enter="Send" if full and k else "", flags="p" if c else "p")]
    elif i == "timer":
        s, name = span(v["time"])
        if v["time"].strip():
            rows = [row("run", "Ring in " + long(s) if s else "How long?", name or "Until " + time.strftime("%H:%M", time.localtime(time.time() + s)) if s else "Like 10 minutes, 1h 30m, or 5 min tea", icon=icon, enter="Start" if s else "")]
        else:
            rows = [row("fill:%d" % m, "%d minutes" % m, "", icon=icon, enter="Choose") for m in (5, 10, 15, 30)]
    elif i == "translate" and at == 1:
        q = finds.fold(v["to"])
        rows = [row("fill:" + x, x.capitalize(), "", icon=icon, enter="Choose") for x in actions.LANGUAGES if x.startswith(q) and x != q][:6] or [row("run", a[1], a[2], icon=icon, enter="Run" if full else "")]
    else:
        rows = [row("run", a[1], a[2] if i != "note" else "Goes into \u201cQuick notes\u201d in your documents", icon=icon, enter="Run" if full else "")]
    window.send("rows|%d|%s|%s|%s" % (n, "", bar.e64(none), bar.table(rows)))


people = {}


def get_people(n, text):
    r = (notes.ask(do="search", text=text, only="", limit=8, people=True) or {}).get("rows") or []
    for c in r:
        people[c["key"]] = c
    rows = [row("take:" + c["key"], c["name"], c["net"], "", "face:" + c["img"] if c["img"] else "", "net:" + c["net"], "Choose", "", "p") for c in r]
    window.send("rows|%d|%s|%s|%s" % (n, "", bar.e64("Nobody by that name"), bar.table(rows)))


def on_run(i, values, keys):
    v = {k: x.strip() for k, x in zip(actions.names(actions.BY_ID[i][7]), values)}
    if i == "message":
        def go():
            r = notes.ask(wait=75, do="send", key=keys[1], text=v["message"], before=now["hwnd"])
            note(bool(r and r.get("ok")), (r.get("note") or "Sent to " + v["who"]) if r else "No answer from Notifications. Look in the chat before you send it again")
        window.send("note|wait|%s|0" % bar.e64("Sending\u2026"))
        threading.Thread(target=go, daemon=True).start()
    elif i == "timer":
        s, name = span(v["time"])
        if 0 < s <= 7 * 86400:
            set_timer(s, name)
            note(True, "Rings in " + long(s))
        else:
            note(False, "Say how long, like 10 minutes")
    elif i == "note":
        try:
            with open(notes_file(), "a", encoding="utf-8") as f:
                f.write(time.strftime("%Y-%m-%d %H:%M  ") + v["note"] + "\n")
            note(True, "Written down")
        except OSError:
            note(False, "The note couldn\u2019t be saved")
    else:
        start(actions.web_action(i, v))
        window.send("close")


timers = [tuple(t) for t in app.load("timers", []) if t[0] > time.time() - 3600]         # (when it rings, its name, how long)


def set_timer(s, name):
    timers.append((time.time() + s, name, s))
    timers.sort()
    app.save("timers", timers)
    draw()


@app.every(1)
def tick():
    ring = [t for t in timers if t[0] <= time.time()] if window.proc or not timers else []
    if ring:
        timers[:] = [t for t in timers if t not in ring]
        app.save("timers", timers)
        window.send("alarm|" + bar.e64("\u23f0  " + (ring[0][1].capitalize() or "Your %s are over" % long(ring[0][2]))))
        threading.Thread(target=sound, daemon=True).start()
    if timers or ring:
        draw()


def sound():
    import winsound
    f = os.path.join(os.environ.get("WINDIR", r"C:\Windows"), "Media", "Alarm01.wav")
    try:
        winsound.PlaySound(f, winsound.SND_FILENAME | winsound.SND_ASYNC)
        time.sleep(9)
        winsound.PlaySound(None, 0)
    except RuntimeError:
        pass


# ---------------------------------------------------------------------------
# What the bar says

@app.on_message("bar")
def on_bar(msg):
    global apps, recent, clips, clips_state, trouble, engine, ready
    f = msg["line"].split("|")
    d = bar.d64
    split = lambda s: [r.split(bar.FS) for r in d(s).split(bar.RS) if r]
    if f[0] == "q":
        on_question(int(f[1]), f[2], d(f[3]), d(f[4]))
    elif f[0] == "found":
        engine = f[2]
        if int(f[1]) == now["n"]:
            now["files"] = split(f[4])
            answer()
    elif f[0] == "go":
        on_go(d(f[1]), f[2])
    elif f[0] == "tab":
        on_tab(d(f[1]))
    elif f[0] == "web":
        took("web:")
        search_web(d(f[1]))
    elif f[0] == "open":
        settings["opened"] = settings["opened"] + 1
        if settings["opened"] < 5:
            save()
        now["hwnd"] = f[2]
        for x in ["apps"] * (time.monotonic() - looked["apps"] > 300) + ["recent"] + ["clips"] * bool(settings["clipboard"]):
            window.send(x)
        if notes.on:
            threading.Thread(target=lambda: notes.ask(do="opened"), daemon=True).start()
    elif f[0] == "apps":
        looked["apps"] = time.monotonic()
        apps = finds.clean_apps(split(f[1]))
        if now["mode"] == "apps":
            send_chips()
            answer()
    elif f[0] == "recent":
        recent = [r for r in split(f[1]) if len(r) == 3]
        if now["mode"] == "files" and not now["text"]:
            answer()
    elif f[0] == "clips":
        clips_state = f[1]
        if f[1] == "ok":
            clips = [c for c in split(f[2]) if len(c) == 4]
        if now["mode"] == "clipboard":
            answer()
    elif f[0] == "fq":
        on_form(int(f[1]), f[2], int(f[3]), d(f[4]).split(bar.FS), d(f[5]).split(bar.FS))
    elif f[0] == "run":
        on_run(f[1], d(f[2]).split(bar.FS), d(f[3]).split(bar.FS))
    elif f[0] == "quick":
        set_quick(d(f[1]), f[2])
    elif f[0] == "w":
        on_welcome(f[1], f[2] if len(f) > 2 else "")
    elif f[0] == "hotkey":
        state[int(f[1])] = "taken" if f[2] == "taken" else ""
        if f[1] == "1":
            window.send("wkey|%s|%d" % (settings["key"], f[2] == "taken"))
        if f[1] == "1" and f[2] == "taken" and not settings["key_chosen"]:
            threading.Timer(1.5, lambda: app._inbox.put({"type": "next_key", "tried": settings["key"]})).start()
        if f[1] == "2" and f[2] == "taken" and line_on():       # Notifications is still letting go of it
            threading.Timer(1.0, lambda: app._inbox.put({"type": "again"})).start()
        if f[2] == "taken" and (f[1] == "1" or not told_taken):
            told_taken.append(1) if f[1] == "2" else None
            app.log("shortcut %s is taken by another program" % (settings["key"] if f[1] == "1" else "of Notifications"), "warn")
        draw()
    elif f[0] == "ready":
        ready = True
        window.send("apps")
        window.send("recent")
    elif f[0] == "failed":
        trouble = d(f[1])
        app.log("search bar: " + trouble, "error")
        draw()
    elif f[0] == "error":
        app.log("search bar: " + msg["line"][6:][:400], "warn")


looked = {"apps": -1e9}
key_tries = {}


told_taken = []


@app.on_message("again")
def on_again(msg):
    if state[2] == "taken" and line_on():
        window.send(chat_key())


@app.on_message("next_key")
def on_next_key(msg):
    """The shortcut is taken. Once more (the bar from before may still have had it), then the next one."""
    k = msg["tried"]
    if settings["key_chosen"] or k != settings["key"]:
        return
    key_tries[k] = key_tries.get(k, 0) + 1
    if key_tries[k] > 1:
        free = [x for x in ("Alt+Space", "Alt+Q", "Ctrl+Shift+Space", "Alt+F") if x not in key_tries]
        if not free:
            return
        settings["key"] = free[0]
        save()
        app.log("shortcut is %s now" % free[0])
    window.send("hotkey|1|%d|%d" % bar.KEYS[settings["key"]])
    draw()


def set_quick(key, letters):
    """Two letters that find it at once. The same letters somewhere else are taken away there."""
    q = settings["quick"]
    old = quick_of(key)
    for k in [k for k, v in q.items() if v == key]:
        del q[k]
    if old and old != letters and key.startswith("act:") and actions.BY_ID[key[4:]][5] == old:
        q["-" + old] = key
    if letters:
        q[letters] = key
        q.pop("-" + letters, None)
    save()
    answer()


@app.on_message("chats")
def on_chats(msg):
    if msg["n"] == now["n"]:
        now["chats"] = msg["rows"]
        answer()


@app.on_message("rates")
def on_rates(msg):
    rates.update(rates=msg["rates"], at=time.time(), day=msg["day"])
    app.save("rates", rates)
    if now["mode"] == "":
        answer()


@app.on_message("notes")
def on_notes(msg):
    """Notifications came or went, or its networks or shortcut changed."""
    window.send("modes|" + bar.table(modes()))
    window.send(chat_key())
    window.send("wnotes|%s|%s" % notes_state())
    draw()


def notes_state():
    """For the welcome window: is Notifications there, and its shortcut's name."""
    k = list(notes.hello.get("hotkey") or [0, 0])
    name = next((n for n, v in NOTE_KEYS.items() if list(v) == k), "")
    return ("on" if notes.on else "old" if os.path.isfile(os.path.join(os.path.dirname(HERE), "notifications", "plugin.toml")) else "no"), name


notes = link.Link(lambda on: app._inbox.put({"type": "notes"}))
window = bar.Window(app.data_dir, lambda line: app._inbox.put({"type": "bar", "line": line}))


# ---------------------------------------------------------------------------
# The welcome window

NOTE_KEYS = {**bar.KEYS, "Alt+S": (1, 0x53), "Alt+C": (1, 0x43)}        # the shortcuts Notifications offers
NOTES_PAGE = "https://github.com/lucaslapos8-cloud/fenn-notifications"
welcome_shown = False
ready = False                   # the window program is up


def show_welcome():
    lists = lambda l: bar.e64(bar.RS.join(l))
    flag = lambda k: "1" if settings[k] else "0"
    window.send("|".join(("welcome", "1" if app.dark else "0", settings["look"], settings["key"], lists(bar.KEYS), "1" if state[1] == "taken" else "0",
                          lists(x[1] for x in SOURCES), str([x[0] for x in SOURCES].index(settings["files"]) if settings["files"] in dict(SOURCES) else 0),
                          lists(actions.ENGINES), str(list(actions.ENGINES).index(settings["web"]) if settings["web"] in actions.ENGINES else 0),
                          flag("clipboard"), flag("paste"), flag("history"), flag("chats")) + notes_state()))


def busy_screen():
    """True while a game, a film or a presentation is full screen."""
    n = ctypes.c_int(0)
    try:
        ctypes.windll.shell32.SHQueryUserNotificationState(ctypes.byref(n))
    except (OSError, AttributeError):
        return False
    return n.value in (2, 3, 4)


@app.every(3)
def welcome_soon():
    """Once after the installation, when nobody is in the middle of a game or a film."""
    global welcome_shown
    if settings["welcomed"] != WELCOME and not welcome_shown and window.proc and ready and not busy_screen():
        welcome_shown = True
        show_welcome()


@app.on("show_welcome")
def on_show_welcome(e):
    show_welcome()


def on_welcome(what, value):
    """A choice made there: the same as on the page."""
    if what == "look" and value in LOOKS:
        choose("look", value)
    elif what == "key" and value in bar.KEYS:
        choose("key", value)
    elif what == "files" and value.isdigit() and int(value) < len(SOURCES):
        choose("files", SOURCES[int(value)][0])
    elif what == "web" and value.isdigit() and int(value) < len(actions.ENGINES):
        choose("web", list(actions.ENGINES)[int(value)])
    elif what in SWITCHES:
        settings[what] = value == "1"
        save()
        SWITCHES[what]()
        draw()
    elif what == "getnotes":
        app.open(NOTES_PAGE)
    elif what == "try":
        window.send("open|")
    elif what == "done" and settings["welcomed"] != WELCOME:
        settings["welcomed"] = WELCOME
        save()


# ---------------------------------------------------------------------------
# Fenn: the tile and the page

def tile_view():
    if timers:
        left = max(0, int(timers[0][0] - time.time()))
        return fenn.row([fenn.icon("timer", size=22, color="accent"), fenn.column([fenn.text(timers[0][1].capitalize() or "Timer", size="small", color="dim", bold=True), fenn.text("%d:%02d:%02d" % (left // 3600, left % 3600 // 60, left % 60) if left >= 3600 else "%d:%02d" % (left // 60, left % 60), bold=True)], gap=0)], gap=10, align="center")
    return fenn.row([fenn.icon("magnifying-glass", size=22, color="dim"), fenn.column([fenn.text("Search", size="small", color="dim", bold=True), fenn.text(settings["key"], wrap=False)], gap=0)], gap=10, align="center")


def page_view():
    small = lambda t: fenn.text(t, size="small", color="faint", wrap=True)
    pick = lambda i, label, options, at: fenn.row([fenn.text(label, color="dim"), fenn.chips(i, options, at)], gap=8)
    p = [fenn.row([fenn.text("Island Search", bold=True), fenn.spacer(), fenn.button("show_welcome", label="Welcome tour", icon="sparkle"), fenn.button("open_bar", label="Open it", icon="magnifying-glass", primary=True)], gap=8)]
    if trouble:
        p.append(fenn.text("The search bar isn\u2019t running: %s." % trouble, color="accent", wrap=True))
    p.append(pick("key", "Shortcut", list(bar.KEYS), list(bar.KEYS).index(settings["key"]) if settings["key"] in bar.KEYS else 0))
    if state[1] == "taken":
        p.append(fenn.text(settings["key"] + " is already used by another program. Pick another one.", size="small", color="accent", wrap=True))
    p += [pick("look", "Look", [x.capitalize() for x in LOOKS], LOOKS.index(settings["look"]) if settings["look"] in LOOKS else 0),
          pick("web", "Search the web with", list(actions.ENGINES), list(actions.ENGINES).index(settings["web"]) if settings["web"] in actions.ENGINES else 0),
          pick("files", "Find files with", [s[1] for s in SOURCES], [s[0] for s in SOURCES].index(settings["files"]) if settings["files"] in dict(SOURCES) else 0),
          small("Arke and Everything know every file on the PC, as long as they run. Windows Search knows the folders it indexes."
                + (" The last search used %s." % dict(SOURCES).get(engine) if engine else "")),
          fenn.divider(),
          fenn.toggle("clipboard", settings["clipboard"], label="Clipboard history (Windows keeps it, this only shows it)"),
          fenn.toggle("paste", settings["paste"], label="Enter pastes into the window you were in"),
          fenn.toggle("history", settings["history"], label="Remember what I open, to show it first"),
          fenn.row([small("Kept on this PC only."), fenn.spacer(), fenn.button("forget", label="Forget it all")], gap=8),
          fenn.divider(),
          fenn.toggle("chats", settings["chats"], label="Messages from the Notifications plugin")]
    p.append(small("Connected. Its shortcut opens this bar now, right at the messages." if notes.on and settings["chats"] else
                   "With the Notifications plugin (1.7 or newer) this bar finds your chats too, and writes to them."))
    p.append(small("Ctrl+1 to Ctrl+5 are the round buttons. Tab shows more, Space looks into a file you chose with the arrows, Ctrl+Enter shows its folder, Ctrl+B searches the web."))
    return fenn.column(p, gap=10, scroll=True)


def draw():
    app.tile(tile_view())
    app.page(page_view())


@app.on_message("tile_click")
@app.on("open_bar")
def on_open_bar(e):
    window.send("toggle")


CHOICES, SWITCHES = {}, {}


def choose(i, value):
    settings[i] = value
    save()
    CHOICES[i]()
    draw()


def choice(i, values, then):
    CHOICES[i] = then

    @app.on(i)
    def _(e):
        choose(i, values[e["value"]["index"]])


choice("key", list(bar.KEYS), lambda: [settings.update(key_chosen=True), save()] and [window.send(x) for x in ("hotkey|1|%d|%d" % bar.KEYS[settings["key"]], chat_key())])
choice("look", LOOKS, lambda: window.send("look|" + settings["look"]))
choice("web", list(actions.ENGINES), lambda: None)
choice("files", [s[0] for s in SOURCES], lambda: None)


def switch(i, then=lambda: None):
    SWITCHES[i] = then

    @app.on(i)
    def _(e):
        settings[i] = bool(e.get("value"))
        save()
        then()
        draw()


switch("clipboard", lambda: window.send("modes|" + bar.table(modes())))
switch("paste")
switch("history", lambda: window.send("history|" + bar.table([[x] for x in habits.past] if settings["history"] else [])))
switch("chats", lambda: on_notes(None))


@app.on("forget")
def on_forget(e):
    habits.forget()
    window.send("history|")
    draw()


_stamps = {f: os.path.getmtime(os.path.join(HERE, f)) for f in os.listdir(HERE) if f.endswith((".py", ".cs", ".hlsl"))}


@app.every(2)
def check_code():
    """Restarts (Fenn starts the plugin again after it exits) when its code changes, at most every 25 seconds."""
    for f, t in _stamps.items():
        try:
            if os.path.getmtime(os.path.join(HERE, f)) != t:
                mark = os.path.join(app.data_dir, "reloaded")
                if os.path.exists(mark) and time.time() - os.path.getmtime(mark) < 25:
                    return
                open(mark, "w").close()
                app.stop()
                return
        except OSError:
            pass


if __name__ == "__main__":
    window.start(first_words)
    draw()
    memtrim.start()
    try:
        app.run()
    finally:
        notes.stop = True
        window.stop()
