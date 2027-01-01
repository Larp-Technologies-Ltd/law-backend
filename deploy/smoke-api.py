#!/usr/bin/env python3
"""Verify deployed routes. Use --require-ua after importing the Ukrainian content."""

import argparse
import http.client
import json
import re
import sys
from urllib.parse import urlencode, urlsplit
from uuid import UUID, uuid4


TIMEOUT = 15
SLUG = "information-request-or-citizen-appeal"


def https_base(value):
    try:
        url = urlsplit(value)
        if ((url.scheme == "https" or (url.scheme == "http" and url.hostname == "127.0.0.1"))
                and url.hostname and url.username is None
                and not url.query and not url.fragment and url.port != 0
                and value.isascii() and all(32 < ord(c) < 127 for c in value)):
            return url
    except ValueError:
        pass
    raise argparse.ArgumentTypeError("Expected HTTPS URL without credentials, query or fragment")


def valid_page(data):
    return (isinstance(data, dict) and isinstance(data.get("items"), list)
            and type(data.get("total")) is int and data["total"] >= len(data["items"])
            and bool(data["items"]) == (data["total"] > 0))


def valid_scope(scope):
    return (isinstance(scope, dict)
            and all(isinstance(scope.get(key), str) and re.fullmatch("[a-zA-Z]{2}", scope[key])
                    for key in ("country", "language")))


class Smoke:
    def __init__(self, base, require_ua):
        self.base = base
        self.require_ua = require_ua
        self.count = 0
        self.failed = 0

    def check(self, route, validate=None, *, expected=200, body=None, label=None):
        method = "GET" if body is None else "POST"
        headers = {"User-Agent": "Law-API-Deployment-Check/1.0"}
        if body is not None:
            headers["Content-Type"] = "application/json"
        self.count += 1
        status = "no response"
        passed = False
        data = None
        connection = http.client.HTTPSConnection if self.base.scheme == "https" else http.client.HTTPConnection
        conn = connection(self.base.hostname, self.base.port, timeout=TIMEOUT)
        try:
            conn.request(method, self.base.path.rstrip("/") + route, body, headers)
            response = conn.getresponse()
            status = str(response.status)
            if response.status == expected:
                if validate is not None:
                    data = json.loads(response.read())
                passed = validate is None or validate(data)
                if not passed:
                    status += " invalid payload"
        except (OSError, http.client.HTTPException, ValueError, TypeError, KeyError,
                IndexError, AttributeError, RecursionError) as exc:
            status += " " + type(exc).__name__
        finally:
            conn.close()
        if not passed:
            self.failed += 1
        print(f"{'PASS' if passed else 'FAIL'} {method} {label or route}: "
              f"{status} (expected {expected})", flush=True)
        return data if passed else None

    def collection(self, route, scope=None, has_scope=None):
        query = "?" + urlencode(scope) if scope else ""

        def validate(data):
            if not valid_page(data) or (has_scope is not None and bool(data["items"]) != has_scope):
                return False
            if data["items"]:
                UUID(data["items"][0]["id"])
            return True

        page = self.check(route + query, validate, label=route)
        label = route + "/{id}"
        if page is None:
            print(f"SKIP GET {label}: list unavailable")
        elif not page["items"]:
            self.check(f"{route}/{uuid4()}{query}", expected=404, label=label)
        else:
            uid = UUID(page["items"][0]["id"])
            self.check(f"{route}/{uid}{query}", lambda data: UUID(data["id"]) == uid, label=label)

    def articles(self, language):
        query = "?language=" + language
        page = self.check("/api/articles" + query,
                   lambda data: valid_page(data) and (not self.require_ua or len(data["items"]) > 0)
                   and all(item["language"] == language for item in data["items"]))
        if page is None:
            return
        if not page["items"]:
            self.check(f"/api/articles/{SLUG}{query}", expected=404)
            return
        slug = SLUG if self.require_ua else page["items"][0]["slug"]
        if not re.fullmatch("[a-z0-9]+(?:-[a-z0-9]+)*", slug):
            self.failed += 1
            return
        article = self.check(f"/api/articles/{slug}{query}",
                   lambda data: data["slug"] == slug and data["language"] == language
                   and bool(data["body"].strip()))
        if self.require_ua and article:
            links = self.check(f"/api/articles/{slug}/evidence{query}",
                lambda data: isinstance(data, list) and bool(data)
                and all(link["claim"] and link["claim"] in article["body"]
                        and UUID(link["documentId"]) and link["excerpt"]
                        and link["textRange"]["start"] >= 0
                        and link["textRange"]["length"] > 0 for link in data))
            for link in links or []:
                start = link["textRange"]["start"]
                end = start + link["textRange"]["length"]
                self.check("/api/documents/" + link["documentId"],
                    lambda doc: doc["content"].encode("utf-16-le")[2*start:2*end]
                    == link["excerpt"].encode("utf-16-le"))

    def run(self):
        self.check("/health")
        self.check("/health/ready")
        self.check("/api/cyber/comparison?first=DE&second=US",
                   lambda data: data["first"]["code"] == "DE" and data["second"]["code"] == "US"
                   and len(data["rows"]) == 5 and all(
                       row[side]["summary"] and row[side]["sourceUrl"].startswith("https://")
                       for row in data["rows"] for side in ("first", "second")))
        self.check("/openapi/v1.json", lambda data: isinstance(data["paths"], dict) and bool(data["paths"]))
        self.check("/api/trusted-sources/UA", lambda data: isinstance(data, list) and bool(data)
                   and all(urlsplit(item["url"]).hostname in ("ccu.gov.ua", "zakon.rada.gov.ua", "minjust.gov.ua") for item in data))
        self.check("/api/countries", lambda data: isinstance(data, list) and
                   (not self.require_ua or any(item["code"] == "UA" and item["name"] == "Ukraine" for item in data)))
        if self.require_ua:
            for language, name in (("uk", "Україна"), ("ru", "Украина")):
                self.check("/api/countries?language=" + language,
                           lambda data: any(item["code"] == "UA" and item["name"] == name for item in data))
            self.check("/api/articles", lambda page: valid_page(page) and bool(page["items"])
                       and all(item["language"] == "en" for item in page["items"]))
        self.check("/api/topics?country=UA",
                   lambda data: isinstance(data, list) and (not self.require_ua or bool(data)))
        self.collection("/api/documents", {"country": "UA"} if self.require_ua else None,
                        True if self.require_ua else None)
        scopes = self.check("/api/glossary/scopes",
                            lambda data: isinstance(data, list) and all(map(valid_scope, data)))
        if scopes and not self.require_ua:
            scope = {key: scopes[0][key] for key in ("country", "language")}
        else:
            scope = {"country": "UA", "language": "uk"}
        self.collection("/api/glossary", scope, self.require_ua or bool(scopes))
        for language in ("uk", "ru", "en"):
            self.articles(language)
        self.check("/api/ai/ask", expected=401, body=b"{}")
        print(f"Requests: {self.count}, passed: {self.count - self.failed}, failed: {self.failed}")
        return int(self.failed > 0)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("base_url", type=https_base)
    parser.add_argument("--require-ua", action="store_true")
    args = parser.parse_args()
    sys.exit(Smoke(args.base_url, args.require_ua).run())
