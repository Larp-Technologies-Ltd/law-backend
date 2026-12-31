#!/usr/bin/env python3
"""Check the production AI quota against a private stub API and empty PostgreSQL."""

import http.client
import json
import re
import secrets
import subprocess
import tempfile
import threading
import time
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from contextlib import closing, contextmanager
from pathlib import Path

API = Path(__file__).resolve().parents[2] / "src/Law.Api"
CLIENTS = 100
BODY = json.dumps({
    "messages": [{"role": "user", "content": "Synthetic quota check"}],
    "country": "UA", "interfaceLanguage": "en", "model": "stub",
})
EMPTY = (404, "No documents in the library matched the question and filters.")
BUSY = (429, "Too many concurrent AI requests.")
LIMIT = (429, "AI request limit exceeded.")


def docker(*args, **kwargs):
    return subprocess.check_output(
        ["docker", "--host=unix:///var/run/docker.sock", *args], text=True, **kwargs
    ).strip()


@contextmanager
def database():
    password = secrets.token_hex(24)
    container = docker(
        "run", "--rm", "-d", "-p", "127.0.0.1::5432", "--env-file", "/dev/stdin",
        "postgres:17-alpine", input=f"POSTGRES_PASSWORD={password}\n",
    )
    try:
        address = docker("port", container, "5432/tcp")
        match = re.fullmatch(r"127\.0\.0\.1:(\d+)", address)
        if not match:
            raise RuntimeError("Expected a private PostgreSQL port")
        for _ in range(60):
            try:
                docker("exec", container, "pg_isready", "-h", "127.0.0.1", "-U", "postgres")
                break
            except subprocess.CalledProcessError as exc:
                if exc.returncode not in (1, 2):
                    raise
                time.sleep(0.25)
        else:
            raise TimeoutError("PostgreSQL startup")
        yield (f"Host=127.0.0.1;Port={match[1]};Database=postgres;"
               f"Username=postgres;Password={password}")
    finally:
        docker("rm", "-f", "-v", container)


@contextmanager
def server(connection):
    key = secrets.token_hex(32)
    env = {
        "ASPNETCORE_ENVIRONMENT": "Production",
        "ASPNETCORE_URLS": "http://127.0.0.1:0",
        "ConnectionStrings__DefaultConnection": connection,
        "Database__AutoMigrate": "true",
        "AI__AccessKey": key, "AI__Provider": "stub",
        "Chats__Enabled": "false", "WebSearch__Enabled": "false",
        "Logging__LogLevel__Microsoft.Hosting.Lifetime": "Information",
    }
    with tempfile.TemporaryDirectory() as folder:
        log = Path(folder) / "startup.log"
        with log.open("wb") as output, subprocess.Popen(
            ["dotnet", "bin/Release/net11.0/Law.Api.dll"], cwd=API, env=env,
            stdout=output, stderr=subprocess.STDOUT,
        ) as process:
            try:
                for _ in range(300):
                    if process.poll() is not None:
                        raise RuntimeError(f"API exited with code {process.returncode}")
                    match = re.search(rb"Now listening on: http://127\.0\.0\.1:(\d+)\s", log.read_bytes())
                    if match:
                        yield process, int(match[1]), key
                        return
                    time.sleep(0.1)
                raise TimeoutError("API startup")
            finally:
                process.terminate()
                try:
                    process.wait(timeout=5)
                except subprocess.TimeoutExpired:
                    process.kill()


def main():
    gate = threading.Barrier(CLIENTS, timeout=15)
    with database() as connection, server(connection) as (process, port, key):
        def ask(_):
            # Connect before releasing the burst. HTTPConnection never follows redirects.
            with closing(http.client.HTTPConnection("127.0.0.1", port, timeout=15)) as client:
                client.connect()
                gate.wait()
                if process.poll() is not None:
                    raise RuntimeError("Private API stopped")
                client.request("POST", "/api/ai/ask", BODY, {
                    "Content-Type": "application/json", "Accept-Language": "en", "X-API-Key": key,
                })
                with client.getresponse() as response:
                    if response.status not in (404, 429):
                        return response.status, ""
                    return response.status, json.load(response)["message"]

        with ThreadPoolExecutor(CLIENTS) as pool:
            counts = Counter(pool.map(ask, range(CLIENTS)))

    admitted = counts[EMPTY] + counts[BUSY]
    unexpected = sum(n for result, n in counts.items() if result not in (EMPTY, BUSY, LIMIT))
    errors = sum(n for (status, _), n in counts.items() if 500 <= status < 600)
    print(f"POST /api/ai/ask: {CLIENTS} clients, 404={counts[EMPTY]}, "
          f"429 (concurrency)={counts[BUSY]}, 429 (quota)={counts[LIMIT]}, "
          f"admitted={admitted}, 5xx={errors}, unexpected={unexpected}")
    return 0 if counts[EMPTY] and admitted <= 10 and not unexpected else 1


if __name__ == "__main__":
    raise SystemExit(main())
