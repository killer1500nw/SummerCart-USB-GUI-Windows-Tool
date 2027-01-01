"""Build the offline Windows x64 release with the pinned upstream deployer."""
import argparse
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile
from urllib.request import urlopen
from zipfile import ZipFile, ZIP_DEFLATED

ROOT = Path(__file__).resolve().parent
ARCHIVE = "sc64-deployer-windows-v2.20.2.zip"
URL = "https://github.com/Polprzewodnikowy/SummerCart64/releases/download/v2.20.2/" + ARCHIVE
ARCHIVE_SHA = "6ea8bbd890d3253fd7e866382c071a407f2ab0a4ece45f542747eb57c36ac578"
HELPER_SHA = "6017af474085143a4f0270537db48780a727cded1db6ad0a94f521f3025fd868"


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def build(offline_archive):
    version = (ROOT / "VERSION").read_text().strip()
    compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    dist = ROOT / "dist"
    dist.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=dist) as directory:
        work = Path(directory)
        archive = offline_archive
        if archive is None:
            archive = work / ARCHIVE
            with urlopen(URL, timeout=90) as response:
                archive.write_bytes(response.read())
        if sha256(archive) != ARCHIVE_SHA:
            raise ValueError("Unexpected upstream ZIP digest")
        helper = work / "sc64deployer.exe"
        with ZipFile(archive) as upstream:
            helper.write_bytes(upstream.read(helper.name))
        if sha256(helper) != HELPER_SHA:
            raise ValueError("Unexpected deployer digest")

        app = work / "SummerCartUSB.exe"
        subprocess.run([compiler, "/nologo", "/platform:x64", "/target:winexe", "/optimize+",
                        f"/resource:{helper},BuiltInDeployer", f"/out:{app}", ROOT / "SummerCartUSB.cs", ROOT / "RomDestination.cs", ROOT / "MenuUpdate.cs", ROOT / "FirmwareWindow.cs"], check=True)
        package = work / f"SummerCartUSB-v{version}-windows-x64.zip"
        with ZipFile(package, "w", ZIP_DEFLATED) as bundle:
            for file in [app, ROOT / "README.md", *sorted((ROOT / "notices").glob("*"))]:
                bundle.write(file, file.name if file == app else file.relative_to(ROOT))
        # Exercise the executable from the ZIP in a clean temporary directory.
        clean = work / "clean"
        clean.mkdir()
        with ZipFile(package) as bundle:
            if bundle.testzip() is not None:
                raise ValueError("Invalid release ZIP")
            bundle.extract(app.name, clean)
        runner = work / "SmokeTest.exe"
        subprocess.run([compiler, "/nologo", "/platform:x64", f"/out:{runner}", ROOT / "release/SmokeTest.cs"], check=True)
        subprocess.run([runner, clean / app.name], cwd=clean, env=dict(os.environ, TEMP=str(clean), TMP=str(clean)),
                       check=True, timeout=30)
        backup_test = work / "BackupTest.exe"
        subprocess.run([compiler, "/nologo", "/platform:x64", f"/out:{backup_test}",
                        ROOT / "MenuUpdate.cs", ROOT / "FirmwareWindow.cs", ROOT / "release/BackupTest.cs"], check=True)
        subprocess.run([backup_test, clean], check=True, timeout=30)
        menu_test = work / "MenuTest.exe"
        subprocess.run([compiler, "/nologo", f"/out:{menu_test}", ROOT / "MenuUpdate.cs",
                        ROOT / "release/MenuTest.cs"], check=True)
        subprocess.run([menu_test, clean], check=True, timeout=30)
        destination_test = work / "DestinationTest.exe"
        subprocess.run([compiler, "/nologo", f"/out:{destination_test}", ROOT / "RomDestination.cs",
                        ROOT / "release/DestinationTest.cs"], check=True)
        subprocess.run([destination_test], check=True, timeout=30)
        checksum = work / (package.name + ".sha256")
        checksum.write_text(f"{sha256(package)}  {package.name}\n", encoding="ascii")
        package.replace(dist / package.name)
        checksum.replace(dist / checksum.name)
        print(f"Verified {package.name}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", nargs="?", type=Path, help="local copy of the pinned Windows deployer ZIP")
    build(parser.parse_args().archive)
