#!/usr/bin/env python3
"""MiMo local usage counter (the data source behind the Beacon mimo.usage "usage endpoint" connection).

Background: Xiaomi's official API exposes no quota endpoint (re-checked 2026-10-10: 7 endpoints 404, no
rate-limit headers), so Beacon switched to local counting by user order "the model count must not take quota
slots". Local MiMo calls through the free litellm chain land in /tmp/relay_req.log (one line per request,
`PATH=... MODEL=<name>`) — the litellm.log access lines carry no model name (measured), so relay_req.log is
the counting source; litellm.log only provides the mimo line count inside the window as a rough reference.

Usage: mimo-counter [--port 18082] [--models mimo-v2.6-flash-free] [--window 60] [--relay-log /tmp/relay_req.log]
Wiring: Windows Beacon settings -> Connections -> Xiaomi MiMo -> usage endpoint = http://192.168.5.188:18082/usage
Note: the relay log has no timestamps; the window = the last N minutes observed by the counter; total = the
calls observed while the counter has been alive (log rotate/truncation does not roll total back — the
historical lines were real calls, the source log just no longer holds them).
"""
from __future__ import annotations

import argparse
import json
import re
import sys
import threading
import time
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

_MODEL_RE = re.compile(r"MODEL=([^\s]+)")
_TS_FMTS = ("%Y-%m-%dT%H:%M:%S", "%Y-%m-%d %H:%M:%S", "%Y/%m/%d %H:%M:%S")


def _parse_ts(line: str) -> datetime | None:
    for fmt in _TS_FMTS:
        match = re.search(r"\d{4}[-/]\d{2}[-/]\d{2}[T ]\d{2}:\d{2}:\d{2}", line)
        if match:
            try:
                return datetime.strptime(match.group(0).replace("T", " "), fmt.replace("T", " "))
            except ValueError:
                continue
    return None


class Counter:
    def __init__(self, models: list[str], window_minutes: int, relay_log: Path | None):
        self.models = [m.lower() for m in models]
        self.window = window_minutes * 60
        self.relay_log = relay_log
        self._lock = threading.Lock()
        self._total = 0
        self._recent: list[float] = []  # observation timestamps (~ request time, tail delay of seconds)
        self._last_seen: str | None = None
        self._started = time.time()

    def _matches(self, model: str) -> bool:
        model = model.lower()
        return any(model == m or model.startswith(m) or m in model for m in self.models)

    def bootstrap(self) -> tuple[int, int] | None:
        """Full scan of relay_req.log at startup for the cumulative count; returns (inode, offset) for _tail to resume from —
        otherwise _tail's first scan counts the same file twice (2026-10-10 evidence: 456 lines counted as 912)."""
        if self.relay_log and self.relay_log.is_file():
            try:
                inode = self.relay_log.stat().st_ino
            except FileNotFoundError:
                return None
            with self.relay_log.open("r", encoding="utf-8", errors="replace") as handle:
                for line in handle:
                    match = _MODEL_RE.search(line)
                    if match and self._matches(match.group(1)):
                        self._total += 1
                return inode, handle.tell()
        return None

    def _observe(self, line: str) -> None:
        match = _MODEL_RE.search(line)
        if not match or not self._matches(match.group(1)):
            return
        now = time.time()
        with self._lock:
            self._total += 1
            self._recent.append(now)
            self._last_seen = datetime.now(timezone.utc).astimezone().isoformat(timespec="seconds")

    def _tick(self) -> None:
        """Drop entries outside the window."""
        while True:
            time.sleep(30)
            cutoff = time.time() - self.window
            with self._lock:
                self._recent = [t for t in self._recent if t >= cutoff]

    def snapshot(self) -> dict:
        cutoff = time.time() - self.window
        with self._lock:
            recent = [t for t in self._recent if t >= cutoff]
            return {
                "total_calls": self._total,
                "window_calls": len(recent),
                "window_minutes": self.window // 60,
                "model": self.models[0] if len(self.models) == 1 else ",".join(self.models),
                "last_seen": self._last_seen,
                "source": "relay_req.log（模型名逐行计数）+ 观测时间戳；窗口=近N分钟观测到的调用",
                "started": datetime.fromtimestamp(self._started, timezone.utc).astimezone().isoformat(timespec="seconds"),
            }


def _tail(path: Path, counter: Counter, resume: tuple[int, int] | None) -> None:
    """A new file/rotate/truncate re-reads everything from the start; continuing reads use the tracked offset.

    Truncation detection (2026-10-10 verified bug): when the relay log was truncated in place (inode unchanged),
    the old implementation's seek(0,2) stopped at the old EOF, the offset was forever larger than the file
    size, and every new line was missed (count stuck at 0). Now "inode changed or size < tracked offset"
    decides a restart; the historical lines counted before the truncation stay in total (they were real
    calls) and are not rolled back because the log was lost.
    resume = bootstrap's (inode, offset): the startup full count happens once, _tail continues from there.
    """
    inode, offset = resume if resume is not None else (None, 0)
    while True:
        try:
            stat = path.stat()
        except FileNotFoundError:
            time.sleep(1)
            continue
        if stat.st_ino != inode or stat.st_size < offset:  # first appearance/rotate/truncate: read everything from the start
            inode = stat.st_ino
            with path.open("r", encoding="utf-8", errors="replace") as handle:
                for line in handle:
                    counter._observe(line)
                offset = handle.tell()
        else:  # incremental continuation of the same file
            with path.open("r", encoding="utf-8", errors="replace") as handle:
                handle.seek(offset)
                while True:
                    current = path.stat()
                    if current.st_ino != inode or current.st_size < offset:
                        break  # rotate/truncate: back to the outer loop to re-read from the start
                    line = handle.readline()
                    if not line:
                        time.sleep(0.5)
                        continue
                    offset = handle.tell()
                    counter._observe(line)


def main() -> int:
    parser = argparse.ArgumentParser(description="MiMo 本机用量计数器（Beacon 用量端点数据源）")
    parser.add_argument("--port", type=int, default=18082)
    parser.add_argument("--models", default="mimo-v2.6-flash-free", help="模型名（逗号分隔，子串匹配）")
    parser.add_argument("--window", type=int, default=60, help="窗口分钟数")
    parser.add_argument("--relay-log", default="/tmp/relay_req.log")
    args = parser.parse_args()

    counter = Counter(
        [m.strip() for m in args.models.split(",") if m.strip()],
        args.window,
        Path(args.relay_log),
    )

    class Handler(BaseHTTPRequestHandler):
        def do_GET(self) -> None:  # noqa: N802
            if self.path.rstrip("/") in ("", "/usage"):
                body = json.dumps(counter.snapshot(), ensure_ascii=False, indent=2).encode("utf-8")
                self.send_response(200)
                self.send_header("Content-Type", "application/json; charset=utf-8")
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)
            else:
                self.send_response(404)
                self.end_headers()

        def log_message(self, *_args) -> None:
            pass

    threading.Thread(target=counter._tick, daemon=True).start()
    if counter.relay_log:
        resume = counter.bootstrap()
        threading.Thread(target=_tail, args=(counter.relay_log, counter, resume), daemon=True).start()
        source = counter.relay_log
    else:
        resume = None
        source = None

    print(f"mimo-counter :{args.port} 模型={counter.models} 窗口={args.window}分 源={source} 累计={counter._total}")
    ThreadingHTTPServer(("0.0.0.0", args.port), Handler).serve_forever()
    return 0


if __name__ == "__main__":
    sys.exit(main())
