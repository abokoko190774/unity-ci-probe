#!/usr/bin/env python3
"""How many MOVE_PROBE lines carried a real stick value, and how far the player's
position spread across them. Two numbers the harness can assert on instead of a
screenshot that cannot show a thumb."""
import glob, math, re

lines = []
for f in ["/tmp/all_logs.txt", "logcat.txt"] + glob.glob("frames/logcat_*.txt"):
    try:
        lines += open(f, errors="ignore").read().splitlines()
    except Exception:
        pass

pts = []
stick = 0
for ln in lines:
    if "MOVE_PROBE" not in ln:
        continue
    m = re.search(r"stick=([-0-9.]+),([-0-9.]+)", ln)
    p = re.search(r"pos=([-0-9.]+),([-0-9.]+)", ln)
    if m and (abs(float(m.group(1))) > 0.05 or abs(float(m.group(2))) > 0.05):
        stick += 1
    if p:
        pts.append((float(p.group(1)), float(p.group(2))))

span = 0.0
for a in pts:
    for b in pts:
        span = max(span, math.hypot(a[0] - b[0], a[1] - b[1]))
print(f"{stick} {span:.2f}")
