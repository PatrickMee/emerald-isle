#!/usr/bin/env python3
"""Download and stage the exact GitHub release artifact for Steam upload."""

from __future__ import annotations

import argparse
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request
from pathlib import Path

from release_lib import extract_archive, replace_directory, sha256_file


def read_build_info(package: Path) -> dict[str, str]:
    path = package / "About" / "BuildInfo.txt"
    if not path.is_file():
        raise ValueError("release artifact is missing About/BuildInfo.txt")
    return dict(line.split("=", 1) for line in path.read_text().splitlines() if "=" in line)


def require_game_install(destination: Path) -> None:
    root = destination.parent.parent
    if destination.parent.name != "Mods" or destination.name != "EmeraldIsle":
        raise ValueError("destination must be the game's Mods/EmeraldIsle folder")
    version = root / "Version.txt"
    if not version.is_file() or not version.read_text(encoding="utf-8-sig").strip().startswith("1.6."):
        raise ValueError("no RimWorld 1.6 installation at destination; check --destination")
    # Check the game beside Mods, including custom Steam library locations.
    runtimes = (
        ("Contents/MacOS/RimWorld by Ludeon Studios", "Contents/Resources/Data"),
        ("RimWorldWin64.exe", "RimWorldWin64_Data"),
        ("RimWorldLinux", "RimWorldLinux_Data"),
    )
    if not (root / "Data/Core/About/About.xml").is_file() or not any(
        (root / exe).is_file() and (root / data / "Managed/Assembly-CSharp.dll").is_file()
        for exe, data in runtimes
    ):
        raise ValueError("incomplete RimWorld installation; expected Core content, executable and game assembly")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("version", help="published GitHub tag, for example v0.5.0")
    parser.add_argument(
        "--expected-sha256", required=True, help="archive SHA-256 from the approved release record",
    )
    parser.add_argument("--archive", type=Path, help="use a previously downloaded release ZIP")
    parser.add_argument("--destination", type=Path, default=Path.home() / "Library/Application Support/Steam/steamapps/common/RimWorld/RimWorldMac.app/Mods/EmeraldIsle")
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9a-fA-F]{64}", args.expected_sha256):
        parser.error("--expected-sha256 must contain exactly 64 hexadecimal digits")
    repo = Path(__file__).resolve().parent.parent
    destination = args.destination.absolute()

    with tempfile.TemporaryDirectory(prefix="emerald-isle-release-") as temporary:
        working = Path(temporary)
        archive = working / "release.zip"
        if args.archive is None:
            url = f"https://github.com/PatrickMee/emerald-isle/releases/download/{args.version}/EmeraldIsle-{args.version}.zip"
            print(f"Downloading exact GitHub release asset: {url}")
            urllib.request.urlretrieve(url, archive)
        else:
            if not args.archive.is_file():
                parser.error(f"archive does not exist: {args.archive}")
            shutil.copyfile(args.archive, archive)
        actual_digest = sha256_file(archive)
        if actual_digest != args.expected_sha256.lower():
            print(f"Steam staging refused: ZIP SHA-256 mismatch (got {actual_digest}).", file=sys.stderr)
            return 1
        try:
            package = extract_archive(archive, working / "extracted")
            info = read_build_info(package)
        except (OSError, ValueError) as error:
            print(f"Steam staging refused: {error}", file=sys.stderr)
            return 1
        expected = {
            "version": args.version,
            "packageId": "patrickmee.emeraldisle",
            "workshopId": "3763433723",
        }
        for key, value in expected.items():
            if info.get(key) != value:
                print(f"Steam staging refused: BuildInfo {key} is {info.get(key)!r}, expected {value!r}", file=sys.stderr)
                return 1
        validators = [
            [str(repo / "tools" / "validate-release-safety.sh"), str(package)],
            [sys.executable, str(repo / "tools" / "validate-texture-paths.py"), str(package)],
            [sys.executable, str(repo / "tools" / "validate-runtime-contracts.py"), str(package)],
        ]
        for command in validators:
            subprocess.run(command, check=True)
        try:
            require_game_install(destination)
            replace_directory(package, destination)
        except (OSError, RuntimeError, ValueError) as error:
            print(f"Steam staging refused: {error}", file=sys.stderr)
            return 1

    print(f"Exact {args.version} release artifact staged at {destination}")
    print("MAINTAINER UPLOAD STEPS:")
    print("  1. Launch RimWorld through Steam and select the local EmeraldIsle mod folder.")
    print("  2. Upload to existing Workshop item 3763433723; do not create a new item.")
    print("  3. Paste the approved change note, finish the upload, then verify from another subscriber machine.")
    print(f"  4. On that machine run: python3 tools/verify-workshop-release.py {args.version}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
