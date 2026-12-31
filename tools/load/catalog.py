#!/usr/bin/env python3
"""Bounded local-only concurrent catalog API load check."""

from __future__ import annotations

import argparse
import concurrent.futures
import http.client
import math
import threading
import time
from urllib.parse import urlsplit

CLIENTS = 100
REQUESTS_PER_CLIENT = 10
PATHS = (
    "/api/countries",
    "/api/topics?country=UA",
    "/api/documents?country=UA",
    "/api/articles?language=en",
    "/api/glossary?country=UA&language=uk",
    "/api/documents?page=0",
)
EXPECTED = {"/api/documents?page=0": 400}


def percentile(values: list[float], percent: int) -> float:
    ordered = sorted(values)
    if len(ordered) == 1:
        return ordered[0]
    position = (len(ordered) - 1) * percent / 100
    lower = math.floor(position)
    upper = math.ceil(position)
    return ordered[lower] + (ordered[upper] - ordered[lower]) * (position - lower)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", required=True, help="Local API base URL, e.g. http://127.0.0.1:8080")
    parser.add_argument("--timeout", type=float, default=10.0, help="Per-request timeout in seconds")
    args = parser.parse_args()

    parsed = urlsplit(args.url)
    if (
        parsed.scheme != "http"
        or parsed.hostname != "127.0.0.1"
        or parsed.username is not None
        or parsed.password is not None
        or parsed.path not in ("", "/")
        or parsed.query
        or parsed.fragment
        or parsed.port is None
        or not 1 <= parsed.port <= 65535
    ):
        parser.error("--url must be exactly http://127.0.0.1:PORT")
    if not math.isfinite(args.timeout) or args.timeout <= 0:
        parser.error("--timeout must be a positive finite number")

    port = parsed.port
    stop = threading.Event()

    def get(connection: http.client.HTTPConnection, path: str) -> tuple[int, float, str | None]:
        started = time.perf_counter()
        try:
            connection.request("GET", path, headers={"Connection": "keep-alive"})
            response = connection.getresponse()
            status = response.status
            response.read()
            if 300 <= status < 400:
                stop.set()
                return status, time.perf_counter() - started, "redirect refused"
            expected = EXPECTED.get(path, 200)
            error = None if status == expected else f"expected HTTP {expected}, got {status}"
            return status, time.perf_counter() - started, error
        except Exception as exc:
            stop.set()
            return 0, time.perf_counter() - started, f"{type(exc).__name__}: {exc}"

    # Warm each persistent connection before timing. Abort on any non-contract
    # response; warm-up requests are excluded from reported metrics.
    connections = [
        http.client.HTTPConnection("127.0.0.1", port, timeout=args.timeout)
        for _ in range(CLIENTS)
    ]
    try:
        for index, connection in enumerate(connections):
            status, _, error = get(connection, PATHS[index % len(PATHS)])
            if error:
                print(f"warm-up failed: {PATHS[index % len(PATHS)]}: HTTP {status}; {error}")
                return 1

        gate = threading.Barrier(CLIENTS + 1)

        def client_run(index: int) -> list[tuple[str, int, float, str | None]]:
            connection = connections[index]
            results = []
            gate.wait()
            for request_index in range(REQUESTS_PER_CLIENT):
                path = PATHS[(index * REQUESTS_PER_CLIENT + request_index) % len(PATHS)]
                status, elapsed, error = get(connection, path)
                results.append((path, status, elapsed, error))
            return results

        with concurrent.futures.ThreadPoolExecutor(max_workers=CLIENTS) as executor:
            futures = [executor.submit(client_run, i) for i in range(CLIENTS)]
            start = time.perf_counter()
            gate.wait()
            results = [item for future in futures for item in future.result()]
            duration = time.perf_counter() - start
    finally:
        for connection in connections:
            connection.close()

    latencies = [row[2] for row in results]
    errors = [row for row in results if row[3]]
    statuses: dict[int, int] = {}
    for _, status, _, _ in results:
        statuses[status] = statuses.get(status, 0) + 1

    print(f"requests: {len(results)} ({CLIENTS} clients × {REQUESTS_PER_CLIENT})")
    print(f"duration: {duration:.3f}s")
    print(f"throughput: {len(results) / duration:.2f} requests/s")
    print(f"latency: p50={percentile(latencies, 50) * 1000:.2f}ms "
          f"p95={percentile(latencies, 95) * 1000:.2f}ms "
          f"p99={percentile(latencies, 99) * 1000:.2f}ms")
    print("statuses: " + ", ".join(f"{status}={count}" for status, count in sorted(statuses.items())))
    print(f"errors: {len(errors)}")
    for path, status, _, error in errors:
        print(f"  {path}: HTTP {status}; {error}")
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
