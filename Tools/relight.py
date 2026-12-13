"""Rebuild lighting from the stored FBXs. Requires Blender, Embree 4, g++ and Python."""

import os, sys, subprocess, tempfile, shutil
from pathlib import Path

root = Path(__file__).resolve().parents[1]
tools = root / "Tools"
out = root / "Assets/Art/Lighting"
os.chdir(root)
os.environ.setdefault("OMP_NUM_THREADS", "8")


def run(*command, cwd=root):
    subprocess.run(list(map(str, command)), check=True, cwd=cwd)


with tempfile.TemporaryDirectory() as temp:
    folder = Path(temp)
    run("blender", "-b", "--python-exit-code", "1", "--python", tools / "export_transport.py", "--", temp)
    run(sys.executable, tools / "emitters.py", temp)
    run(
        "g++",
        "-O3",
        "-std=c++17",
        "-march=native",
        "-fopenmp",
        tools / "transport.cpp",
        "-l:libembree4.so.4",
        "-o",
        folder / "solve",
    )
    run(folder / "solve", cwd=folder)
    run(sys.executable, tools / "pack_lighting.py", temp)
    for name in ("Entry", "Bend", "Gallery"):
        shutil.copyfile(folder / (name + ".bytes"), out / (name + ".bytes"))
    run(
        "blender",
        "-b",
        "--python-exit-code",
        "1",
        "--python-expr",
        "import sys;sys.path.insert(0,'Tools');import bake;bake.hashes()",
    )
    run("blender", "-b", "--python-exit-code", "1", "--python", tools / "build_models.py")
