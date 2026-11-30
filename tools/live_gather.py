#!/usr/bin/env python3
"""Live check of the v3d-0.6 slice: level-0 start with 4 materials, a bot-filled state map, migrations
(idempotency fingerprint table, lumber/ore keys), then repair -> barracks -> train -> gather march home.
Usage: tools/live_gather.py https://castlewars-api.onrender.com   (takes ~5-8 minutes of real time)"""
import json, sys, time, urllib.request, urllib.error
BASE = sys.argv[1].rstrip("/"); token = None
def call(m, p, body=None, key=None):
    r = urllib.request.Request(BASE + p, method=m, data=json.dumps(body).encode() if body is not None else None)
    r.add_header("Content-Type", "application/json")
    if token: r.add_header("Authorization", "Bearer " + token)
    if key: r.add_header("Idempotency-Key", key)
    try:
        with urllib.request.urlopen(r, timeout=90) as x: return x.status, json.loads(x.read() or b"{}")
    except urllib.error.HTTPError as e: return e.code, json.loads(e.read() or b"{}")
def amt(c, k): return next((x["amount"] for x in c["resources"] if x["id"] == k), 0)
def b(c, kind): return next(x for x in c["buildings"] if x["kind"] == kind)
def until(pred, what, limit=600):
    t0 = time.time()
    while time.time() - t0 < limit:
        v = pred()
        if v: return v
        time.sleep(5)
    raise SystemExit("TIMEOUT " + what)
run = "live%d" % time.time_ns()
s, a = call("POST", "/api/auth/guest", {"deviceId": run, "displayName": "Gather Check"}); assert s == 200, a
token = a["accessToken"]
s, c = call("GET", "/api/city"); assert s == 200
ids = sorted(x["id"] for x in c["resources"] if x["amount"])
print("new guest: keep level", c["castleLevel"], "buildings", len(c["buildings"]), "purse", {k: amt(c, k) for k in ["food","lumber","stone","ore","gold","tickets"]})
assert c["castleLevel"] == 0 and ids == ["food","lumber","ore","stone"] and amt(c,"gold") == 0, ids
assert not any(x["id"] in ("wood","iron") for x in c["resources"])
s, f = call("GET", "/api/field"); assert sum(t["count"] for t in f["troops"]) == 0; print("troops at start: 0")
s, w = call("GET", "/api/world"); w = w["world"]
bots = w["castleCount"]; print("state map: %s %d/%d castles, %d alliances, %d sites near, shielded=%s, you keep %d" % (w["stateName"], bots, w["cap"], len(w["alliances"]), len(w["nodes"]), w["you"]["shielded"], w["you"]["keepLevel"]))
assert bots >= w["cap"] - 40 and w["you"]["shielded"] and len(w["nodes"]) > 20 and {n["kind"] for n in w["nodes"]} == {"food","lumber","stone","ore"}
# migration IdempotencyRequests: same key, different body -> 422
k = run + "-idem"
s1, _ = call("POST", "/api/world", {"action": "chat", "text": "a"}, k); s2, r2 = call("POST", "/api/world", {"action": "chat", "text": "b"}, k)
print("idempotency mismatch:", s1, s2, r2.get("error")); assert s2 == 422
s, r = call("POST", "/api/city/buildings", {"buildingId": "Farm", "x": 0, "y": 0}, run + "-ruin"); print("farm on ruin:", s, r.get("error")); assert r.get("error") == "prerequisites"
s, r = call("POST", "/api/city/buildings/%s/upgrade" % b(c, "RoyalCastle")["id"], {}, run + "-repair"); assert s == 200, r
until(lambda: call("GET", "/api/city")[1]["castleLevel"] == 1, "keep repair"); print("keep repaired to 1")
s, r = call("POST", "/api/progress", {"action": "claim_campaign"}, run + "-oath"); assert s == 200, r; print("oath claimed")
s, r = call("POST", "/api/city/buildings", {"buildingId": "Barracks", "x": 0, "y": 0}, run + "-barracks"); assert s == 200, r
until(lambda: b(call("GET", "/api/city")[1], "Barracks")["level"] == 1, "barracks"); print("barracks built")
s, r = call("POST", "/api/field/train", {"unitId": "swordsman", "count": 3, "tier": 1}, run + "-train"); assert s == 200, r
t0 = time.time()
until(lambda: sum(t["count"] for t in call("GET", "/api/field")[1]["troops"]) == 3, "training"); print("3 swordsmen trained in ~%ds" % (time.time() - t0))
w = call("GET", "/api/world")[1]["world"]
site = min((n for n in w["nodes"] if not n["occupied"] and n["amount"] > 0), key=lambda n: n["marchSeconds"])
before = amt(call("GET", "/api/city")[1], site["kind"])
s, r = call("POST", "/api/world", {"action": "gather", "targetId": site["id"], "troops": [{"unitId": "swordsman", "tier": 1, "count": 3}]}, run + "-gather")
assert s == 200, r; g = r["world"]["gathers"][0]
print("gather:", r["message"]); print("  phases: out %ds" % (g["arrivesAt"] - g["departsAt"]))
until(lambda: (lambda x: x and x[0]["phase"] == "gathering" and x[0])(call("GET", "/api/world")[1]["world"]["gathers"]), "arrival")
g = call("GET", "/api/world")[1]["world"]["gathers"][0]; print("  at the site: gathering %d/%d, ends in %ds" % (g["cargo"], g["capacity"], g["gatherEndsAt"] - g["arrivesAt"]))
until(lambda: (lambda x: x and x[0]["phase"] == "returning")(call("GET", "/api/world")[1]["world"]["gathers"]), "return")
print("  returning with", g["cargo"], site["kind"])
w = until(lambda: (lambda x: len(x["gathers"]) == 0 and x)(call("GET", "/api/world")[1]["world"]), "home")
after = amt(call("GET", "/api/city")[1], site["kind"])
node = next(n for n in w["nodes"] if n["id"] == site["id"])
print("  home: troops %d, %s %.0f -> %.0f (cargo %d), site %d -> %d" % (sum(t["count"] for t in w["home"]), site["kind"], before, after, g["cargo"], site["amount"], node["amount"]))
assert sum(t["count"] for t in w["home"]) == 3 and after >= before + g["cargo"] and node["amount"] == site["amount"] - g["cargo"]
print("LIVE_GATHER_OK")
