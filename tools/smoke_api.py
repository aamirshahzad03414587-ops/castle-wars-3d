#!/usr/bin/env python3
"""Smoke test a running Castle Wars API (local container or a host).

Guest sign-in, city, field, progress, the state map and the war board, then an alliance join and chat.
Usage: tools/smoke_api.py http://localhost:18080
"""
import json, sys, time, urllib.request, urllib.error

BASE = (sys.argv[1] if len(sys.argv) > 1 else "http://localhost:18080").rstrip("/")
token = None

def call(method, path, body=None, key=None):
    req = urllib.request.Request(BASE + path, method=method, data=json.dumps(body).encode() if body is not None else None)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", "Bearer " + token)
    if key: req.add_header("Idempotency-Key", "smoke-%s-%d" % (key, time.time_ns()))
    try:
        with urllib.request.urlopen(req, timeout=90) as r: return r.status, json.loads(r.read() or b"{}")
    except urllib.error.HTTPError as e: return e.code, json.loads(e.read() or b"{}")

s, h = call("GET", "/health"); print("health:", s, h); assert s == 200
s, a = call("POST", "/api/auth/guest", {"deviceId": "smoke-%d" % time.time_ns(), "displayName": "Smoke Lord"}); assert s == 200, a
token = a["accessToken"]
s, c = call("GET", "/api/city"); assert s == 200, c
print("city:", c["stateName"], "keep", c["castleLevel"], len(c["buildings"]), "buildings")
s, f = call("GET", "/api/field"); assert s == 200, f; print("field:", len(f["npcs"]), "camps")
s, p = call("GET", "/api/progress"); assert s == 200, p; print("progress:", p["progress"]["tickets"], "tickets")
s, w = call("GET", "/api/world"); assert s == 200, w; w = w["world"]
print("world: %s %d/%d castles, %d alliances, war vs %s (%d targets, open=%s)" % (w["stateName"], w["castleCount"], w["cap"], len(w["alliances"]), w["war"]["enemyStateName"], len(w["war"]["targets"]), w["war"]["open"]))
s, r = call("POST", "/api/world", {"action": "create_alliance", "name": "Smoke Banner", "tag": "SMK"}, "found")
print("found alliance:", s, r.get("message"))
if s != 200 and w["alliances"]:
    s, r = call("POST", "/api/world", {"action": "join_alliance", "allianceId": w["alliances"][0]["id"]}, "join")
    print("join alliance:", s, r.get("message"))
s, r = call("POST", "/api/world", {"action": "chat", "text": "smoke test"}, "chat")
print("chat:", s, r.get("message") or ("%d lines" % len(r["world"]["chat"]) if r.get("world") else r))
print("SMOKE_OK")
