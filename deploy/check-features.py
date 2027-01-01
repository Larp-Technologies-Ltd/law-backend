"""Production feature preflight. No network unless --chats --discover."""

import argparse
import hashlib
import http.client
import json
import os
import re
import sys
from urllib.parse import urlsplit


def https_url(value):
    if not isinstance(value, str) or re.search(r"[\s\\?#]", value) or not value.isprintable():
        return False
    try:
        url = urlsplit(value)
        return (url.scheme == "https" and bool(url.hostname) and url.username is None
                and url.port != 0 and not url.netloc.endswith(":"))
    except ValueError:
        return False


def discover(authority):
    try:
        url = urlsplit(authority)
        connection = http.client.HTTPSConnection(url.hostname, url.port, timeout=5)
        try:
            connection.request("GET", url.path.rstrip("/") + "/.well-known/openid-configuration")
            with connection.getresponse() as response:
                if response.status != 200:
                    return False
                body = response.read(262145)
                if len(body) > 262144:
                    return False
                data = json.loads(body)
                return (isinstance(data, dict) and data.get("issuer") == authority
                        and https_url(data.get("jwks_uri")))
        finally:
            connection.close()
    except (OSError, http.client.HTTPException, ValueError, RecursionError):
        return False


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    for flag in ("chats", "brave", "nvidia", "bridge", "discover"):
        parser.add_argument("--" + flag, action="store_true")
    if any("=" in arg for arg in sys.argv[1:]):
        parser.error("Flags take no values")
    args, unknown = parser.parse_known_args()
    if unknown or not (args.chats or args.brave or args.nvidia or args.bridge) or (args.discover and not args.chats):
        parser.error("Select --chats, --brave, --nvidia or --bridge; --discover requires --chats")

    errors = []

    def check(name, valid=bool):
        value = os.getenv(name, "")
        if not value.strip() or not value.isprintable() or not valid(value):
            errors.append(name)
        return value

    check("AI__AccessKey", lambda s: len(s) >= 32)
    if args.chats:
        check("Chats__Enabled", lambda s: s.lower() == "true")
        authority = check("Chats__Authority", https_url)
        check("Chats__Audience")
        check("Chats__RetentionDays", lambda s: re.fullmatch("[0-9]{1,3}", s) and 1 <= int(s) <= 365)
    if args.brave:
        check("WebSearch__Enabled", lambda s: s.lower() == "true")
        check("WebSearch__ApiKey")
    if args.nvidia:
        check("AI__Provider", lambda s: s.lower() == "nvidia")
        check("AI__Nvidia__ApiKey")
    if args.bridge:
        check("Bridge__Enabled", lambda s: s.lower() == "true")
        if os.getenv("Bridge__ConsentAudience"):
            check("Bridge__ConsentAudience", lambda s: s != os.getenv("Chats__Audience")
                  and not any(c.isspace() for c in s))
        check("Bridge__RetentionHours", lambda s: re.fullmatch("[0-9]{1,3}", s) and 1 <= int(s) <= 168)
        agents = {}
        for name in dict(os.environ):
            if not name.startswith("Bridge__Agents__"):
                continue
            parts = name.split("__")
            if len(parts) != 4 or parts[3] not in ("Key", "Targets"):
                errors.append(name)
                continue
            agents.setdefault(parts[2], {})[parts[3]] = os.environ[name]
        service_keys = {os.environ.get(name) for name in (
            "AI__AccessKey", "AI__Nvidia__ApiKey", "WebSearch__ApiKey")} - {None, ""}
        hashes = set()
        for agent, settings in agents.items():
            key = settings.get("Key", "")
            targets = [target.strip() for target in settings.get("Targets", "").split(",")]
            if (not re.fullmatch("[a-z][a-z0-9-]{0,31}", agent)
                    or not 32 <= len(key) <= 256
                    or not key.isprintable()
                    or not key.isascii()
                    or key != key.strip()
                    or any(not target for target in targets)
                    or len(targets) != len(set(targets))):
                errors.append("Bridge__Agents__" + agent)
            if key in service_keys:
                errors.append("Bridge__Agents__" + agent)
            # Do not print hashes or keys; preflight only mirrors startup uniqueness checks.
            digest = hashlib.sha256(key.encode()).digest()
            if digest in hashes:
                errors.append("Bridge__Agents__" + agent)
            hashes.add(digest)
        for agent, settings in agents.items():
            targets = [target.strip() for target in settings.get("Targets", "").split(",")]
            if any(target == agent or target not in agents for target in targets):
                errors.append("Bridge__Agents__" + agent)
        if "orchestrator" not in agents or len(agents) < 2:
            errors.append("Bridge__Agents")
    if args.nvidia or (args.chats and os.getenv("AI__DefaultModel")):
        check("AI__DefaultModel", lambda s: len(s.encode("utf-16-le")) <= 256
              and (not args.nvidia or s.strip().lower() != "stub"))

    if errors:
        print("Missing or invalid:", ", ".join(errors))
        return 1
    if args.discover and not discover(authority):
        print("OIDC discovery failed")
        return 1
    print("Preflight OK")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
