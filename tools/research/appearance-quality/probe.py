# /// script
# requires-python = ">=3.12"
# dependencies = [
#     "numpy==2.5.2",
#     "pillow==13.0.0",
#     "zstandard==0.25.0",
# ]
# ///
"""Offline texture and mesh comparisons. No Unity or game process required."""

import argparse
import base64
import csv
import io
import json
import platform
import statistics
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
import zstandard as zstd
from PIL import Image, features

PROFILES = {
    "webp-ll": ("WEBP", {"lossless": True, "method": 4, "exact": True}),
    **{
        f"webp-{q}": ("WEBP", {"quality": q, "method": 4, "alpha_quality": 100})
        for q in (95, 90, 85)
    },
    "avif-85": (
        "AVIF",
        {"quality": 85, "speed": 8, "subsampling": "4:4:4", "max_threads": 1},
    ),
    "dxt1": ("DDS", {"pixel_format": "DXT1"}),
    "dxt5": ("DDS", {"pixel_format": "DXT5"}),
}


def decode(data):
    with Image.open(io.BytesIO(data)) as im:
        return im.convert("RGBA")


def encode(im, codec):
    fmt, options = PROFILES[codec]
    output = io.BytesIO()
    if codec == "dxt1":
        im = im.convert("RGB")
    im.save(output, format=fmt, **options)
    return output.getvalue()


def resize(im, cap):
    if not cap or max(im.size) <= cap:
        return im
    scale = cap / max(im.size)
    size = tuple(max(1, round(d * scale)) for d in im.size)
    return im.resize(size, Image.Resampling.LANCZOS)


def mip_bytes(im, codec):
    w, h = im.size
    total = 0
    while True:
        if codec in ("dxt1", "dxt5"):
            total += ((w + 3) // 4) * ((h + 3) // 4) * (8 if codec == "dxt1" else 16)
        else:
            total += w * h * 4
        if w == h == 1:
            return total
        w, h = max(w // 2, 1), max(h // 2, 1)


def view(im, cap):
    # Compare both black and white composites to expose alpha-mask changes.
    pixel = np.asarray(resize(im, cap), dtype=np.float32)
    rgb = pixel[:, :, :3]
    alpha = pixel[:, :, 3:]
    black = rgb * (alpha / 255)
    return np.concatenate((black, black + (255 - alpha)), axis=2)


def compare(ref, current):
    err = np.abs(ref - current)
    pixel = np.mean(err, axis=2)
    # Each full 32x32 area, including those between fixed tile boundaries.
    h, w = pixel.shape
    k = min(32, h, w)
    sums = np.pad(pixel, ((1, 0), (1, 0))).cumsum(0, dtype=np.float64).cumsum(1)
    areas = sums[k:, k:] - sums[:-k, k:] - sums[k:, :-k] + sums[:-k, :-k]
    y, x = np.unravel_index(areas.argmax(), areas.shape)
    return (
        float(np.mean(err**2)),
        float(np.mean(pixel)),
        float(areas[y, x] / (k * k)),
        int(x),
        int(y),
    )


def texture(task):
    root, path, repeats = task
    data = path.read_bytes()
    original = decode(data)
    ref = {n: view(original, n) for n in (128, 512)}
    rows = []
    seen = set()
    for limit in (0, 2048, 1024, 512):
        base = resize(original, limit)
        if base.size in seen:
            continue
        seen.add(base.size)
        alpha = base.getchannel("A")
        opaque = alpha.getextrema() == (255, 255)
        for codec in ["rgba", *PROFILES]:
            if codec == "dxt1" and not opaque:
                continue
            if codec.startswith("dxt") and any(d % 4 for d in base.size):
                continue
            latency = []
            if codec == "rgba":
                current = base
                size = enc = 0
                latency = [0]
            else:
                start = time.perf_counter()
                payload = encode(base, codec)
                enc = (time.perf_counter() - start) * 1000
                size = len(payload)
                for _ in range(repeats):
                    start = time.perf_counter()
                    current = decode(payload)
                    latency.append((time.perf_counter() - start) * 1000)
                if current.size != base.size:
                    raise ValueError(f"size mismatch: {path} {codec}")
                if codec == "webp-ll" and current.tobytes() != base.tobytes():
                    raise ValueError(f"lossless mismatch: {path}")
            delta = np.abs(
                np.asarray(current.getchannel("A"), dtype=np.int16)
                - np.asarray(alpha, dtype=np.int16)
            )
            row = {
                "file": path.relative_to(root).as_posix(),
                "source_bytes": len(data),
                "width": original.width,
                "height": original.height,
                "w": base.width,
                "h": base.height,
                "opaque": int(opaque),
                "codec": codec,
                "encoded_bytes": size,
                "mips_bytes": mip_bytes(base, codec),
                "encode_ms": enc,
                "decode_ms": statistics.median(latency),
                "alpha_max": int(delta.max()),
                "alpha_changed": int(np.count_nonzero(delta)),
            }
            for n, reference in ref.items():
                mse, mae, worst, x, y = compare(reference, view(current, n))
                row.update(
                    {
                        f"mse{n}": mse,
                        f"mae{n}": mae,
                        f"worst{n}": worst,
                        f"x{n}": x,
                        f"y{n}": y,
                    }
                )
            rows.append(row)
    return rows


def write_csv(path, rows):
    with path.open("w", encoding="utf-8-sig", newline="") as out:
        writer = csv.DictWriter(out, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def run(args, kind, fn, paths):
    rows = []
    if not paths:
        raise ValueError(f"No {kind} files found")
    tasks = [(args.resources, p, args.repeats) for p in paths]
    with ProcessPoolExecutor(max_workers=args.jobs) as pool:
        for i, batch in enumerate(pool.map(fn, tasks), 1):
            rows.extend(batch)
            if i % 10 == 0 or i == len(paths):
                print(f"{kind}: {i}/{len(paths)}", flush=True)
    write_csv(args.out / f"{kind}.csv", rows)


def obj_arrays(data):
    # Keep source vertex, UV and normal indices distinct, including seams.
    groups = [[], [], []]
    faces = []
    counts = []
    keys = {"v": 0, "vt": 1, "vn": 2}
    for line in data.decode("utf-8-sig").splitlines():
        values = line.partition("#")[0].split()
        if not values:
            continue
        if values[0] in keys:
            i = keys[values[0]]
            groups[i].append(values[1 : 3 if i == 1 else 4])
        if values[0] == "f":
            counts.append(len(values) - 1)
            for corner in values[1:]:
                indices = corner.split("/")
                row = [-1, -1, -1]
                for i, token in enumerate(indices[:3]):
                    if token:
                        index = int(token)
                        index = index - 1 if index > 0 else len(groups[i]) + index
                        if not 0 <= index < len(groups[i]):
                            raise ValueError("Invalid OBJ index")
                        row[i] = index
                if row[0] < 0:
                    raise ValueError("Missing position")
                faces.append(row)
    arrays = [
        np.array(g, dtype="<f4").reshape(-1, n) for g, n in zip(groups, (3, 2, 3))
    ]
    return (
        arrays,
        np.array(counts, dtype="<i4"),
        np.array(faces, dtype="<i4").reshape(-1, 3),
    )


def compact(a):
    # Separate high and low bytes for compression.
    return a.T.copy().view("u1").reshape(-1, a.itemsize).T.tobytes()


def quantize(a):
    if not len(a):
        return b"", a
    low = a.min(0)
    high = a.max(0)
    span = high.astype(float) - low
    q = np.rint((a.astype(float) - low) * 65535 / np.where(span == 0, 1, span)).astype(
        "<u2"
    )
    decoded = (q.astype(float) * span / 65535 + low).astype("<f4")
    return low.tobytes() + high.tobytes() + compact(q), decoded


def face_vectors(vertices, triangles):
    a, b, c = vertices.astype(float)[triangles.T]
    return np.cross(b - a, c - a)


def mesh(task):
    root, path, _ = task
    data = path.read_bytes()
    arrays, counts, faces = obj_arrays(data)
    header = np.array(
        [*map(len, arrays), len(counts), len(faces)], dtype="<i4"
    ).tobytes()
    topology = compact(counts) + compact(
        np.diff(faces, axis=0, prepend=np.zeros((1, 3), dtype="<i4"))
    )
    raw = header + topology + b"".join(compact(a) for a in arrays)
    pairs = [quantize(a) for a in arrays]
    quant = header + topology + b"".join(buf for buf, _ in pairs)
    pos, uv, norm = arrays
    p, t, n = [restored for _, restored in pairs]
    tri = np.array(
        [
            (start, start + i + 1, start + i)
            for start, size in zip(counts.cumsum() - counts, counts)
            for i in range(1, size - 1)
        ],
        dtype=int,
    ).reshape(-1, 3)
    triangles = faces[:, 0][tri]
    before = face_vectors(pos, triangles)
    after = face_vectors(p, triangles)
    was_valid = np.any(before != 0, axis=1)
    valid = np.any(after != 0, axis=1)
    dot = (before * after).sum(axis=1)
    flipped = int(np.count_nonzero(was_valid & valid & (dot <= 0)))
    revived = int(np.count_nonzero(~was_valid & valid))
    collapsed = int(np.count_nonzero(was_valid & ~valid))
    encoder = zstd.ZstdCompressor(level=9)
    return [
        {
            "file": path.relative_to(root).as_posix(),
            "vertices": len(pos),
            "triangles": len(triangles),
            "source": len(data),
            "obj_zstd": len(encoder.compress(data)),
            "float_zstd": len(encoder.compress(raw)),
            "quant_zstd": len(encoder.compress(quant)),
            "collapsed": collapsed,
            "revived": revived,
            "flipped": flipped,
            "adaptive_zstd": len(
                encoder.compress(raw if collapsed or revived or flipped else quant)
            ),
            "pos_max": float(np.linalg.norm(pos - p, axis=1).max(initial=0)),
            "uv_max_texels": float(np.abs(uv - t).max(initial=0) * 2048),
            "normal_max": float(np.linalg.norm(norm - n, axis=1).max(initial=0)),
        }
    ]


def detail(task):
    root, path, repeats = task
    data = path.read_bytes()
    latency = []
    for _ in range(repeats):
        start = time.perf_counter()
        original = decode(data)
        latency.append((time.perf_counter() - start) * 1000)
    # Stress test a cropped UV region magnified on screen. This information is
    # lost when both the source and the candidate are resized to the same atlas.
    ref = resize(original, 1024)
    ref_view = view(ref, 0)
    ref_alpha = np.asarray(ref.getchannel("A"), dtype=np.int16)
    rows = []
    for cap in (1024, 512):
        base = resize(original, cap)
        mask = np.asarray(base.getchannel("A"))
        changed = 0
        if base.size != original.size:
            # Compare to area averaging to expose Lanczos overshoot around masks.
            box = np.asarray(
                original.getchannel("A").resize(base.size, Image.Resampling.BOX)
            )
            changed = int(np.count_nonzero((box == 0) != (mask == 0)))
        for codec in ("rgba", "webp-95", "webp-90", "avif-85", "dxt5"):
            im = base if codec == "rgba" else decode(encode(base, codec))
            enlarged = im.resize(ref.size, Image.Resampling.BILINEAR)
            mse, mae, worst, x, y = compare(ref_view, view(enlarged, 0))
            a = np.asarray(enlarged.getchannel("A"), dtype=np.int16)
            rows.append(
                {
                    "file": path.relative_to(root).as_posix(),
                    "cap": cap,
                    "codec": codec,
                    "png_decode_ms": statistics.median(latency),
                    "mse": mse,
                    "mae": mae,
                    "worst": worst,
                    "x": x,
                    "y": y,
                    "alpha_max": int(np.abs(a - ref_alpha).max()),
                    "zero_cross": int(np.count_nonzero((a == 0) != (ref_alpha == 0))),
                    "resize_zero_vs_box": changed,
                }
            )
    return rows


def native(task):
    root, path, _ = task
    source = decode(path.read_bytes())
    rows = []
    # Stress case: full-resolution UV details magnified to a 1:1 source pixel ratio.
    ref = view(source, 0)
    for cap in (1024, 512):
        reduced = resize(source, cap)
        current = reduced.resize(source.size, Image.Resampling.BILINEAR)
        mse, mae, worst, x, y = compare(ref, view(current, 0))
        alpha = np.asarray(source.getchannel("A"))
        a = np.asarray(current.getchannel("A"))
        rows.append(
            {
                "file": path.relative_to(root).as_posix(),
                "cap": cap,
                "dimension": max(source.size),
                "mse": mse,
                "mae": mae,
                "worst": worst,
                "x": x,
                "y": y,
                "zero_cross": int(np.count_nonzero((alpha == 0) != (a == 0))),
            }
        )
    return rows


def packages(out, rows):
    with (out / "meshes.csv").open(encoding="utf-8-sig") as stream:
        meshes = list(csv.DictReader(stream))
    result = []
    for folder in sorted({Path(r["file"]).parts[0] for r in rows}):
        if folder.upper() == "HATS":
            continue
        images = [
            r
            for r in rows
            if Path(r["file"]).parts[0] == folder
            and max(int(r["w"]), int(r["h"]))
            == min(1024, max(int(r["width"]), int(r["height"])))
        ]
        objects = [r for r in meshes if Path(r["file"]).parts[0] == folder]
        if not objects:
            continue
        geo = sum(int(r["adaptive_zstd"]) for r in objects)
        totals = {
            c: sum(int(r["encoded_bytes"]) for r in images if r["codec"] == c)
            for c in ("webp-95", "webp-90")
        }
        result.append(
            {
                "chef": folder,
                "models": len(objects),
                "geometry": geo,
                "texture95": totals["webp-95"],
                "total95": geo + totals["webp-95"],
                "total90": geo + totals["webp-90"],
            }
        )
    if result:
        write_csv(out / "packages.csv", result)


def summarize(out):
    with (out / "textures.csv").open(encoding="utf-8-sig") as stream:
        rows = list(csv.DictReader(stream))
    masked = {
        r["file"]
        for r in rows
        if r["width"] == r["w"] and r["height"] == r["h"] and not int(r["opaque"])
    }
    if (out / "meshes.csv").exists():
        packages(out, rows)
    results = []
    for cap in (0, 2048, 1024, 512):
        for mode in (
            "rgba",
            *PROFILES,
            "gpu-auto",
            "smallest-95",
            "avif+webp95",
            "masked-original",
        ):
            choices = {}
            for r in rows:
                target = max(int(r["width"]), int(r["height"]))
                desired = min(cap or target, target)
                if mode == "masked-original" and r["file"] in masked:
                    desired = target
                if max(int(r["w"]), int(r["h"])) != desired:
                    continue
                kind = r["codec"]
                if mode == "gpu-auto":
                    if kind != ("dxt1" if int(r["opaque"]) else "dxt5"):
                        continue
                elif mode == "avif+webp95":
                    if kind != ("avif-85" if int(r["opaque"]) else "webp-95"):
                        continue
                elif mode == "masked-original":
                    if kind != "webp-95":
                        continue
                elif mode == "smallest-95":
                    if kind not in ("webp-ll", "webp-95"):
                        continue
                    if r["file"] in choices and int(
                        choices[r["file"]]["encoded_bytes"]
                    ) <= int(r["encoded_bytes"]):
                        continue
                elif kind != mode:
                    continue
                choices[r["file"]] = r
            if not choices:
                continue
            selected = list(choices.values())

            def values(key, selected=selected):
                return np.array([float(item[key]) for item in selected])

            result = {
                "cap": cap,
                "codec": mode,
                "count": len(selected),
                "source": sum(int(r["source_bytes"]) for r in selected),
                "encoded": int(values("encoded_bytes").sum()),
                "mips": int(values("mips_bytes").sum()),
                "alpha_changed": int(values("alpha_changed").sum()),
                "alpha_max": int(values("alpha_max").max()),
                "lossless": sum(r["codec"] == "webp-ll" for r in selected),
            }
            for step in ("encode_ms", "decode_ms"):
                result[step] = round(float(np.median(values(step))), 2)
                result[step + "_p95"] = round(float(np.percentile(values(step), 95)), 2)
            for n in (128, 512):
                mse = values(f"mse{n}").mean()
                result[f"psnr{n}"] = (
                    round(float(10 * np.log10(255**2 / mse)), 2) if mse else "inf"
                )
                result[f"mae{n}"] = round(float(values(f"mae{n}").mean()), 4)
                worst = values(f"worst{n}")
                result[f"tile_p95_{n}"] = round(float(np.percentile(worst, 95)), 2)
                result[f"tile_max_{n}"] = round(float(worst.max()), 2)
                result[f"max_file_{n}"] = selected[worst.argmax()]["file"]
            results.append(result)
    write_csv(out / "summary.csv", results)


def png_url(im):
    data = io.BytesIO()
    im.save(data, format="PNG", compress_level=2)
    return "data:image/png;base64," + base64.b64encode(data.getvalue()).decode("ascii")


def gallery(root, out):
    with (out / "detail.csv").open(encoding="utf-8-sig") as stream:
        rows = list(csv.DictReader(stream))
    # Use the same region for every profile of each texture.
    candidates = [r for r in rows if r["cap"] == "512" and r["codec"] == "webp-95"]
    ranked = sorted(candidates, key=lambda r: float(r["worst"]), reverse=True)
    alpha = max(ranked, key=lambda r: int(r["zero_cross"]))
    names = dict.fromkeys(
        [
            r["file"]
            for r in (
                ranked[0],
                ranked[1] if len(ranked) > 1 else ranked[0],
                ranked[len(ranked) // 2],
                alpha,
            )
        ]
    )
    with (out / "native.csv").open(encoding="utf-8-sig") as stream:
        native = {r["file"]: r for r in csv.DictReader(stream) if r["cap"] == "1024"}
    examples = []
    for name in names:
        r = next(v for v in ranked if v["file"] == name)
        im = decode((root / name).read_bytes())
        ref = resize(im, 1024)
        x = max(0, min(ref.width - 128, int(r["x"]) - 48))
        y = max(0, min(ref.height - 128, int(r["y"]) - 48))
        nx = max(0, min(im.width - 128, int(native[name]["x"]) - 48))
        ny = max(0, min(im.height - 128, int(native[name]["y"]) - 48))
        variants = {}
        for cap, codec in [
            (0, "rgba"),
            (1024, "rgba"),
            (1024, "webp-95"),
            (1024, "webp-90"),
            (1024, "avif-85"),
            (1024, "dxt5"),
            (512, "rgba"),
            (512, "webp-95"),
        ]:
            raw = resize(im, cap)
            image = raw if codec == "rgba" else decode(encode(raw, codec))
            crop = (
                ref if cap == 0 else image.resize(ref.size, Image.Resampling.BILINEAR)
            ).crop((x, y, x + 128, y + 128))
            zoom = image.resize(im.size, Image.Resampling.BILINEAR).crop(
                (nx, ny, nx + 128, ny + 128)
            )
            variants[f"{cap} {codec}"] = [
                png_url(resize(image, 512)),
                png_url(crop),
                png_url(zoom),
            ]
        examples.append({"name": name, "x": x, "y": y, "variants": variants})
    template = Path(__file__).with_name("compare.html").read_text(encoding="utf-8")
    payload = json.dumps(examples, ensure_ascii=True).replace("<", r"\u003c")
    (out / "compare.html").write_text(
        template.replace("/*DATA*/[]", payload), encoding="utf-8"
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("resources", type=Path)
    parser.add_argument(
        "--out", type=Path, default=Path("artifacts/appearance-quality")
    )
    parser.add_argument("--jobs", type=int, default=4)
    parser.add_argument("--repeats", type=int, default=3)
    parser.add_argument("--limit", type=int, default=None)
    parser.add_argument(
        "--mode",
        choices=["textures", "meshes", "detail", "native", "summary", "gallery", "all"],
        default="all",
    )
    args = parser.parse_args()
    args.out.mkdir(exist_ok=True, parents=True)
    if args.repeats < 1 or args.jobs < 1:
        parser.error("jobs and repeats must be positive")
    if args.mode in ("all", "textures"):
        environment = {
            "python": platform.python_version(),
            "platform": platform.platform(),
            "pillow": Image.__version__,
            "webp": features.version("webp"),
            "avif": features.version("avif"),
            "jobs": args.jobs,
            "repeats": args.repeats,
        }
        print(environment, flush=True)
        (args.out / "environment.json").write_text(json.dumps(environment, indent=2))
        run(
            args,
            "textures",
            texture,
            sorted(args.resources.rglob("t_*.png"))[: args.limit],
        )
    if args.mode in ("all", "meshes"):
        run(args, "meshes", mesh, sorted(args.resources.rglob("*.obj"))[: args.limit])
    if args.mode in ("all", "detail"):
        run(
            args,
            "detail",
            detail,
            sorted(args.resources.rglob("t_*.png"))[: args.limit],
        )
    if args.mode in ("all", "native"):
        run(
            args,
            "native",
            native,
            sorted(args.resources.rglob("t_*.png"))[: args.limit],
        )
    if args.mode in ("all", "summary"):
        summarize(args.out)
    if args.mode in ("all", "gallery"):
        gallery(args.resources, args.out)


if __name__ == "__main__":
    main()
