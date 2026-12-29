"""Regression cases for the hearth patch and Steam release workflow."""
from __future__ import annotations

import io
import runpy
import shutil
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
from release_lib import directory_size, replace_directory, sha256_file  # noqa: E402

STAGE = runpy.run_path(str(TOOLS / "stage-workshop-release.py"))
VERIFY = runpy.run_path(str(TOOLS / "verify-workshop-release.py"))


class WorkshopRepairs(unittest.TestCase):
    def setUp(self) -> None:
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.destination = self.root / "game/Mods/EmeraldIsle"
        self.package = self.root / "source/EmeraldIsle"
        shutil.copytree(TOOLS.parent / "build/EmeraldIsle", self.package)
        self.assembly = self.package / "Assemblies/EmeraldIsle.dll"
        self.build_info = self.package / "About/BuildInfo.txt"
        self.build_info.write_text(
            f"version=v1.0.2\nassemblySha256={sha256_file(self.assembly)}\n"
            "packageId=patrickmee.emeraldisle\nworkshopId=3763433723\n"
        )

    def archive(self) -> Path:
        archive = self.root / "release.zip"
        with zipfile.ZipFile(archive, "w") as output:
            for path in self.package.rglob("*"):
                if path.is_file():
                    output.write(path, path.relative_to(self.package.parent))
        return archive

    def rejected(self, reason: str) -> None:
        result = subprocess.run([sys.executable, str(TOOLS / "validate-runtime-contracts.py"),
                                 str(self.package)], capture_output=True, text=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn(reason, result.stderr)

    def test_hauling_and_brewing_assignments(self) -> None:
        defs = self.package / "Defs/WorkGiverDefs/EI_CentralHearth_WorkGivers.xml"
        tree = ET.parse(defs)
        tree.getroot().remove(tree.find("WorkGiverDef[defName='EI_DoBillsHaulCentralHearth']"))
        tree.write(defs)
        self.rejected("EI_DoBillsHaulCentralHearth")
        recipe = self.package / "Defs/RecipeDefs/EI_OatWort_Recipes.xml"
        recipe.write_text(recipe.read_text().replace("<requiredGiverWorkType>Cooking</requiredGiverWorkType>", ""))
        self.rejected("EI_MakeOatWort/requiredGiverWorkType")

    def test_smoking_bills_require_mixing_and_nutrition_getter(self) -> None:
        recipe = self.package / "Defs/RecipeDefs/EI_SmokedMeat_Recipes.xml"
        recipe.write_text(recipe.read_text().replace("<allowMixingIngredients>true</allowMixingIngredients>", "")
                          .replace("EmeraldIsle.EI_SmokedMeatNutrition", "IngredientValueGetter_Nutrition"))
        for name in ("EI_SmokeMeat", "EI_SmokeMeatBulk"):
            self.rejected(name + "/allowMixingIngredients")
            self.rejected(name + "/ingredientValueGetterClass")

    def test_release_assembly_must_match_its_build(self) -> None:
        self.assembly.write_bytes(self.assembly.read_bytes()[:-1])
        self.rejected("checksum")

    def test_truncated_sections_fail_even_with_matching_or_absent_checksum(self) -> None:
        original = self.assembly.read_bytes()
        for removed in (1, 512, 2048):
            self.assembly.write_bytes(original[:-removed])
            with self.subTest(removed=removed, stamped=True):
                self.build_info.write_text(f"version=v1.0.2\nassemblySha256={sha256_file(self.assembly)}\n")
                self.rejected("PE section")
            with self.subTest(removed=removed, stamped=False):
                self.build_info.unlink()
                self.rejected("PE section")

    def test_unversioned_assembly_must_define_current_runtime_types(self) -> None:
        self.build_info.unlink()
        dll = self.assembly.read_bytes()
        self.assembly.write_bytes(dll.replace(b"EI_SmokedMeatNutrition", b"XX_SmokedMeatNutrition"))
        self.rejected("missing types")
        self.assembly.write_bytes(b"MZ")
        self.rejected("EmeraldIsle.dll")

    def test_missing_game_does_not_create_fake_installation(self) -> None:
        archive = self.archive()
        args = ["stage", "v1.0.2", "--archive", str(archive), "--expected-sha256", sha256_file(archive),
                "--destination", str(self.destination)]
        with patch.object(sys, "argv", args), redirect_stderr(io.StringIO()) as errors:
            self.assertEqual(STAGE["main"](), 1)
        self.assertIn("no compatible RimWorld installation", errors.getvalue())
        self.assertFalse(self.destination.parent.parent.exists())

    def test_wrong_version_and_incomplete_runtime_refused(self) -> None:
        game = self.destination.parent.parent
        game.mkdir()
        for version, reason in (("1.8.0", "no compatible"), ("1.7.5041", "incomplete"), ("1.6.4871", "incomplete")):
            (game / "Version.txt").write_text(version)
            with self.assertRaisesRegex(ValueError, reason):
                STAGE["require_game_install"](self.destination, ["1.6", "1.7"])

    def test_both_supported_versions_required(self) -> None:
        about = self.package / "About/About.xml"
        original = about.read_text()
        for version in ("1.6", "1.7"):
            with self.subTest(version=version):
                about.write_text(original.replace(f"<li>{version}</li>", ""))
                self.rejected("expected supported versions")

    def test_mac_game_layouts_and_legacy_packages(self) -> None:
        game = self.destination.parent.parent
        for name in ("Data/Core/About/About.xml", "Contents/MacOS/RimWorld",
                     "Contents/MacOS/Assembly-CSharp.dll"):
            path = game / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.touch()
        version = game / "Version.txt"
        version.write_text("1.7.5041 rev1065")
        check = STAGE["require_game_install"]
        check(self.destination, ["1.6", "1.7"])
        with self.assertRaisesRegex(ValueError, "no compatible"):
            check(self.destination, ["1.6"])
        version.write_text("1.6.4871 rev597")
        with self.assertRaisesRegex(ValueError, "incomplete"):
            check(self.destination, ["1.6", "1.7"])
        (game / "Contents/MacOS/RimWorld by Ludeon Studios").touch()
        managed = game / "Contents/Resources/Data/Managed"
        managed.mkdir(parents=True)
        (managed / "Assembly-CSharp.dll").touch()
        check(self.destination, ["1.6", "1.7"])
        check(self.destination, ["1.6"])

    def test_default_ignores_orphaned_mods_and_refuses_ambiguous_apps(self) -> None:
        library = self.root / "Library/Application Support/Steam/steamapps/common/RimWorld"
        old = library / "RimWorldMac.app"
        new = library / "RimWorld.app"
        (old / "Mods").mkdir(parents=True)
        new.mkdir()
        (new / "Version.txt").write_text("1.7.5041")
        with patch.object(Path, "home", return_value=self.root):
            self.assertEqual(STAGE["default_destination"](), new / "Mods/EmeraldIsle")
            (old / "Version.txt").write_text("1.6.4871")
            with self.assertRaisesRegex(ValueError, "no unique"):
                STAGE["default_destination"]()

    def test_only_legacy_backup_is_migrated(self) -> None:
        legacy = self.destination.with_name("EmeraldIsle.previous")
        legacy.mkdir(parents=True)
        (legacy / "unique").write_text("original")
        replace_directory(self.package, self.destination)
        previous = self.root / "game/ModStagingBackups/EmeraldIsle.previous"
        self.assertEqual((previous / "unique").read_text(), "original")
        self.assertFalse(legacy.exists())

    def test_repeated_staging_keeps_last_distinct_release(self) -> None:
        self.destination.mkdir(parents=True)
        (self.destination / "old").write_text("rollback")
        replace_directory(self.package, self.destination)
        previous = self.root / "game/ModStagingBackups/EmeraldIsle.previous"
        original_inode = self.destination.stat().st_ino
        replace_directory(self.package, self.destination)
        self.assertEqual(self.destination.stat().st_ino, original_inode)
        self.assertEqual((previous / "old").read_text(), "rollback")
        self.assertFalse((previous.parent / "EmeraldIsle.lock").exists())
        (self.package / "new").write_text("update")
        replace_directory(self.package, self.destination)
        self.assertTrue((self.destination / "new").exists())
        self.assertTrue((previous / "About/About.xml").exists())
        self.assertFalse((previous / "new").exists())

    def test_competing_backups_are_preserved(self) -> None:
        legacy = self.destination.with_name("EmeraldIsle.previous")
        previous = self.root / "game/ModStagingBackups/EmeraldIsle.previous"
        for index, folder in enumerate((legacy, previous)):
            folder.mkdir(parents=True)
            (folder / "unique").write_text(str(index))
        with self.assertRaisesRegex(ValueError, "two backups"):
            replace_directory(self.package, self.destination)
        self.assertFalse(self.destination.exists())
        self.assertEqual((legacy / "unique").read_text(), "0")
        self.assertEqual((previous / "unique").read_text(), "1")

    def test_manifest_must_belong_to_installed_item_even_if_all_files_match(self) -> None:
        cache = self.root / "workshop/content/294100/3763433723"
        shutil.copytree(self.package, cache)
        archive = self.archive()
        details = dict(result=1, publishedfileid="3763433723", consumer_app_id=294100,
                       file_size=directory_size(cache), time_updated=1, hcontent_file="222")
        main = VERIFY["main"]
        args = ["verify", "v1.0.2", "--archive", str(archive), "--subscription", str(cache)]
        acf = self.root / "workshop/appworkshop_294100.acf"
        with (
            patch.dict(main.__globals__, public_details=lambda: details),
            patch.object(sys, "argv", args),
            redirect_stdout(io.StringIO()),
            redirect_stderr(io.StringIO()),
        ):
            self.assertEqual(main(), 1)
            for installed, expected in (("111", 1), ("222", 0)):
                acf.write_text(
                    '"AppWorkshop" { "appid" "294100" "WorkshopItemsInstalled" { '
                    '"123" { "manifest" "222" } "3763433723" { "manifest" "' + installed + '" } } '
                    '"WorkshopItemDetails" { "3763433723" { "latest_manifest" "222" } } }'
                )
                self.assertEqual(main(), expected)
            (cache / "About/Preview.png").write_bytes(b"changed")
            self.assertEqual(main(), 1)
            args[-1] = str(self.package)
            self.assertEqual(main(), 1)
