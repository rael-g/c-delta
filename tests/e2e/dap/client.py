import json
import os
import queue
import subprocess
import sys
import threading
import time

TIMEOUT = 60
SHORT_TIMEOUT = 20
POLL = 0.2


def frame(message):
    body = json.dumps(message).encode()
    return b"Content-Length: %d\r\n\r\n" % len(body) + body


class Session:
    def __init__(self, argv, cwd=None):
        self.process = subprocess.Popen(argv, stdin=subprocess.PIPE, stdout=subprocess.PIPE, cwd=cwd)
        self.messages = queue.Queue()
        self.seen = []
        self.sequence = 0
        self.descendants = set()
        threading.Thread(target=self._read, daemon=True).start()

    def _read(self):
        stream = self.process.stdout
        while True:
            length = None
            while True:
                line = stream.readline()
                if not line:
                    self.messages.put(None)
                    return
                line = line.strip()
                if not line:
                    break
                if line.lower().startswith(b"content-length:"):
                    length = int(line.split(b":")[1])
            self.messages.put(json.loads(stream.read(length)))

    def request(self, command, arguments=None):
        self.sequence += 1
        message = {"seq": self.sequence, "type": "request", "command": command}
        if arguments is not None:
            message["arguments"] = arguments
        self.process.stdin.write(frame(message))
        self.process.stdin.flush()
        return self.sequence

    def _take(self, matches, timeout):
        deadline = time.time() + timeout
        for index, message in enumerate(self.seen):
            if matches(message):
                return self.seen.pop(index)
        while time.time() < deadline:
            self.track()
            try:
                message = self.messages.get(timeout=POLL)
            except queue.Empty:
                continue
            if message is None:
                raise EOFError("the adapter closed its output")
            if matches(message):
                return message
            self.seen.append(message)
        raise TimeoutError("timed out; saw " + json.dumps(self.seen)[-2000:])

    def response(self, sequence, timeout=TIMEOUT):
        return self._take(lambda m: m.get("type") == "response" and m.get("request_seq") == sequence, timeout)

    def event(self, name, timeout=TIMEOUT):
        return self._take(lambda m: m.get("type") == "event" and m.get("event") == name, timeout)

    def call(self, command, arguments=None, timeout=TIMEOUT):
        reply = self.response(self.request(command, arguments), timeout)
        if not reply.get("success"):
            raise RuntimeError(command + " failed: " + json.dumps(reply))
        return reply.get("body", {})

    def track(self):
        found = {self.process.pid}
        changed = True
        while changed:
            changed = False
            for entry in os.listdir("/proc"):
                if not entry.isdigit() or int(entry) in found:
                    continue
                try:
                    with open("/proc/%s/stat" % entry) as stat:
                        parent = int(stat.read().rsplit(")", 1)[1].split()[1])
                except (OSError, ValueError, IndexError):
                    continue
                if parent in found:
                    found.add(int(entry))
                    changed = True
        self.descendants |= found - {self.process.pid}

    def leftovers(self):
        alive = []
        for pid in self.descendants | {self.process.pid}:
            try:
                os.kill(pid, 0)
            except ProcessLookupError:
                continue
            with open("/proc/%d/stat" % pid) as stat:
                if stat.read().rsplit(")", 1)[1].split()[0] == "Z":
                    continue
            alive.append(pid)
        return alive

    def stop(self):
        self.track()
        for pid in self.leftovers():
            try:
                os.kill(pid, 9)
            except ProcessLookupError:
                pass


def locals_of(session, thread):
    frames = session.call("stackTrace", {"threadId": thread})["stackFrames"]
    scopes = session.call("scopes", {"frameId": frames[0]["id"]})["scopes"]
    table = {}
    for scope in scopes:
        for variable in session.call("variables", {"variablesReference": scope["variablesReference"]})["variables"]:
            table[variable["name"]] = variable["value"]
    return frames[0], table


def run(argv, launch, breakpoints, stop_in, expected, cwd=None):
    session = Session(argv, cwd)
    failed = None
    try:
        session.call("initialize", {"adapterID": "cdelta", "linesStartAt1": True, "columnsStartAt1": True, "pathFormat": "path"})
        launched = session.request("launch", launch)
        session.event("initialized")
        for path, lines in breakpoints.items():
            placed = session.call("setBreakpoints", {"source": {"path": path}, "breakpoints": [{"line": line} for line in lines]})
            if not all(item.get("verified") for item in placed["breakpoints"]):
                raise RuntimeError("breakpoint not verified: " + json.dumps(placed))
        session.call("configurationDone")
        reply = session.response(launched)
        if not reply.get("success"):
            raise RuntimeError("launch failed: " + json.dumps(reply))
        stopped = session.event("stopped")
        frame_, table = locals_of(session, stopped["body"]["threadId"])
        print("frame", frame_["name"], frame_["line"])
        if stop_in not in frame_["name"]:
            raise AssertionError("stopped in %s, expected a frame with %s" % (frame_["name"], stop_in))
        for name, needle in expected.items():
            value = table.get(name)
            print(name, "=", value)
            if value is None or needle not in value:
                raise AssertionError("%s is %r, expected it to contain %r" % (name, value, needle))
        session.call("continue", {"threadId": stopped["body"]["threadId"]})
        session.event("exited")
        if any(m.get("event") == "stopped" for m in session.seen):
            raise AssertionError("the program stopped again: " + json.dumps(session.seen)[-1000:])
        session.call("disconnect")
        session.process.stdin.close()
        session.process.wait(SHORT_TIMEOUT)
    except BaseException as error:
        failed = error
    session.track()
    left = session.leftovers()
    session.stop()
    if failed is not None:
        print("FAILED:", type(failed).__name__, failed)
        return 1
    if left:
        print("processes left behind:", left)
        return 1
    return 0


if __name__ == "__main__":
    spec = json.loads(sys.argv[1])
    sys.exit(run(spec["argv"], spec["launch"], spec["breakpoints"], spec["stopIn"], spec["expected"], spec.get("cwd")))
