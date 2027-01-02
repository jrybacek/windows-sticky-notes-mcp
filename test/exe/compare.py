"""Runs the built exe and the exe it replaces through the same requests, and lists every difference.

python test/exe/compare.py new.exe old.exe            reads only, safe on any PC
python test/exe/compare.py new.exe old.exe --writes   also changes a made-up database. The write path closes the
                                                      real Sticky Notes app, so this refuses to run outside CI.
"""
import json
import os
import queue
import re
import shutil
import signal
import sqlite3
import subprocess
import sys
import tempfile
import threading
import time
from concurrent.futures import ThreadPoolExecutor

NOTE = "11111111-1111-4111-8111-111111111111"
NO_TIME = "22222222-2222-4222-8222-222222222222"
FUTURE = "33333333-3333-4333-8333-333333333333"
PICTURE = "abcdef12-4444-4444-8444-444444444444"
DELETED = "55555555-5555-4555-8555-555555555555"
MISSING = "66666666-6666-4666-8666-666666666666"
USER = "77777777-7777-4777-8777-777777777777"
MEDIA = "88888888-8888-4888-8888-888888888888"
SYNC = "99999999-9999-4999-8999-999999999999"
KNOWN = {NOTE, NO_TIME, FUTURE, PICTURE, DELETED, MISSING, USER, MEDIA, SYNC}
TICKS = 638500000001234567
TIME = "2024-04-29T15:06:40.1234567+00:00"
BASE = "\"Id\" varchar primary key not null, \"ParentId\" varchar, \"CreatedAt\" bigint, \"DeletedAt\" bigint, \"UpdatedAt\" bigint"
SCHEMA = f"""
CREATE TABLE "Note" ("Text" varchar, "WindowPosition" varchar, "IsOpen" integer, "IsAlwaysOnTop" integer,
  "Theme" varchar, "IsFutureNote" integer, "RemoteId" varchar, "ChangeKey" varchar, "Type" varchar, {BASE});
CREATE TABLE "Media" ("LocalFileRelativePath" varchar, "Type" varchar, {BASE} {{media_extra}});
CREATE TABLE "SyncState" ("OutboundQueueJson" varchar, "DeltaToken" varchar, "Type" varchar, {BASE});
CREATE TABLE "User" ("Type" varchar, {BASE});
"""
META = {
    "io.modelcontextprotocol/protocolVersion": "2026-07-28",
    "io.modelcontextprotocol/clientInfo": {"name": "t", "version": "0"},
    "io.modelcontextprotocol/clientCapabilities": {},
}


def make_database(folder, queue_json="[]", media_extra="", drop=None, wal=True, name="plum.sqlite"):
    """Leaves the newest rows in the -wal file, as the running app does."""
    os.makedirs(os.path.join(folder, "media"))
    with tempfile.TemporaryDirectory() as work:
        path = os.path.join(work, name)
        db = sqlite3.connect(path)
        if wal:
            db.execute("PRAGMA journal_mode=WAL")
            db.execute("PRAGMA wal_autocheckpoint=0")
        db.executescript(SCHEMA.format(media_extra=media_extra))
        rows = [
            (NOTE, "\\id=a \\b Zoë <b>\\b0  & \"q\" 's' 😀 C:\\\\temp\n\\id=b\\l milk", TICKS, None, None, "remote-1"),
            (NO_TIME, "no time", None, None, None, None),
            (FUTURE, "future", TICKS - 10_000_000, None, 1, None),
            (PICTURE, "picture", TICKS - 20_000_000, None, 0, "remote-2"),
            (DELETED, "deleted", TICKS, TICKS, 0, None),
        ]
        db.executemany(
            "INSERT INTO Note(Id, Text, UpdatedAt, DeletedAt, IsFutureNote, RemoteId, CreatedAt, Theme, WindowPosition)"
            " VALUES(?, ?, ?, ?, ?, ?, 638400000000000000, 'Pink', 'kept')", rows)
        db.execute("INSERT INTO User(Id) VALUES(?)", (USER,))
        db.execute("INSERT INTO Media(Id, LocalFileRelativePath, ParentId) VALUES(?, ?, ?)",
                   (MEDIA, "ms-appdata:///local/media/a.png", PICTURE))
        db.execute("INSERT INTO SyncState(Id, DeltaToken, OutboundQueueJson) VALUES(?, 'token', ?)", (SYNC, queue_json))
        if drop:
            db.execute(f"DROP TABLE {drop}")
        db.commit()
        for suffix in ("", "-wal"):
            if os.path.exists(path + suffix):
                shutil.copy(path + suffix, folder)
        db.close()
    with open(os.path.join(folder, "media", "a.png"), "wb") as picture:
        picture.write(b"picture")
    return folder


class Server:
    def __init__(self, exe, folder=None, settings=None, arguments=(), cwd=None):
        environment = {k: v for k, v in os.environ.items() if not k.upper().startswith("STICKYNOTES")}
        if folder:
            environment["StickyNotes__SourceDirectory"] = folder
        environment.update(settings or {})
        self.errors = tempfile.TemporaryFile()
        self.process = subprocess.Popen(
            [exe, *arguments], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=self.errors, env=environment, cwd=cwd,
            creationflags=subprocess.CREATE_NEW_PROCESS_GROUP)
        self.lines = queue.Queue()
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self):
        for line in self.process.stdout:
            self.lines.put(line.decode("utf-8").rstrip("\r\n"))
        self.lines.put("(closed)")

    def send(self, line):
        self.process.stdin.write(line.encode("utf-8") + b"\n")
        self.process.stdin.flush()

    def ask(self, line, timeout=60):
        try:
            self.send(line)
        except OSError:
            return "(closed)"
        if self.process.poll() is not None:
            return "(closed)"
        try:
            answer = self.lines.get(timeout=timeout)
        except queue.Empty:
            return "(no answer)"
        if answer == "(closed)":
            self.lines.put(answer)
        return answer

    def interrupt(self):
        """Presses Ctrl+Break, and returns what close() does."""
        self.process.send_signal(signal.CTRL_BREAK_EVENT)
        try:
            self.process.wait(20)
        except subprocess.TimeoutExpired:
            pass
        return self.close()

    def close(self):
        """Ends input, and returns the exit code and any output nobody asked for."""
        try:
            self.process.stdin.close()
        except OSError:
            pass
        try:
            code = self.process.wait(20)
        except subprocess.TimeoutExpired:
            self.process.kill()
            code = "didn't exit"
        time.sleep(0.1)
        rest = []
        while not self.lines.empty():
            rest.append(self.lines.get())
        rest = [line for line in rest if line != "(closed)"]
        return ["exit 0" if code == 0 else "exit with an error", *rest]


def request(number, method, parameters=None):
    message = {"jsonrpc": "2.0", "id": number, "method": method}
    if parameters is not None:
        message["params"] = parameters
    return json.dumps(message, ensure_ascii=False)


def initialize(version="2025-06-18"):
    return request(0, "initialize", {
        "protocolVersion": version, "capabilities": {}, "clientInfo": {"name": "t", "version": "0"}})


def call(number, tool, arguments, **extra):
    return request(number, "tools/call", {"name": tool, "arguments": arguments, **extra})


def run(exe, lines, quiet=(), **options):
    server = Server(exe, **options)
    answers = [server.ask(line) for line in lines]
    for line in quiet:
        server.send(line)
    if quiet:
        time.sleep(1)
    return answers + server.close()


def normalize(text):
    text = re.sub(r"[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}",
                  lambda m: m[0] if m[0] in KNOWN else "<new id>", text)
    return re.sub(r"20(2[6-9]|[3-9]\d)-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d{1,7})?", "<now>", text)


def dump(folder):
    """Everything a write can touch: rows, upload queue, pictures and backups."""
    state = []
    for root in [folder, *sorted(os.path.join(folder, d) for d in os.listdir(folder) if d.startswith("mcp-backup"))]:
        with tempfile.TemporaryDirectory() as work:
            for file in os.listdir(root):
                if file.startswith("plum.sqlite"):
                    shutil.copy(os.path.join(root, file), work)
            db = sqlite3.connect(os.path.join(work, "plum.sqlite"))
            label = "backup" if root != folder else "live"
            for table in ("Note", "Media", "SyncState", "User"):
                try:
                    db.row_factory = sqlite3.Row
                    for row in db.execute(f"SELECT * FROM {table} ORDER BY CreatedAt, rowid"):
                        values = {k: "<now>" if isinstance(row[k], int) and row[k] > 639000000000000000 else row[k]
                                  for k in row.keys()}
                        state.append(f"{label} {table} {json.dumps(values, ensure_ascii=False)}")
                except sqlite3.Error as error:
                    state.append(f"{label} {table} {error}")
            state.append(f"{label} integrity {db.execute('PRAGMA integrity_check').fetchone()[0]}")
            db.close()
        state.append(f"{label} files " + ", ".join(sorted(
            re.sub(r"\d{4}-\d\d-\d\d-\d{6}-\d{3}", "<now>", f) for f in os.listdir(root) if not f.endswith("-shm"))))
    state.append("pictures " + ", ".join(os.listdir(os.path.join(folder, "media"))))
    return state


def read_scenarios(work):
    notes = make_database(os.path.join(work, "notes"))
    empty = os.path.join(work, "empty")
    os.makedirs(empty)
    renamed = make_database(os.path.join(work, "renamed"), name="other.sqlite")
    hostile = os.path.join(work, "hostile")
    os.makedirs(hostile)
    with open(os.path.join(hostile, "appsettings.json"), "w") as file:
        file.write('{"StickyNotes": {"Mode": "ReadWrite"}}')
    listed = [initialize(), request(1, "tools/list")]
    modern = {"_meta": META}

    def beside_exe(settings_json, settings=None, file_name="appsettings.json"):
        def start(exe):
            folder = tempfile.mkdtemp(dir=work)
            copy = shutil.copy(exe, os.path.join(folder, "StickyNotesMcp.exe"))
            with open(os.path.join(folder, file_name), "w") as file:
                file.write(settings_json)
            return run(copy, listed, settings=settings)
        return start

    def simple(lines, folder=notes, **options):
        return lambda exe: run(exe, lines, folder=folder, **options)

    def each(lines, **options):
        return lambda exe: [a for line in lines for a in run(exe, [line], folder=notes, **options)]

    mode = "StickyNotes__Mode"
    allow = "StickyNotes__AllowChanges"
    bad_meta = [
        {**META, "io.modelcontextprotocol/protocolVersion": "2027-01-01"},
        {**META, "io.modelcontextprotocol/protocolVersion": 5},
        {"io.modelcontextprotocol/protocolVersion": "2026-07-28"},
        {**META, "io.modelcontextprotocol/clientCapabilities": None},
        {**META, "io.modelcontextprotocol/clientCapabilities": []},
        {**META, "io.modelcontextprotocol/clientInfo": {}},
        {**META, "io.modelcontextprotocol/clientInfo": None},
        {**META, "io.modelcontextprotocol/logLevel": "bad"},
        {**META, "io.modelcontextprotocol/logLevel": "info"},
        {**META, "io.modelcontextprotocol/protocolVersion": "2025-06-18"},
    ]
    return {
        "tools by default": simple(listed),
        "tools with Mode=ReadWrite": simple(listed, settings={mode: "ReadWrite"}),
        "tools with Mode=readwrite": simple(listed, settings={mode: "readwrite"}),
        "tools with AllowChanges=true": simple(listed, settings={allow: "true"}),
        "tools with AllowChanges=false and Mode=ReadWrite": simple(listed, settings={allow: "false", mode: "ReadWrite"}),
        "tools with AllowChanges=true and Mode=ReadOnly": simple(listed, settings={allow: "true", mode: "ReadOnly"}),
        "tools with AllowChanges empty": simple(listed, settings={allow: ""}),
        "tools from command line": simple(listed, arguments=["--StickyNotes:Mode=ReadWrite"]),
        "tools from appsettings.json beside the exe": beside_exe('{"StickyNotes": {"Mode": "ReadWrite"}}'),
        "tools from appsettings.Production.json": beside_exe(
            '{"StickyNotes": {"Mode": "ReadWrite"}}', file_name="appsettings.Production.json"),
        "tools from appsettings.Staging.json": beside_exe(
            '{"StickyNotes": {"Mode": "ReadWrite"}}', {"DOTNET_ENVIRONMENT": "Staging"}, "appsettings.Staging.json"),
        "broken appsettings.json": beside_exe('{"StickyNotes"'),
        "tools from a DOTNET_ variable": simple(listed, settings={"DOTNET_StickyNotes__Mode": "ReadWrite"}),
        "environment wins over appsettings.json": beside_exe('{"StickyNotes": {"Mode": "ReadWrite"}}', {mode: "ReadOnly"}),
        "appsettings.json in the start folder is ignored": simple(listed, cwd=hostile),
        "read notes": simple([initialize(), call(1, "get_sticky_notes", {}), call(2, "get_sticky_notes", {"x": 1}),
                              request(3, "tools/call", {"name": "get_sticky_notes"}),
                              request(4, "tools/call", {"name": "get_sticky_notes", "arguments": None})]),
        "read with another file name": simple([call(1, "get_sticky_notes", {})], folder=renamed,
                                              settings={"StickyNotes__DatabaseFileName": "other.sqlite"}),
        "read without a database": simple([call(1, "get_sticky_notes", {})], folder=empty),
        "versions": each([initialize(v) for v in (
            "2024-11-05", "2025-03-26", "2025-06-18", "2025-11-25", "2026-01-01", "2026-07-28", "2027-01-01", "1999-01-01", "")]),
        "initialize variants": each([
            request(0, "initialize"), request(0, "initialize", {}),
            request(0, "initialize", {"protocolVersion": "2025-06-18"}),
            request(0, "initialize", {"protocolVersion": None, "capabilities": {}, "clientInfo": {"name": "t", "version": "0"}}),
            request(0, "initialize", {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "t"}}),
            request(0, "initialize", {"protocolVersion": "2025-06-18", "capabilities": None, "clientInfo": None}),
            request(0, "initialize", {"protocolVersion": 5, "capabilities": {}, "clientInfo": {"name": "t", "version": "0"}})]),
        "other requests": simple([
            initialize(), request(1, "ping"), request("text id", "ping"), request(2, "nope"), request(3, "resources/list"),
            request(4, "prompts/list"), request(5, "completion/complete", {}), request(6, "logging/setLevel", {"level": "info"}),
            request(7, "logging/setLevel", {"level": "bad"}), request(8, "logging/setLevel", {}), request(9, "logging/setLevel"),
            request(10, "server/discover", modern), request(11, "subscriptions/listen", modern), request(12, "tools/call"),
            request(13, "tools/call", {}), request(14, "tools/call", {"name": None}), request(15, "tools/call", {"name": "nope"}),
            request(16, "tools/call", {"name": "get_sticky_notes", "arguments": []}), request(17, "tools/list", {"cursor": "x"}),
            request(18, "tools/list", modern), initialize("2024-11-05"), request(19, "ping", []),
            '{"jsonrpc":"1.0","id":20,"method":"ping"}', '{"id":21,"method":"ping"}', '{"jsonrpc":"2.0","id":22,"method":',
            '{"jsonrpc":"2.0","id":23}' , '{"method":"ping","jsonrpc":"2.0","extra":{},"id":"Zoë"}',
            request(24, "ping", json.loads("[" * 70 + "]" * 70)), request(-5, "ping"), request(9007199254740993, "ping")]),
        "messages without an answer": simple(
            [initialize()],
            quiet=["", "not json", "[]", "5", '{"jsonrpc":"2.0","id":null,"method":"ping"}', '{"jsonrpc":"2.0","id":1.5,"method":"ping"}',
                   '{"jsonrpc":"2.0","method":"notifications/initialized"}', '{"jsonrpc":"2.0","method":"nope"}',
                   '{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":77}}',
                   '{"jsonrpc":"2.0","method":"notifications/cancelled"}', '{"jsonrpc":"2.0","id":5,"result":{}}']),
        "2026-07-28": simple([
            request(1, "server/discover", modern), request(2, "tools/list", modern), call(3, "get_sticky_notes", {}, _meta=META),
            request(4, "ping", modern), request(5, "logging/setLevel", {"level": "info", **modern}),
            request(6, "resources/subscribe", modern), call(7, "nope", {}, _meta=META), request(8, "tools/list"), initialize(),
            request(9, "prompts/list", modern), request(10, "tools/list", {"_meta": bad_meta[9]}),
            request(11, "subscriptions/listen", {"notifications": {"toolsListChanged": True}, **modern}),
            request(12, "subscriptions/listen", {"notifications": {"promptsListChanged": True}, **modern}),
            request("s", "subscriptions/listen", {"notifications": None, **modern}), request(13, "subscriptions/listen", modern)],
            settings={mode: "ReadWrite"}),
        "discover, then initialize": simple([request(1, "server/discover", modern), initialize(), request(2, "tools/list")]),
        "unusual metadata": each([request(1, "tools/list", {"_meta": m}) for m in bad_meta] +
                                 [request(1, "server/discover", {"_meta": m}) for m in bad_meta] +
                                 [request(1, "server/discover"), request(1, "subscriptions/listen"), request(1, "tools/list", {"_meta": 5})]),
    }


def start_failures():
    return {
        "Mode=Write doesn't start": {"StickyNotes__Mode": "Write"},
        "Mode empty doesn't start": {"StickyNotes__Mode": ""},
        "AllowChanges=yes doesn't start": {"StickyNotes__AllowChanges": "yes"},
    }


def write_scenarios():
    def write(lines, prepare=None, **options):
        def start(exe):
            with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
                folder = make_database(os.path.join(work, "notes"), **options)
                if prepare:
                    prepare(folder)
                answers = run(exe, lines, folder=folder, settings={"StickyNotes__AllowChanges": "true"})
                return answers + dump(folder)
        return start

    def create(text):
        return call(1, "create_sticky_note", {"text": text})

    def edit(new, old=None, note=NOTE):
        return call(2, "edit_sticky_note", {"id": note, "newText": new, **({"oldText": old} if old is not None else {})})

    def delete(note, updated_at):
        return call(3, "delete_sticky_note", {"id": note, "updatedAt": updated_at})

    picture_time = "2024-04-29T15:06:38.1234567+00:00"
    old_backup = "mcp-backup-2026-01-01-000000-000"
    return {
        "create": write([create("Zoë \\ 😀\nsecond")]),
        "edit replaces": write([edit("oat milk", "milk")]),
        "edit adds": write([edit("eggs\nbread")]),
        "edit twice keeps one backup": write([edit("a"), edit("b")], lambda f: os.makedirs(os.path.join(f, old_backup))),
        "delete with a picture": write([delete(PICTURE, picture_time)]),
        "delete with another offset": write([delete(PICTURE, "2024-04-29T17:06:38.1234567+02:00")]),
        "delete a waiting upload": write([delete(NO_TIME, TIME), delete(PICTURE, picture_time)],
                                         queue_json=json.dumps([{"type": "update", "localNoteId": PICTURE}, {"type": "x"}])),
        "2026-07-28 edit": write([call(1, "edit_sticky_note", {"id": NOTE, "newText": "a"}, _meta=META),
                                  call(2, "delete_sticky_note", {"id": PICTURE, "updatedAt": picture_time}, _meta=META)]),
        "refused": write([
            create(""), create(" \n"), edit("x", "nope"), edit("x", "e"), edit("x", "a\nb"), edit("", "no time", NO_TIME),
            edit("x", None, FUTURE), edit("x", None, MISSING), edit("x", None, DELETED), delete(NOTE, "2024-04-29T15:06:40Z"),
            delete(NO_TIME, TIME), delete(MISSING, TIME)]),
        "odd arguments": write([
            call(1, "create_sticky_note", {}), call(1, "create_sticky_note", {"text": None}), call(1, "create_sticky_note", {"text": 5}),
            call(1, "create_sticky_note", {"Text": "other case"}), edit("x", "", note="nope"), edit("x", note=NOTE.replace("-", "")),
            edit("x", note="{" + NOTE + "}"), edit("x", note=None), edit(None), edit(5), call(2, "edit_sticky_note", {"id": NOTE}),
            call(2, "edit_sticky_note", {"id": NOTE, "newText": "x", "oldText": 5}), delete(NOTE, "yesterday"),
            delete(NOTE, "04/29/2024"), delete(NOTE, None), delete(NOTE, 5), call(3, "delete_sticky_note", {"id": NOTE})]),
        "odd but accepted arguments": write([
            edit("x", "", PICTURE.upper()), call(2, "edit_sticky_note", {"id": NOTE, "newText": "y", "oldText": None, "z": 1})]),
        "no upload table": write([create("a")], drop="SyncState"),
        "no media table": write([delete(PICTURE, picture_time)], drop="Media"),
        "upload queue isn't a list": write([create("a")], queue_json="{}"),
        "upload queue isn't JSON": write([create("a")], queue_json="nope"),
        "upload queue is null": write([create("a")], queue_json="null"),
        "upload queue has odd items": write([edit("a")], queue_json="[null]"),
        "upload queue has text": write([edit("a")], queue_json='["a"]'),
        "foreign key blocks a delete": write(
            [delete(NOTE, TIME)], lambda f: link(f, NOTE), media_extra=', FOREIGN KEY("ParentId") REFERENCES "Note"("Id")', wal=False),
        "rollback journal instead of WAL": write([edit("a")], wal=False),
    }


def link(folder, note):
    db = sqlite3.connect(os.path.join(folder, "plum.sqlite"))
    db.execute('CREATE TABLE "Pin" ("NoteId" varchar REFERENCES "Note"("Id"))')
    db.execute('INSERT INTO "Pin" VALUES(?)', (note,))
    db.commit()
    db.close()


def app_scenario(exe):
    """A stand-in process called Microsoft.Notes, started again by this script when the server closes it."""
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
        stand_in = shutil.copy(r"C:\Windows\System32\PING.EXE", os.path.join(work, "Microsoft.Notes.exe"))
        folder = make_database(os.path.join(work, "notes"))
        starts = []
        done = threading.Event()

        def keep_open():
            process = None
            while not done.is_set():
                if process is None or process.poll() is not None:
                    if process is not None:
                        time.sleep(1.5)
                    process = subprocess.Popen([stand_in, "-n", "600", "127.0.0.1"], stdout=subprocess.DEVNULL)
                    starts.append(process)
                time.sleep(0.05)
            process.kill()

        thread = threading.Thread(target=keep_open)
        thread.start()
        time.sleep(0.5)
        begin = time.monotonic()
        answers = run(exe, [call(1, "edit_sticky_note", {"id": NOTE, "newText": "a"})], folder=folder,
                      settings={"StickyNotes__AllowChanges": "true"})
        waited = time.monotonic() - begin
        closed = len(starts) - 1
        done.set()
        thread.join()
        return answers + [f"closed the app: {closed > 0}", f"waited for a quiet app: {waited > 2.5}"] + dump(folder)


def app_never_opens(exe):
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
        stand_in = shutil.copy(r"C:\Windows\System32\PING.EXE", os.path.join(work, "Microsoft.Notes.exe"))
        folder = make_database(os.path.join(work, "notes"))
        process = subprocess.Popen([stand_in, "-n", "600", "127.0.0.1"], stdout=subprocess.DEVNULL)
        answers = run(exe, [call(1, "edit_sticky_note", {"id": NOTE, "newText": "a"})], folder=folder,
                      settings={"StickyNotes__AllowChanges": "true"})
        return answers + [f"closed the app: {process.poll() is not None}"] + dump(folder)


def interrupted(exe):
    """Stops the server while it waits for the app to open again, after the change was saved.

    Leaves out the answer: the exe from before the native build drops it, and the native one sends it.
    """
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
        stand_in = shutil.copy(r"C:\Windows\System32\PING.EXE", os.path.join(work, "Microsoft.Notes.exe"))
        folder = make_database(os.path.join(work, "notes"))
        process = subprocess.Popen([stand_in, "-n", "600", "127.0.0.1"], stdout=subprocess.DEVNULL)
        server = Server(exe, folder, {"StickyNotes__AllowChanges": "true"})
        server.send(call(1, "edit_sticky_note", {"id": NOTE, "newText": "a"}))
        process.wait(60)
        time.sleep(3)
        begin = time.monotonic()
        rest = [line for line in server.interrupt() if line.startswith("exit")]
        return rest + [f"finished before it stopped: {time.monotonic() - begin > 3}"] + dump(folder)


def interrupted_when_idle(exe):
    server = Server(exe)
    return [server.ask(request(1, "ping")), *server.interrupt()]


def four_servers(exe):
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
        folder = make_database(os.path.join(work, "notes"))
        with ThreadPoolExecutor() as pool:
            results = list(pool.map(
                lambda t: run(exe, [call(1, "edit_sticky_note", {"id": NOTE, "newText": "same"})], folder=folder,
                              settings={"StickyNotes__AllowChanges": "true"}), range(4)))
        texts = [line for line in dump(folder) if line.startswith("live")]
        return sorted(str("isError" in r[0]) for r in results) + texts


def compare(name, new_lines, old_lines, show=False):
    new_lines, old_lines = ([normalize(line) for line in lines] for lines in (new_lines, old_lines))
    if new_lines == old_lines:
        print(f"same       {name} ({len(new_lines)} lines)")
        if show:
            print("\n".join(f"             {line[:230]}" for line in new_lines if not line.startswith(("live", "backup", "exit"))))
        return 0
    print(f"DIFFERENT  {name}")
    for index in range(max(len(new_lines), len(old_lines))):
        a, b = (lines[index] if index < len(lines) else "(nothing)" for lines in (new_lines, old_lines))
        if a != b:
            print(f"    line {index}\n      old: {b}\n      new: {a}")
    return 1


def compare_together(scenarios, new, old, show=False):
    with ThreadPoolExecutor(6) as pool:
        started = [(name, pool.submit(start, new), pool.submit(start, old)) for name, start in scenarios.items()]
        return sum(compare(name, new_lines.result(), old_lines.result(), show) for name, new_lines, old_lines in started)


def main():
    new, old = (os.path.abspath(path) for path in sys.argv[1:3])
    print(f"new {os.path.getsize(new):,} bytes, old {os.path.getsize(old):,} bytes")
    different = 0
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as work:
        scenarios = read_scenarios(work)
        for name, settings in start_failures().items():
            scenarios[name] = lambda exe, s=settings: [
                "starts" if Server(exe, settings=s).process.wait(30) == 0 else "fails to start"]
        different += compare_together(scenarios, new, old)
    if "--writes" in sys.argv:
        if os.environ.get("GITHUB_ACTIONS") != "true":
            sys.exit("The write path closes the real Sticky Notes app. Run --writes only in CI.")
        create_call = call(1, "create_sticky_note", {"text": "a"})
        different += compare_together(write_scenarios(), new, old, True)
        scenarios = {
            "write tools don't exist in ReadOnly": lambda exe: run(exe, [create_call], settings={"StickyNotes__Mode": "ReadOnly"}),
            "the app is open and comes back": app_scenario,
            "the app doesn't open again": app_never_opens,
            "stopped during a change": interrupted,
            "stopped when idle": interrupted_when_idle,
            "four servers take turns": four_servers}
        for name, start in scenarios.items():
            different += compare(name, start(new), start(old), True)
    print(f"{different} scenario(s) differ")
    sys.exit(1 if different else 0)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8", line_buffering=True)
    main()
