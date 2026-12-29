#!/usr/bin/env python3
"""Verify Steam's public item and a subscriber cache against a release package."""

from __future__ import annotations

import argparse
import json
import shlex
import sys
import tempfile
import urllib.parse
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

from release_lib import directory_manifest, directory_size, extract_archive


ITEM_ID = "3763433723"


def public_details() -> dict[str, object]:
    data = urllib.parse.urlencode({"itemcount": "1", "publishedfileids[0]": ITEM_ID}).encode()
    request = urllib.request.Request(
        "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/",
        data=data,
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        payload = json.load(response)
    return payload["response"]["publishedfiledetails"][0]


def installed_manifest(subscription: Path) -> str:
    # Use Steam's installed record, never WorkshopItemDetails.latest_manifest
    # (the latter can already name an update still waiting to download).
    if subscription.parts[-3:] != ("content", "294100", ITEM_ID):
        raise ValueError("expected Steam's workshop/content/294100/" + ITEM_ID)
    if any(path.is_symlink() for path in (subscription, *subscription.parents[:2])):
        raise ValueError("linked subscriber folder cannot establish an independent cache")
    acf = subscription.parents[2] / "appworkshop_294100.acf"
    tokens = iter(shlex.split(acf.read_text(encoding="utf-8-sig")))
    stack = []
    app = ("AppWorkshop",)
    installed = app + ("WorkshopItemsInstalled", ITEM_ID)
    manifest = app_id = None
    for key in tokens:
        if key == "}":
            if not stack:
                raise ValueError("unexpected closing brace in Steam manifest")
            stack.pop()
            continue
        value = next(tokens, None)
        if value == "{":
            stack.append(key)
        elif value is None or value == "}":
            raise ValueError("incomplete Steam manifest")
        elif tuple(stack) == app and key == "appid":
            app_id = value
        elif tuple(stack) == installed and key == "manifest":
            if manifest is not None:
                raise ValueError("ambiguous Steam item manifest")
            manifest = value
    if stack or app_id != "294100" or not manifest or not manifest.isdecimal() or int(manifest) == 0:
        raise ValueError("missing or invalid installed RimWorld Workshop manifest")
    return manifest


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("version")
    parser.add_argument("--archive", type=Path, help="downloaded GitHub release ZIP")
    parser.add_argument(
        "--subscription",
        type=Path,
        default=Path.home() / f"Library/Application Support/Steam/steamapps/workshop/content/294100/{ITEM_ID}",
    )
    args = parser.parse_args()
    repo = Path(__file__).resolve().parent.parent
    archive = (args.archive or repo / "build" / "downloads" / f"EmeraldIsle-{args.version}.zip").resolve()
    if args.archive is None:
        archive.parent.mkdir(parents=True, exist_ok=True)
        url = f"https://github.com/PatrickMee/emerald-isle/releases/download/{args.version}/{archive.name}"
        print(f"Downloading exact GitHub release asset: {url}")
        urllib.request.urlretrieve(url, archive)
    with tempfile.TemporaryDirectory(prefix="emerald-isle-verify-") as temporary:
        try:
            expected = extract_archive(archive, Path(temporary))
        except ValueError as error:
            print(f"Verification refused: {error}", file=sys.stderr)
            return 1
        build_info_path = expected / "About" / "BuildInfo.txt"
        if not build_info_path.is_file():
            print("Verification refused: archive is missing About/BuildInfo.txt", file=sys.stderr)
            return 1
        build_info = build_info_path.read_text(encoding="utf-8")
        if f"version={args.version}\n" not in build_info:
            print("Verification refused: archive BuildInfo version does not match", file=sys.stderr)
            return 1
        details = public_details()
        if (details.get("result") != 1 or str(details.get("publishedfileid")) != ITEM_ID
                or str(details.get("consumer_app_id")) != "294100"):
            print("FAILED: Steam did not return the Emerald Isle item for RimWorld.", file=sys.stderr)
            return 1
        expected_size = directory_size(expected)
        public_size = int(details["file_size"])
        updated = datetime.fromtimestamp(int(details["time_updated"]), tz=timezone.utc).isoformat()
        print(f"Steam public content manifest: {details.get('hcontent_file')}")
        print(f"Steam public update time: {updated}")
        print(f"Expected/public uncompressed bytes: {expected_size}/{public_size}")
        if public_size != expected_size:
            print("FAILED: Steam's public package size does not match the release artifact.", file=sys.stderr)
            return 1
        subscription = args.subscription.absolute()
        try:
            local_manifest = installed_manifest(subscription)
        except (OSError, ValueError) as error:
            print(f"FAILED: cannot verify Steam's installed manifest: {error}", file=sys.stderr)
            return 1
        if local_manifest != str(details.get("hcontent_file")):
            print(f"FAILED: installed manifest {local_manifest} differs from Steam's public manifest.", file=sys.stderr)
            return 1
        if not subscription.is_dir() or directory_manifest(subscription) != directory_manifest(expected):
            print("FAILED: this machine's Workshop subscription is not the published release artifact.", file=sys.stderr)
            print("Exit RimWorld and Steam, restart Steam, then unsubscribe/resubscribe and run this check again.", file=sys.stderr)
            return 1
    print(f"PASS: installed and public manifests match. This cache matches every {args.version} file.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
