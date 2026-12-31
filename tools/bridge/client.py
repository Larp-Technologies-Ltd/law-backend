"""Server-side Law Bridge client and manual orchestrator (Python 3.10+)."""

import argparse
import http.client
import ipaddress
import json
import os
import re
import sys
from urllib.parse import urlsplit


class BridgeError(Exception):
    pass


def _loopback(host):
    if host == "localhost":
        return True
    try:
        return ipaddress.ip_address(host).is_loopback
    except ValueError:
        return False


def _request(method, path, expected, payload=None):
    key = os.environ.get("LAW_AGENT_KEY", "")
    if not key or not key.isascii() or not key.isprintable() or key != key.strip():
        raise BridgeError("Invalid LAW_AGENT_KEY")
    try:
        url = urlsplit(os.environ.get("LAW_BRIDGE_URL", ""))
        host, port = url.hostname, url.port
    except ValueError:
        raise BridgeError("Invalid LAW_BRIDGE_URL") from None
    if (not host or url.username is not None or url.query or url.fragment
            or url.path not in ("", "/") or "%" in host or "\\" in host):
        raise BridgeError("Expected LAW_BRIDGE_URL to be an origin")
    if url.scheme == "https":
        connection = http.client.HTTPSConnection
    elif url.scheme == "http" and _loopback(host):
        connection = http.client.HTTPConnection
    else:
        raise BridgeError("HTTPS required outside loopback")

    headers = {"X-Agent-Key": key}
    body = None
    if payload is not None:
        body = json.dumps(payload).encode()
        headers["Content-Type"] = "application/json"
    try:
        conn = connection(host, port, timeout=15)
        try:
            conn.request(method, "/api/bridge/" + path, body, headers)
            response = conn.getresponse()
            if response.status != expected:
                raise BridgeError(f"{method}: HTTP {response.status}")
            if expected != 204:
                return json.loads(response.read())
        finally:
            conn.close()
    except (OSError, http.client.HTTPException, ValueError, OverflowError):
        raise BridgeError(f"{method}: connection or response error") from None


def send(summary, recipient="orchestrator", thread_id=None):
    if (not isinstance(summary, str) or not 1 <= len(summary.strip()) <= 2000
            or any(c in summary for c in "\x00\x01\x02\x03\x04\x05\x06\x07\x08\x0b\x0c\x0e\x0f"
                   "\x10\x11\x12\x13\x14\x15\x16\x17\x18\x19\x1a\x1b\x1c\x1d\x1e\x1f\x7f")):
        raise BridgeError("Summary must contain 1–2000 characters without control characters")
    if not isinstance(recipient, str) or not recipient.strip():
        raise BridgeError("Recipient is required")
    if thread_id is not None and (not isinstance(thread_id, str)
            or not re.fullmatch(r"[A-Fa-f0-9]{8}(?:-[A-Fa-f0-9]{4}){3}-[A-Fa-f0-9]{12}", thread_id)
            or thread_id == "00000000-0000-0000-0000-000000000000"):
        raise BridgeError("threadId must be a nonempty UUID")
    payload = {"summary": summary, "recipient": recipient}
    if thread_id is not None:
        payload["threadId"] = thread_id
    result = _request("POST", "briefs", 201, payload)
    if not isinstance(result, dict) or not result.get("id") or not result.get("threadId"):
        raise BridgeError("Invalid delivery receipt")
    return result


def inbox():
    items = _request("GET", "inbox", 200)
    if not isinstance(items, list) or not all(isinstance(b, dict) for b in items):
        raise BridgeError("Invalid inbox")
    return items


def ack(id):
    if not isinstance(id, str) or not re.fullmatch(
            r"[A-Fa-f0-9]{8}(?:-[A-Fa-f0-9]{4}){3}-[A-Fa-f0-9]{12}", id):
        raise BridgeError("Invalid brief ID")
    _request("DELETE", f"inbox/{id}", 204)


def report():
    return [b for b in inbox() if b.get("recipient") == "orchestrator"]


def forward(id, recipient, summary):
    original = next((b for b in report() if str(b.get("id")) == str(id)), None)
    if not original or not original.get("threadId"):
        raise BridgeError("No matching orchestrator brief with a thread")
    if recipient.strip().casefold() == "orchestrator":
        raise BridgeError("Choose a different recipient")
    if len(summary.strip()) >= len(original.get("summary", "").strip()):
        raise BridgeError("Provide a shorter summary on stdin")
    sent = send(summary, recipient, original["threadId"])
    try:
        ack(id)
    except BridgeError:
        raise BridgeError("Sent, but ack failed. Check inbox and retry ack only.") from None
    return sent


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    post = commands.add_parser("send", help="read summary from stdin")
    post.add_argument("--recipient", default="orchestrator")
    post.add_argument("--thread-id")
    commands.add_parser("inbox")
    commands.add_parser("ack").add_argument("id")
    commands.add_parser("report", help="show orchestrator inbox locally")
    relay = commands.add_parser("forward", help="read shorter summary from stdin")
    relay.add_argument("id")
    relay.add_argument("recipient")
    args = parser.parse_args()
    try:
        if args.command == "send":
            result = send(sys.stdin.read().strip(), args.recipient, args.thread_id)
        elif args.command == "forward":
            result = forward(args.id, args.recipient, sys.stdin.read().strip())
        elif args.command == "ack":
            ack(args.id)
            return 0
        else:
            result = report() if args.command == "report" else inbox()
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0
    except BridgeError as exc:
        print(exc, file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
