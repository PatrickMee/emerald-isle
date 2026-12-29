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
import xml.etree.ElementTree as ET
from pathlib import Path

from release_lib import extract_archive, replace_directory, sha256_file


def read_build_info(package: Path) -> dict[str, str]:
    path = package / "About" / "BuildInfo.txt"
    if not path.is_file():
        raise ValueError("release artifact is missing About/BuildInfo.txt")
    return dict(line.split("=", 1) for line in path.read_text().splitlines() if "=" in line)


def default_destination() -> Path:
    library = Path.home() / "Library/Application Support/Steam/steamapps/common/RimWorld"
    # A leftover Mods folder can survive Steam replacing the application.
    apps = [library / name for name in ("RimWorld.app", "RimWorldMac.app")
            if (library / name / "Version.txt").is_file()]
    if len(apps) != 1:
        raise ValueError("no unique RimWorld installation; specify --destination")
    return apps[0] / "Mods/EmeraldIsle"


def require_game_install(destination: Path, supported: list[str]) -> None:
    root = destination.parent.parent
    if destination.parent.name != "Mods" or destination.name != "EmeraldIsle":
        raise ValueError("destination must be the game's Mods/EmeraldIsle folder")
    version = root / "Version.txt"
    text = version.read_text(encoding="utf-8-sig").strip() if version.is_file() else ""
    match = re.match(r"(1\.[67])\.\d+\b", text)
    if not match or match[1] not in supported:
        raise ValueError("no compatible RimWorld installation at destination; check --destination")
    if match[1] == "1.7":
        runtimes = (
            ("Contents/MacOS/RimWorld", "Contents/MacOS/Assembly-CSharp.dll"),
            ("RimWorld.exe", "Assembly-CSharp.dll"),
            ("RimWorld", "Assembly-CSharp.dll"),
        )
    else:
        runtimes = (
            ("Contents/MacOS/RimWorld by Ludeon Studios", "Contents/Resources/Data/Managed/Assembly-CSharp.dll"),
            ("RimWorldWin64.exe", "RimWorldWin64_Data/Managed/Assembly-CSharp.dll"),
            ("RimWorldLinux", "RimWorldLinux_Data/Managed/Assembly-CSharp.dll"),
        )
    if not (root / "Data/Core/About/About.xml").is_file() or not any(
        (root / exe).is_file() and (root / assembly).is_file() for exe, assembly in runtimes
    ):
        raise ValueError("incomplete RimWorld installation; expected Core content, executable and game assembly")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("version", help="published GitHub tag, for example v0.5.0")
    parser.add_argument(
        "--expected-sha256", required=True, help="archive SHA-256 from the approved release record",
    )
    parser.add_argument("--archive", type=Path, help="use a previously downloaded release ZIP")
    parser.add_argument("--destination", type=Path, help="installed game Mods/EmeraldIsle folder")
    args = parser.parse_args()
    if not re.fullmatch(r"[0-9a-fA-F]{64}", args.expected_sha256):
        parser.error("--expected-sha256 must contain exactly 64 hexadecimal digits")
    repo = Path(__file__).resolve().parent.parent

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
            destination = args.destination.absolute() if args.destination else default_destination()
            about = ET.parse(package / "About/About.xml")
            require_game_install(destination, [v.text for v in about.findall("supportedVersions/li")])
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
