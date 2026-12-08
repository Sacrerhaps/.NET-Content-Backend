#!/usr/bin/env python3
"""Write AVIF copies of the images under wwwroot/img, plus the manifest the app reads.

Usage: python3 tools/make_image_variants.py [wwwroot]

Needs Pillow built with AVIF support (Pillow 11.3 or newer). For every PNG or JPEG under
wwwroot/img (logos are skipped) it writes narrower copies to wwwroot/img-opt/<path>/<width>.avif
and records them in wwwroot/img-opt/manifest.json:

    { "/img/hero.png": { "w": 1600, "h": 900, "v": [800, 1200] } }

ImageVariants reads that file at startup. A page asks for a copy with ?w=800 and the
ImageVariantMiddleware answers with the AVIF file when the browser accepts it.
"""
import json
import os
import shutil
import sys

from PIL import Image

root = sys.argv[1] if len(sys.argv) > 1 else os.path.join("src", "ContentBackend.Web", "wwwroot")
img_dir = os.path.join(root, "img")
out_dir = os.path.join(root, "img-opt")
shutil.rmtree(out_dir, ignore_errors=True)

manifest = {}
for folder, _, files in os.walk(img_dir):
    for name in sorted(files):
        if not name.lower().endswith((".png", ".jpg", ".jpeg")) or name.startswith("logo-"):
            continue
        path = os.path.join(folder, name)
        rel = os.path.relpath(path, root).replace(os.sep, "/")
        with Image.open(path) as im:
            width, height = im.size
            widths = [w for w in (400, 800, 1200) if w < width]
            # Wide images are drawn large, so they skip the smallest copy.
            if width >= 1400:
                widths = [w for w in widths if w >= 800]
            if not widths:
                continue
            stem = rel[len("img/"):].rsplit(".", 1)[0]
            for w in widths:
                target = os.path.join(out_dir, stem, f"{w}.avif")
                os.makedirs(os.path.dirname(target), exist_ok=True)
                copy = im.convert("RGB").resize((w, round(height * w / width)))
                copy.save(target, quality=55)
        manifest["/" + rel] = {"w": width, "h": height, "v": widths}

with open(os.path.join(out_dir, "manifest.json"), "w", encoding="utf-8") as f:
    json.dump(manifest, f, indent=2, sort_keys=True)
    f.write("\n")
print(f"{len(manifest)} images, manifest written to {out_dir}")
