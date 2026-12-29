#!/usr/bin/env python3
"""Shared helpers for Emerald Isle release tooling."""

from __future__ import annotations

import hashlib
import os
import shutil
import tempfile
import zipfile
from pathlib import Path, PurePosixPath


MAX_ARCHIVE_FILES = 10_000
MAX_ARCHIVE_BYTES = 512 * 1024 * 1024


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def directory_manifest(root: Path) -> dict[str, tuple[int, str]]:
    return {
        path.relative_to(root).as_posix(): (path.stat().st_size, sha256_file(path))
        for path in sorted(root.rglob("*"))
        if path.is_file()
    }


def directory_size(root: Path) -> int:
    return sum(size for size, _digest in directory_manifest(root).values())


def validate_archive_members(archive: zipfile.ZipFile) -> None:
    members = archive.infolist()
    if len(members) > MAX_ARCHIVE_FILES:
        raise ValueError("archive contains too many entries")
    if sum(member.file_size for member in members) > MAX_ARCHIVE_BYTES:
        raise ValueError("archive expands beyond the 512 MiB safety limit")
    names: set[str] = set()
    for member in members:
        if member.flag_bits & 0x1:
            raise ValueError(f"archive contains an encrypted entry: {member.filename}")
        if "\\" in member.filename:
            raise ValueError(f"archive path uses a backslash: {member.filename}")
        if member.filename in names:
            raise ValueError(f"archive contains a duplicate path: {member.filename}")
        names.add(member.filename)
        path = PurePosixPath(member.filename)
        if path.is_absolute() or ".." in path.parts:
            raise ValueError(f"unsafe archive path: {member.filename}")
        if not path.parts or path.parts[0] != "EmeraldIsle":
            raise ValueError(f"archive member is outside EmeraldIsle/: {member.filename}")
        mode = member.external_attr >> 16
        if mode and (mode & 0o170000) == 0o120000:
            raise ValueError(f"archive contains a symbolic link: {member.filename}")


def extract_archive(archive_path: Path, destination: Path) -> Path:
    with zipfile.ZipFile(archive_path) as archive:
        validate_archive_members(archive)
        archive.extractall(destination)
    package = destination / "EmeraldIsle"
    if not (package / "About" / "About.xml").is_file():
        raise ValueError("archive is missing EmeraldIsle/About/About.xml")
    return package


def replace_directory(source: Path, destination: Path) -> None:
    """Install a verified copy, rolling back on failure and keeping one backup."""
    if destination.name != "EmeraldIsle":
        raise ValueError(f"refusing unexpected destination: {destination}")
    backup_root = destination.parent.parent / "ModStagingBackups"
    previous = backup_root / "EmeraldIsle.previous"
    legacy_previous = destination.with_name("EmeraldIsle.previous")
    legacy_incoming = destination.with_name("EmeraldIsle.incoming")
    for path in (
        destination, destination.parent, destination.parent.parent,
        backup_root, previous, legacy_previous, legacy_incoming,
    ):
        if path.is_symlink():
            raise ValueError(f"refusing symbolic-link staging path: {path}")
    if legacy_incoming.exists():
        raise ValueError(f"existing incoming package requires inspection: {legacy_incoming}")
    for path in (destination, previous, legacy_previous):
        if path.exists() and not path.is_dir():
            raise ValueError(f"expected a staging directory: {path}")

    expected = directory_manifest(source)
    destination.parent.mkdir(parents=True, exist_ok=True)
    backup_root.mkdir(parents=True, exist_ok=True)
    if backup_root.stat().st_dev != destination.parent.stat().st_dev:
        raise ValueError("staging backups must share the Mods filesystem")

    lock = backup_root / "EmeraldIsle.lock"
    try:
        lock.mkdir()
    except FileExistsError as error:
        raise ValueError(f"another staging operation is active or needs recovery: {lock}") from error

    release_lock = True
    try:
        # Retrying an upload must not rotate away the last distinct release.
        if destination.exists():
            if any(path.is_symlink() for path in destination.rglob("*")):
                raise ValueError("refusing linked files in the installed package")
            if directory_manifest(destination) == expected:
                if legacy_previous.exists():
                    if previous.exists():
                        raise ValueError("two backups; inspect both before staging")
                    os.replace(legacy_previous, previous)
                return

        transaction = Path(tempfile.mkdtemp(prefix="EmeraldIsle-", dir=backup_root))
        incoming = transaction / "incoming"
        original = transaction / "original"
        older = transaction / "older-backup"
        legacy = transaction / "legacy-backup"
        installed = False
        try:
            shutil.copytree(source, incoming)
            if directory_manifest(incoming) != expected:
                raise ValueError("incoming package differs from the release archive")
            if destination.exists():
                os.replace(destination, original)
            os.replace(incoming, destination)
            installed = True
            if directory_manifest(destination) != expected:
                raise ValueError("installed package differs from the release archive")

            if legacy_previous.exists():
                os.replace(legacy_previous, legacy)
            if original.exists():
                if previous.exists():
                    os.replace(previous, older)
                os.replace(original, previous)
            elif legacy.exists():
                # An interrupted older installer may have left no active
                # directory. Its only backup must survive transaction cleanup.
                if previous.exists():
                    raise ValueError("two backups and no active mod; inspect both before staging")
                os.replace(legacy, previous)
        except BaseException:
            try:
                if installed:
                    os.replace(destination, incoming)
                if original.exists():
                    os.replace(original, destination)
                if older.exists():
                    os.replace(older, previous)
                if legacy.exists():
                    os.replace(legacy, legacy_previous)
            except OSError as error:
                release_lock = False
                raise RuntimeError(f"staging rollback failed; recovery files are in {transaction}") from error
            shutil.rmtree(transaction)
            raise
        shutil.rmtree(transaction)
    finally:
        if release_lock:
            lock.rmdir()
