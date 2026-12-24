# Island Search for Fenn

Press **Alt+Space** and a bar of glass drops out of Fenn's island. Type, and it
finds apps, files, Windows' settings and chats, does sums, searches the web and
runs small actions.

If another program already has Alt+Space (PowerToys Run does), it takes **Alt+Q**
instead. The tile in Fenn shows which one it is, and you can choose another one there.

## What it does

- **Type anything.** The best match comes first, everything else below it, sorted
  by kind. **Enter** opens it. What you open often comes up first.
- **Sums and conversions:** `15% of 85`, `120 × 1.08`, `√144`, `32°F in celsius`,
  `5 miles in km`, `€200 in usd`. **Enter** copies the answer.
- **The round buttons** (or **Ctrl+1** to **Ctrl+5**):
  1. **Applications:** all apps, the ones you use most on top.
  2. **Files:** the latest ones as pictures, or a search in the whole PC.
  3. **Actions:** send a message or an email, start a timer, write a note, get
     directions, translate, ask Claude or ChatGPT, lock, sleep, restart, dark
     mode, and more. Two **quick keys** (like `st` for a timer) find one at once;
     click *Add quick keys* to choose your own.
  4. **Clipboard:** what you copied before. **Enter** pastes it into the window you
     were in.
  5. **Messages:** your chats, when our [Notifications](https://github.com/lucaslapos8-cloud/fenn-notifications)
     plugin (1.7 or newer) is installed too.
- **Files:** **Tab** shows what else can be done, **Ctrl+Enter** shows it in its
  folder, **Shift+Enter** is *Open with*, and you can drag a file out of the bar.
  Choose one with the arrows and press **Space** to look into it.
- **Only one kind:** `/pdf invoice`, `/images beach`, `/folders`.
- **More keys:** **↑** in the empty bar brings back earlier searches, **Ctrl+B**
  searches the web, **Ctrl+C** copies, **Ctrl+↓** jumps to the next kind.
- **It lives in the island:** the bar comes out of Fenn's island and goes back into it,
  wherever yours is (left, centre, right, any monitor, any size), as a pill or as a notch.
- **A welcome window** shows all this after the installation, with the first choices.
  See it again with **Welcome tour** on the plugin's page.

## Together with Notifications

With both plugins there is one bar for everything: chats show up between apps and
files, **Tab** on one writes to them, and Notifications' own shortcut (Alt+S) opens
this bar right at the messages. Messages are sent the way you chose there.
Without Notifications everything else works the same.

## Where files come from

The fastest index there is on your PC, or the one you choose in the settings:

- **Arke** (the file manager), through its own interface for other programs;
- **Everything** by voidtools, while it runs;
- **Windows Search**, which is always there but only knows the folders it indexes.

Folders open in your **default file manager**, whichever it is. *Show in folder* asks
Windows, and Files and RustyFiles answer that themselves when they are the default.
Their own search can't be asked by other programs, so with them the files come from
Everything or Windows Search.

## Known limits

- Files are found by their **names**, not by what is in them.
- There are no web suggestions while you type, because that would send every letter
  to a search engine.
- The live glass needs Windows 11. On Windows 10 the bar is dark and plain.
- The clipboard history has to be switched on in Windows (**Win+V**).
- New Event, Directions and Translate open Google's pages, filled in.
- Restart, Shut Down, Sign Out and Empty Recycle Bin ask for a second **Enter**. After that
  they really do it, so save your work first.

## Privacy and network

- **Nothing you type leaves your PC** until you choose something that goes there: a web
  search, or an action like *Ask Claude* or *Directions*. Those open in your browser
  with what you typed in the address.
- The only thing fetched by itself is the list of the day's exchange rates from
  `api.frankfurter.dev`, at most once a day and only after you typed a currency. What you typed
  isn't sent.
- **Kept in the data folder:** settings, running timers, and (switch off **Remember what I open**, or
  **Forget it all**) which apps, files and chats you opened, and your last 30 searches.
- **The clipboard history** is Windows' own. It is read while the bar is open and never
  stored here.
- **Notes** go into `Quick notes.txt` in your documents.
- What is behind the glass is captured while the bar is open, stays on the graphics
  card and is never saved.
- The line to Notifications is a pipe on this PC, protected by a key only your Windows
  user can read.

## How it works (for developers)

- `bar.cs` is the bar (WPF for the text, Direct3D for the glass in `bar.hlsl`), compiled on
  your PC by `bar.py` with .NET Framework's compiler. It also asks Windows for the apps, pictures,
  files and the clipboard.
- `main.py` decides what is found; `finds.py` ranks it, `calc.py` does the sums, `actions.py` lists the
  actions and settings pages, `link.py` talks to Notifications.
- `FENN_SEARCH_TEST=1` is for tests: it doesn't take the keyboard and starts nothing.

## Install

```
git clone https://github.com/lucaslapos8-cloud/fenn-island-search "$env:APPDATA\Fenn\plugins\island-search"
```

Needs Windows 10 or 11 and Python 3.8 or newer. Nothing else is downloaded.

## License

MIT, see [LICENSE](LICENSE): free, as it is, without any warranty. `fenn.py` is Fenn's
plugin helper (MIT, © The Nook contributors). Not made or approved by Fenn, Arke, voidtools,
Microsoft, Google, Anthropic, OpenAI or any other company named here; the names belong to
their owners.

## Changelog

**1.0.0**
- The first version.
