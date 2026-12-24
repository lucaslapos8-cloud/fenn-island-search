"""The line to the Notifications plugin, when it is there: its chat list and
its ways to send. Both plugins run on this PC for the same user; a key in a
file only this user can read makes sure of it. JSON, never pickled objects."""

import json
import multiprocessing.connection as mc
import os
import threading
import time

ROOT = os.path.join(os.environ.get("APPDATA", ""), "Fenn", "plugin-data", "notifications")


class Link(object):
    """`changed(on)` is called on another thread when it comes or goes."""

    def __init__(self, changed, root=None):
        self.root, self.changed = root or ROOT, changed
        self.lock = threading.Lock()
        self.on = False
        self.stop = False
        threading.Thread(target=self._keep, daemon=True).start()

    def _open(self):
        with open(os.path.join(self.root, "link.json"), encoding="utf-8") as f:
            d = json.load(f)
        return mc.Client(d["pipe"], family="AF_PIPE", authkey=bytes.fromhex(d["key"]))

    def _keep(self):
        """One connection that only says "I'm here": while it stands, the bar of Notifications leaves its shortcut to us."""
        while not self.stop:
            c = None
            try:
                c = self._open()
                c.send_bytes(json.dumps({"do": "here"}).encode())
                if not c.poll(8):
                    raise EOFError
                hello = json.loads(c.recv_bytes(1 << 16).decode("utf-8"))
                self.hello, self.on = hello, True
                self.changed(True)
                while not self.stop:
                    if c.poll(5):
                        m = json.loads(c.recv_bytes(1 << 16).decode("utf-8"))
                        if m.get("do") == "changed":
                            self.hello = m
                            self.changed(True)
            except (OSError, EOFError, ValueError, KeyError, mc.AuthenticationError if hasattr(mc, "AuthenticationError") else OSError):
                pass
            except Exception:       # whatever it is: without it there are just no chats
                pass
            if c:
                try:
                    c.close()       # so the other side knows at once, and takes its shortcut back
                except OSError:
                    pass
            if self.on:
                self.on = False
                self.changed(False)
            time.sleep(3)

    hello = {}

    def ask(self, wait=6.0, **q):
        """One question, one answer; None when it isn't there."""
        if not self.on:
            return None
        try:
            with self.lock:
                c = self._open()
            try:
                c.send_bytes(json.dumps(q).encode())
                return json.loads(c.recv_bytes(8 << 20).decode("utf-8")) if c.poll(wait) else None
            finally:
                c.close()
        except Exception:
            return None
