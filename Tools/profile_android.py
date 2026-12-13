"""Read presentation times, process PSS and OS thermal status over ADB.

Requires the game in the foreground. The device may withhold latency data.
A missing stream is an error, never evidence of a stable frame rate.
"""

import argparse
import csv
from pathlib import Path
import re
import shlex
import shutil
import statistics
import subprocess
import time

PACKAGE = "com.somesignal.game"


def adb(*args):
    return subprocess.check_output(["adb", "shell", shlex.join(args)], text=True, timeout=12).strip()


def actual_times(output):
    result = set()
    for line in output.splitlines():
        cols = line.split()
        if len(cols) == 3 and all(c.isdecimal() for c in cols):
            present = int(cols[1])
            if 0 < present < 2**63 - 1:
                result.add(present)
    return sorted(result)


def stats(ts):
    if len(ts) < 3:
        raise RuntimeError("SurfaceFlinger didn't provide enough presentation times")
    delta = [(b - a) / 1e6 for a, b in zip(ts, ts[1:])]
    q = statistics.quantiles(delta, n=100, method="inclusive")
    return 1000 / statistics.mean(delta), q[49], q[94], q[98]


def readings():
    mem = adb("dumpsys", "meminfo", PACKAGE)
    thermal = adb("dumpsys", "thermalservice")
    pss = re.search(r"TOTAL PSS:\s*(\d+)", mem)
    status = re.search(r"Thermal Status:\s*(\d+)", thermal, re.I)
    return (int(pss[1]) if pss else "", int(status[1]) if status else "")


def capture(folder, seconds):
    if not shutil.which("adb"):
        raise RuntimeError("Android platform-tools missing")
    layers = [
        s
        for s in adb("dumpsys", "SurfaceFlinger", "--list").splitlines()
        if PACKAGE in s and "SurfaceView" in s
    ]
    if not layers:
        raise RuntimeError("No foreground game surface found")

    def read(layer):
        return actual_times(adb("dumpsys", "SurfaceFlinger", "--latency", layer))

    layer = max(layers, key=lambda s: len(read(s)))
    history = read(layer)
    if not history:
        raise RuntimeError("SurfaceFlinger latency stream unavailable on this device")
    folder.mkdir(parents=True, exist_ok=False)
    timestamps = set()
    print(adb("getprop", "ro.product.model"), layer, flush=True)
    start = time.monotonic()
    next_reading = 0
    with (folder / "samples.csv").open("w", newline="") as f:
        out = csv.writer(f)
        out.writerow(["s", "total_pss_kb", "thermal_status", "new_presents", "disjoint"])
        last = history[-1]
        while time.monotonic() - start < seconds:
            time.sleep(0.45)
            now = time.monotonic() - start
            recent = read(layer)
            fresh = [ts for ts in recent if ts > last]
            gap = int(bool(recent) and last not in recent and bool(fresh))
            if fresh:
                last = fresh[-1]
            timestamps.update(fresh)
            mem, status = "", ""
            if now >= next_reading:
                mem, status = readings()
                next_reading = now + 10
            out.writerow([round(now, 3), mem, status, len(fresh), gap])
            f.flush()
            if gap:
                raise RuntimeError("Presentation history rolled over. Reject this discontinuous trace.")
            if not timestamps and now > 5:
                raise RuntimeError("No new presentation timestamps")
    ts = sorted(timestamps)
    (folder / "presentation_ns.csv").write_text("ns\n" + "".join(str(x) + "\n" for x in ts))
    if not ts or ts[-1] - ts[0] < (seconds - 2) * 1e9:
        raise RuntimeError("Incomplete capture. Confirm the foreground application and surface.")
    print("Displayed FPS %.2f. Frame intervals (ms) p50 %.2f, p95 %.2f, p99 %.2f." % stats(ts))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("folder", type=Path)
    parser.add_argument("--seconds", type=int, default=600)
    args = parser.parse_args()
    capture(args.folder, max(10, args.seconds))
