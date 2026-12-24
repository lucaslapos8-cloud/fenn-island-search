"""What the bar can do: small actions, Windows' settings pages, web searches."""

import urllib.parse

Q = lambda s: urllib.parse.quote(s, safe="")

BLUE, GREEN, ORANGE, RED, PURPLE, GREY, YELLOW, TEAL, DARK = ("#5B9BFF:#2E6BF0", "#5FD98A:#25A857", "#FFB35C:#F08A24", "#FF7A73:#E5403A", "#B08CFF:#7A4DE8", "#A4A9B3:#6C717C",
                                                              "#FFD75E:#F2B01E", "#4FD0D8:#1C9BA8", "#4A4D57:#24262C")

# id: name, where it belongs, sign, colours, letters, other words it is found with, form (or None)
# form: words as they are; {name|hint|kind}: kind text, who (somebody of the chats) or maybe (may stay empty)
ACTIONS = [
    ("message", "Send Message", "Messages", "E8BD", GREEN, "sm", "text write chat whatsapp sms msg", "Send {message|message|text} to {who|name|who}"),
    ("timer", "Start Timer", "Clock", "E916", ORANGE, "st", "countdown alarm minutes remind", "Start a timer for {time|10 minutes|text}"),
    ("note", "Write a Note", "Quick notes", "E70B", YELLOW, "wn", "memo jot create", "Write down {note|a note|text}"),
    ("email", "Send Email", "Your mail app", "E715", BLUE, "se", "mail write", "Email {text|message|text} to {to|address|text} about {about|subject|maybe}"),
    ("event", "New Event", "Google Calendar", "E787", RED, "ne", "calendar appointment meeting add", "Add {event|event|text} to the calendar"),
    ("directions", "Directions", "Google Maps", "E707", GREEN, "gd", "route map navigate way drive", "Directions from {from|here|maybe} to {to|place|text}"),
    ("translate", "Translate", "Google Translate", "E8C1", BLUE, "tr", "language", "Translate {text|text|text} to {to|English|text}"),
    ("claude", "Ask Claude", "claude.ai", "E8F2", ORANGE, "ac", "ai question assistant", "Ask Claude {question|anything|text}"),
    ("chatgpt", "Ask ChatGPT", "chatgpt.com", "E8F2", TEAL, "ag", "ai question gpt openai", "Ask ChatGPT {question|anything|text}"),
    ("youtube", "Search YouTube", "youtube.com", "E714", RED, "yt", "video", "Search YouTube for {what|anything|text}"),
    ("lock", "Lock Screen", "Windows", "E72E", GREY, "ls", "", None),
    ("sleep", "Sleep", "Windows", "E708", PURPLE, "", "standby suspend", None),
    ("restart", "Restart", "Windows", "E777", ORANGE, "", "reboot", None),
    ("shutdown", "Shut Down", "Windows", "E7E8", RED, "", "power off turn off", None),
    ("signout", "Sign Out", "Windows", "F3B1", GREY, "", "log off logout", None),
    ("screenshot", "Take a Screenshot", "Snipping Tool", "E7C5", PURPLE, "ss", "snip capture screen", None),
    ("dark", "Dark or Light Mode", "Windows", "E793", DARK, "dm", "theme night appearance switch", None),
    ("mute", "Mute or Unmute", "Sound", "E74F", GREY, "mu", "volume silent sound", None),
    ("play", "Play or Pause", "Music", "E768", PURPLE, "pp", "media song spotify stop", None),
    ("next", "Next Track", "Music", "E893", PURPLE, "nt", "media song skip", None),
    ("desktop", "Show Desktop", "Windows", "E7F4", BLUE, "sd", "minimise minimize all", None),
    ("downloads", "Open Downloads", "Folders", "E896", BLUE, "od", "folder", None),
    ("notes", "Open Quick Notes", "Quick notes", "E70B", YELLOW, "qn", "memo", None),
    ("tasks", "Task Manager", "Windows", "E9D9", TEAL, "tm", "processes kill cpu", None),
    ("bin", "Empty Recycle Bin", "Windows", "E74D", GREY, "", "trash delete", None),
]
BY_ID = {a[0]: a for a in ACTIONS}
SURE = {"restart": "Press Enter again to restart", "shutdown": "Press Enter again to shut down", "signout": "Press Enter again to sign out", "bin": "Press Enter again to empty it for good"}
# Actions that only start or press something: (what, with) or keys
STARTS = {"lock": ("rundll32.exe", "user32.dll,LockWorkStation"), "sleep": ("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0"), "restart": ("shutdown.exe", "/r /t 0"), "shutdown": ("shutdown.exe", "/s /hybrid /t 0"),
          "signout": ("shutdown.exe", "/l"), "screenshot": ("ms-screenclip:", ""), "downloads": ("shell:Downloads", ""), "tasks": ("taskmgr.exe", "")}
PRESSES = {"mute": "AD", "play": "B3", "next": "B0", "desktop": "5B,44"}


def form(spec):
    """"Send {message|message|text} to {who|name|who}" -> [("w", "Send"), ("f", "message", "text", "message"), ...]"""
    out, rest = [], spec
    while rest:
        a, _, b = rest.partition("{")
        if a.strip():
            out.append(("w", a.strip()))
        if not b:
            break
        inside, _, rest = b.partition("}")
        name, hint, kind = inside.split("|")
        out.append(("f", hint, kind, name))
    return out


def names(spec):
    return [p[3] for p in form(spec) if p[0] == "f"]


def web_action(i, v):
    """The address an action opens, from what was filled in."""
    if i == "email":
        return "mailto:" + Q(v["to"]) + "?" + "&".join(k + "=" + Q(x) for k, x in (("subject", v["about"]), ("body", v["text"])) if x)
    return {"event": lambda: "https://calendar.google.com/calendar/render?action=TEMPLATE&text=" + Q(v["event"]),
            "directions": lambda: "https://www.google.com/maps/dir/?api=1" + ("&origin=" + Q(v["from"]) if v["from"] else "") + "&destination=" + Q(v["to"]),
            "translate": lambda: "https://translate.google.com/?sl=auto&tl=" + LANGUAGES.get(v["to"].strip().lower(), "en") + "&op=translate&text=" + Q(v["text"]),
            "claude": lambda: "https://claude.ai/new?q=" + Q(v["question"]), "chatgpt": lambda: "https://chatgpt.com/?q=" + Q(v["question"]),
            "youtube": lambda: "https://www.youtube.com/results?search_query=" + Q(v["what"])}[i]()


LANGUAGES = {"english": "en", "slovak": "sk", "czech": "cs", "german": "de", "french": "fr", "spanish": "es", "italian": "it", "polish": "pl", "hungarian": "hu", "portuguese": "pt", "dutch": "nl", "swedish": "sv", "norwegian": "no",
             "danish": "da", "finnish": "fi", "greek": "el", "turkish": "tr", "russian": "ru", "ukrainian": "uk", "romanian": "ro", "croatian": "hr", "serbian": "sr", "slovenian": "sl", "bulgarian": "bg", "japanese": "ja",
             "korean": "ko", "chinese": "zh-CN", "arabic": "ar", "hebrew": "iw", "hindi": "hi", "vietnamese": "vi", "thai": "th", "indonesian": "id", "latin": "la"}

ENGINES = {"Google": "https://www.google.com/search?q=", "DuckDuckGo": "https://duckduckgo.com/?q=", "Bing": "https://www.bing.com/search?q=", "Brave": "https://search.brave.com/search?q=", "Ecosia": "https://www.ecosia.org/search?q=",
           "Startpage": "https://www.startpage.com/sp/search?query="}

# Windows' settings: what it is called, its address, other words for it
SETTINGS = [x.split("|") for x in """Display|display|screen resolution brightness scale monitor hdr
Night Light|nightlight|blue warm evening
Sound|sound|audio volume speaker microphone output
App Volume|apps-volume|mixer sound
Notifications|notifications|banners do not disturb
Focus|quiethours|do not disturb session
Power and Battery|powersleep|sleep energy saver
Battery Use|batterysaver-usagedetails|power laptop
Storage|storagesense|disk space clean drive
Multitasking|multitasking|snap windows alt tab
Activation|activation|licence key
Troubleshoot|troubleshoot|fix problem
Recovery|recovery|reset restore
Clipboard|clipboard|history copy paste
Remote Desktop|remotedesktop|rdp
About This PC|about|specs system name version ram processor
Bluetooth and Devices|bluetooth|headphones pair connect
Printers and Scanners|printers|print
Mouse|mousetouchpad|pointer speed wheel
Touchpad|devices-touchpad|gestures
Pen and Windows Ink|pen|stylus
AutoPlay|autoplay|usb
USB|usb|
Network and Internet|network-status|connection
Wi-Fi|network-wifi|wireless wlan internet
Ethernet|network-ethernet|lan cable
VPN|network-vpn|
Mobile Hotspot|network-mobilehotspot|share internet
Airplane Mode|network-airplanemode|flight
Proxy|network-proxy|
Data Usage|datausage|
Background|personalization-background|wallpaper picture desktop
Colours|colors|colors accent dark light mode theme
Themes|themes|
Lock Screen Settings|lockscreen|
Start|personalization-start|menu pinned
Taskbar|taskbar|icons tray
Fonts|fonts|typeface
Installed Apps|appsfeatures|uninstall remove programs
Default Apps|defaultapps|browser open with
Startup Apps|startupapps|autostart boot
Optional Features|optionalfeatures|
Your Account|yourinfo|picture profile
Email and Accounts|emailandaccounts|
Sign-in Options|signinoptions|password pin fingerprint hello face
Other Users|otherusers|family account add
Date and Time|dateandtime|clock zone
Language and Region|regionlanguage|keyboard layout country
Typing|typing|autocorrect keyboard
Game Bar|gaming-gamebar|xbox
Game Mode|gaming-gamemode|performance
Captures|gaming-gamedvr|record screen
Text Size|easeofaccess-display|bigger accessibility
Visual Effects|easeofaccess-visualeffects|animation transparency
Mouse Pointer|easeofaccess-mousepointer|cursor size colour
Magnifier|easeofaccess-magnifier|zoom
Colour Filters|easeofaccess-colorfilter|blind
Contrast Themes|easeofaccess-highcontrast|
Narrator|easeofaccess-narrator|read voice
Captions|easeofaccess-closedcaptioning|subtitles
Keyboard|easeofaccess-keyboard|sticky keys
Windows Security|windowsdefender|virus firewall antivirus
Location|privacy-location|gps
Camera Privacy|privacy-webcam|
Microphone Privacy|privacy-microphone|
Windows Update|windowsupdate|upgrade version
Delivery Optimisation|delivery-optimization|
Find My Device|findmydevice|lost
For Developers|developers|developer mode""".split("\n")]
