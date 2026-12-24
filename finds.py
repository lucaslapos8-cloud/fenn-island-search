"""How well things fit what was typed, and what you use most."""

import json
import os
import re
import time
import unicodedata


def fold(s):
    """Lower case, without accents: "Žiga" is found with "ziga"."""
    s = unicodedata.normalize("NFKD", s or "")
    return "".join(c for c in s if not unicodedata.combining(c)).casefold().strip()


def words(s):
    return [w for w in re.split(r"[^\w]+|_", s) if w]


def fit(name, q, toks, more=""):
    """0 (not at all) to 100 (exactly). name and q are folded; more: other words it goes by."""
    if not q:
        return 0
    if name == q:
        return 100
    if name.startswith(q):
        return 90 - min(6, (len(name) - len(q)) * 0.15)
    w = words(name)
    if all(any(x.startswith(t) for x in w) for t in toks):
        return 78 - min(6, (len(name) - len(q)) * 0.1)
    if len(q) > 1 and len(q) <= len(w) and "".join(x[0] for x in w).startswith(q):
        return 72           # vs: Visual Studio
    if len(q) > 2 and q in name:
        return 58
    if more:
        m = words(more)
        if q in m:
            return 66
        if len(q) > 2 and any(x.startswith(q) for x in m):
            return 56
        if len(toks) > 1 and all(any(x.startswith(t) for x in w + m) for t in toks):
            return 54
    if len(q) > 2 and name[:1] == q[0]:         # a letter left out: "fotoshp", "spotfy"
        i = 0
        for ch in name[:len(q) * 2]:
            if i < len(q) and ch == q[i]:
                i += 1
        if i == len(q):
            return 38
    return 0


class Habits(object):
    """What you open: how often, how lately, and after typing what. Kept on this PC only."""

    def __init__(self, path):
        self.path = path
        try:
            with open(path, encoding="utf-8") as f:
                self.d = json.load(f)
        except (OSError, ValueError):
            self.d = {}
        self.used = self.d.setdefault("used", {})       # key -> [how often, when last]
        self.typed = self.d.setdefault("typed", {})     # what was typed -> key
        self.past = self.d.setdefault("past", [])       # earlier searches, the newest first

    def took(self, key, typed, remember=True):
        n, _ = self.used.get(key, (0, 0))
        self.used[key] = [n + 1, int(time.time())]
        t = fold(typed)[:40]
        if t:
            self.typed[t] = key
            if remember:
                self.past[:] = ([typed.strip()[:120]] + [x for x in self.past if fold(x) != t])[:30]
        for d, most in ((self.used, 800), (self.typed, 600)):
            while len(d) > most:
                d.pop(next(iter(d)) if d is self.typed else min(d, key=lambda k: d[k][1]))
        self.save()

    def save(self):
        try:
            with open(self.path + ".tmp", "w", encoding="utf-8") as f:
                json.dump(self.d, f, ensure_ascii=False)
            os.replace(self.path + ".tmp", self.path)
        except OSError:
            pass

    def forget(self):
        self.used.clear(), self.typed.clear()
        del self.past[:]
        self.save()

    def bonus(self, key, q):
        """Never more than a clearly better name."""
        n, last = self.used.get(key, (0, 0))
        b = min(7.0, n ** 0.5 * 1.6) + (5.0 / (1 + (time.time() - last) / 86400.0 / 4) if n else 0)
        if q and self.typed.get(q) == key:
            b += 14
        return b

    def most(self, prefix, limit):
        now = time.time()
        k = [x for x in self.used if x.startswith(prefix)]
        k.sort(key=lambda x: -(self.used[x][0] ** 0.5 / (1 + (now - self.used[x][1]) / 86400.0 / 10)))
        return k[:limit]


# ---- apps
JUNK = re.compile(r"\b(uninstall\w*|deinstall\w*|odinstal\w*|readme|read me|release notes|license|documentation|manuals?|help|user guide|website|home page|homepage|faqs?|changelog|repair)\b", re.I)
KINDS = [("Games", r"steam|epic|gog|riot|battle\.?net|minecraft|roblox|valorant|game|ubisoft|origin|\bea\b|xbox|solitaire|playnite|rockstar"),
         ("Social", r"whatsapp|telegram|discord|instagram|messenger|signal|slack|teams|zoom|skype|beeper|facebook|twitter|snapchat|thunderbird|outlook|mail"),
         ("Create", r"adobe|photoshop|illustrator|after effects|premiere|lightroom|indesign|audition|media encoder|blender|figma|davinci|resolve|inkscape|gimp|krita|obs|audacity|ableton|fl studio|canva|paint|clipchamp|capcut|cinema 4d|unreal|unity|sketchup|autocad|fusion"),
         ("Browsers", r"chrome|firefox|edge|opera|brave|vivaldi|browser|helium|zen|arc\b|tor\b"),
         ("Music and video", r"spotify|music|vlc|player|netflix|youtube|tidal|itunes|media|movies|films|plex|mpv|photos|camera|recorder"),
         ("Office", r"word|excel|powerpoint|onenote|office|access|publisher|libreoffice|notion|obsidian|acrobat|pdf|evernote|docs|sheets|calendar|to do|sticky notes"),
         ("Develop", r"code|studio|git|python|node|docker|terminal|powershell|cursor|pycharm|intellij|jetbrains|postman|wsl|ubuntu|developer|cmd|command prompt|claude|sql|debug|qemu|virtualbox|vmware"),
         ("Windows tools", r"microsoft\.windows|system32|windows|control panel|settings|event viewer|registry|defrag|disk|services|task|calculator|snipping|notepad|character map|explorer|administrative")]
KINDS = [(k, re.compile(r, re.I)) for k, r in KINDS]


def clean_apps(rows):
    """Windows' list without the uninstallers, manuals and web pages in it: [(id, name, folded, kind)]."""
    out, had = [], set()
    for i, name in rows:
        name = " ".join(name.split())
        if not i or not name or JUNK.search(name) or re.match(r"https?:", i, re.I) or re.search(r"\.(url|html?|txt|pdf|chm|rtf|md|ini|log)$", i, re.I):
            continue
        k = (fold(name), i.lower().split("\\")[-1])
        if k in had:
            continue
        had.add(k)
        out.append((i, name, fold(name), next((n for n, r in KINDS if r.search(name) or n in ("Games", "Windows tools") and r.search(i)), "")))
    out.sort(key=lambda a: a[2])
    return out


# ---- files
FILE_KINDS = {"folders": ("Folders", None), "pdf": ("PDFs", "pdf"), "images": ("Images", "jpg jpeg png gif webp heic bmp svg psd"), "documents": ("Documents", "docx doc odt rtf txt md pages tex"), "videos": ("Videos", "mp4 mkv mov avi webm"),
              "music": ("Music", "mp3 wav flac m4a ogg"), "sheets": ("Spreadsheets", "xlsx xls csv ods"), "slides": ("Presentations", "pptx ppt odp key"), "archives": ("Archives", "zip rar 7z tar gz"), "code": ("Code", "py js ts html css cs cpp java")}
FAR = re.compile(r"\\(appdata|windows|program files( \(x86\))?|programdata|node_modules|\.git|\.venv|venv|site-packages|__pycache__|\$recycle\.bin|system volume information|winsxs|\.cache|cache|temp|tmp|\.nuget|\.gradle|\.cargo|\.vscode|obj|dist|build)(\\|$)", re.I)
DULL = re.compile(r"\.(dll|sys|pyc|pyd|obj|o|lib|pdb|mui|cat|manifest|map|lnk|tmp|bak|etl|log\d*|dat|bin|idx|pak|resources|nupkg|so|class|cache|lock|part|ini|db-wal|db-shm)$", re.I)


def rank_files(rows, q, habits, recent, home, limit):
    """rows: [path, folder?, size, when]. The names that fit best, then what is yours, near and new."""
    now, toks, out, had = time.time(), words(q), [], set()
    for path, folder, size, when in rows:
        low = path.lower()
        if low in had:
            continue
        had.add(low)
        name = path.rsplit("\\", 1)[-1] or path
        f = fold(name)
        s = max(fit(f, q, toks), fit(f.rsplit(".", 1)[0], q, toks) - 1 if "." in f[1:] else 0) or (30 if q else 40)
        s += habits.bonus("file:" + path, q)
        r = recent.get(low)
        if r:
            s += 12.0 / (1 + (now - r) / 86400.0 / 5)
        try:
            s += 7.0 / (1 + max(0.0, now - float(when)) / 86400.0 / 12) if when else 0
        except ValueError:
            pass
        if low.startswith(home):
            s += 4
        if FAR.search(path):
            s -= 26
        if DULL.search(name):
            s -= 18
        if name.startswith((".", "~$", "$")):
            s -= 12
        s -= min(6, path.count("\\") * 0.5)
        if folder == "1":
            s += 2
        out.append((s, path, folder == "1", size, when))
    out.sort(key=lambda x: -x[0])
    return out[:limit]
