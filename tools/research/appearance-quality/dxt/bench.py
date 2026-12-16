# /// script
# requires-python = ">=3.12"
# dependencies = [
#     "ispc-texcomp==1.0.1",
#     "numpy==2.5.2",
#     "pillow==13.0.0",
# ]
# ///
"""Compare 2048² BC1/BC3 encoders with a shared WebP input and BC decoder."""

import argparse
import csv
import io
import math
import statistics
import struct
import subprocess
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import ispc_texcomp as isp
import numpy as np
from PIL import Image, ImageChops

MODES = ("stb", "stb-hq", "rgbcx-4", "rgbcx-10", "rgbcx-18", "icbc-8", "icbc-9")
EDGES = (128, 512, 1024)


def compress(exe, pixels, alpha, index):
    width = 2048
    size = width * width if alpha else width * width // 2
    start = index % len(MODES)
    args = [str(exe), str(width), str(int(alpha)), str(start)]
    data = subprocess.run(args, input=pixels, stdout=subprocess.PIPE, check=True).stdout
    if len(data) != (size + 8) * len(MODES):
        raise ValueError("unexpected block count")
    for i in range(len(MODES)):
        pos = i * (size + 8)
        (ms,) = struct.unpack_from("<d", data, pos)
        yield MODES[(start + i) % len(MODES)], ms, data[pos + 8 : pos + 8 + size]
    if exe.parent.parent.name == "x64":
        surface = isp.RGBASurface(pixels, width, width)
        begin = time.perf_counter()
        blocks = (
            isp.compress_blocks_bc3(surface)
            if alpha
            else isp.compress_blocks_bc1(surface)
        )
        elapsed = 1000 * (time.perf_counter() - begin)
        yield "ispc", elapsed, blocks[:size]


def view(im, edge):
    rgba = np.asarray(
        im.resize((edge, edge), Image.Resampling.LANCZOS), dtype=np.float32
    )
    alpha = rgba[:, :, 3:]
    dark = rgba[:, :, :3] * (alpha / 255)
    return np.concatenate((dark, dark + (255 - alpha)), axis=2)


def measure(job):
    index, path, exe = job
    with Image.open(path) as image:
        if image.size != (2048, 2048):
            return []
        ref = image.convert("RGBA")
    a = ref.getchannel("A")
    alpha = a.getextrema() != (255, 255)
    buf = io.BytesIO()
    ref.save(buf, "WEBP", quality=95, method=4, alpha_quality=100)
    buf.seek(0)
    decoded = Image.open(buf).convert("RGBA")
    if ImageChops.difference(a, decoded.getchannel("A")).getbbox():
        raise ValueError("WebP alpha mismatch")
    views = {n: view(ref, n) for n in EDGES}
    fmt = (3, "DXT5") if alpha else (1, "DXT1")
    result = []
    for name, ms, blocks in compress(exe, decoded.tobytes(), alpha, index):
        out = Image.frombytes("RGBA", ref.size, blocks, "bcn", fmt)
        diff = ImageChops.difference(out.getchannel("A"), a)
        row = {
            "id": index,
            "alpha": int(alpha),
            "mode": name,
            "ms": ms,
            "amax": diff.getextrema()[1],
            "achanged": ref.width * ref.height - diff.histogram()[0],
        }
        if not alpha and row["amax"]:
            raise ValueError(f"{name} introduced transparency on sample {index}")
        for n in EDGES:
            delta = view(out, n) - views[n]
            row[f"mse{n}"] = float(np.mean(delta * delta))
            mae = np.mean(np.abs(delta), axis=2)
            row[f"worst{n}"] = float(
                mae.reshape(n // 32, 32, n // 32, 32).mean(axis=(1, 3)).max()
            )
        result.append(row)
    return result


def psnr(mse):
    return 10 * math.log10(65025 / mse) if mse else math.inf


def report(rows):
    print("mode n median-ms PSNR128 PSNR512 PSNR1024 worst512 max-alpha-error")
    for name in sorted({r["mode"] for r in rows}):
        group = [r for r in rows if r["mode"] == name]
        scores = [psnr(statistics.mean(r[f"mse{n}"] for r in group)) for n in EDGES]
        print(
            name,
            len(group),
            round(statistics.median(r["ms"] for r in group), 2),
            *(round(s, 2) for s in scores),
            round(max(r["worst512"] for r in group), 2),
            max(r["amax"] for r in group),
        )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("resources", type=Path)
    parser.add_argument("--build", type=Path, default=Path("artifacts/dxt-encoders"))
    parser.add_argument("--arch", choices=["Win32", "x64"], default="x64")
    parser.add_argument("--jobs", type=int, default=3)
    args = parser.parse_args()
    exe = (args.build / args.arch / "Release/DxtBench.exe").resolve(strict=True)
    paths = sorted(
        p for p in args.resources.glob("*/t_*.png") if (p.parent / "INFO").is_file()
    )
    jobs = [(i, p, exe) for i, p in enumerate(paths)]
    rows = []
    with (
        ProcessPoolExecutor(max_workers=args.jobs) as pool,
        (args.build / f"{args.arch}.csv").open("w", newline="") as fp,
    ):
        writer = None
        for group in pool.map(measure, jobs):
            if not group:
                continue
            if writer is None:
                writer = csv.DictWriter(fp, fieldnames=group[0].keys())
                writer.writeheader()
            writer.writerows(group)
            rows.extend(group)
            fp.flush()
            if len(rows) % (10 * len(group)) == 0:
                print(len(rows) // len(group), "images", flush=True)
    if not rows:
        raise SystemExit("No 2048² chef textures found")
    report(rows)


if __name__ == "__main__":
    main()
