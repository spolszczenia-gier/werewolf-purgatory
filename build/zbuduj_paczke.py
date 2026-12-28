"""Buduje paczke: python build/zbuduj_paczke.py --wersja 0.9.0-beta

Kompiluje instalator z src/ (wymaga .NET SDK 8+) i sklada ZIP w dist/.
"""
import argparse, datetime, hashlib, shutil, subprocess, zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
FOLDER = "Spolszczenie Purgatory"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--wersja", required=True)
    a = ap.parse_args()
    dist = REPO / "dist"
    exe = dist / "_exe"
    shutil.rmtree(exe, ignore_errors=True)
    subprocess.run(["dotnet", "publish", str(REPO / "src/Instalator.csproj"), "-c", "Release", "-r", "win-x64",
                    "--self-contained", "true", "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
                    "-p:DebugType=None", "-o", str(exe), "-v", "q", "--nologo"], check=True)
    pkg = dist / FOLDER
    shutil.rmtree(pkg, ignore_errors=True)
    dane = pkg / "dane"
    (dane / ".tools/uabea").mkdir(parents=True)
    (dane / "translation_work/purgatory").mkdir(parents=True)
    shutil.copy2(exe / "Instalator.exe", pkg / "Zainstaluj spolszczenie.exe")
    for p in (REPO / "zasoby").iterdir():
        shutil.copy2(p, pkg / p.name)
    shutil.copy2(REPO / "lib/classdata.tpk", dane / ".tools/uabea/classdata.tpk")
    shutil.copy2(REPO / "tlumaczenie/latka.json", dane / "translation_work/purgatory/latka.json")
    (dane / "wersja.txt").write_text(f"Spolszczenie {a.wersja} ({datetime.date.today().isoformat()})", encoding="utf-8")
    shutil.rmtree(exe)
    z = dist / f"Spolszczenie-Purgatory-{a.wersja}.zip"
    with zipfile.ZipFile(z, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as zf:
        for p in sorted(pkg.rglob("*")):
            if p.is_file():
                zf.write(p, p.relative_to(dist).as_posix())
    h = hashlib.sha256(z.read_bytes()).hexdigest()
    (dist / "SHA256SUMS.txt").write_text(f"{h}  {z.name}\n", encoding="utf-8")
    print(z.name, f"{z.stat().st_size/1048576:.1f} MB", h)


if __name__ == "__main__":
    main()
