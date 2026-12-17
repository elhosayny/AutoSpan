"""Pack AutoSpan once and build and run each isolated consumer configuration."""

import json
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory
from uuid import uuid4


ROOT = Path(__file__).resolve().parents[1]
FIXTURE = ROOT / "tests" / "AutoSpan.PackageSmoke"
PROJECT = "AutoSpan.PackageSmoke.csproj"
NUGET_ORG = "https://api.nuget.org/v3/index.json"
MATRIX = [
    ("net8-inbox-no-di", "8.0.100", "net8.0", "8.0", "", ""),
    ("net8-packages", "8.0.100", "net8.0", "8.0", "8.0.0", "8.0.0"),
    ("net10-inbox-no-di", "10.0.404", "net10.0", "8.0", "", ""),
    ("net10-packages", "10.0.404", "net10.0", "14.0", "11.0.0", "10.0.0"),
]


def run(cwd, *args):
    print("+ dotnet", *args, flush=True)
    subprocess.run(["dotnet", *args], cwd=cwd, check=True)


def verify(work):
    version = "0.1.0-matrix." + uuid4().hex
    artifacts = work / "artifacts"
    run(ROOT, "pack", "src/AutoSpan/AutoSpan.csproj", "-c", "Release", "-o", str(artifacts),
        "-m:1", "-p:UseSharedCompilation=false", f"-p:Version={version}")

    for name, sdk, framework, language, diagnostic_source, di in MATRIX:
        row = work / name
        row.mkdir()
        (row / "global.json").write_text(json.dumps({
            "sdk": {"version": sdk, "rollForward": "disable", "allowPrerelease": False}
        }), encoding="utf-8")
        for path in FIXTURE.iterdir():
            if path.suffix in {".cs", ".csproj"}:
                shutil.copyfile(path, row / path.name)

        properties = [
            f"-p:AutoSpanPackageVersion={version}",
            f"-p:ConsumerTargetFramework={framework}",
            f"-p:ConsumerLangVersion={language}",
            f"-p:DiagnosticSourceVersion={diagnostic_source}",
            f'-p:UseDependencyInjection={"true" if di else "false"}',
            f"-p:DiVersion={di}",
        ]
        print(f"\n=== {name}: SDK {sdk}, {framework}, C# {language} ===", flush=True)
        run(row, "--version")
        run(row, "restore", PROJECT, "--source", str(artifacts), "--source", NUGET_ORG,
            "--packages", str(work / "packages"), "-m:1", *properties)
        run(row, "build", PROJECT, "-c", "Release", "--no-restore", "-m:1",
            "-p:UseSharedCompilation=false", *properties)
        run(row, str(row / "bin" / "Release" / framework / "AutoSpan.PackageSmoke.dll"))

    print(f"\nAll {len(MATRIX)} compatibility rows passed.", flush=True)


if __name__ == "__main__":
    with TemporaryDirectory(prefix="autospan-compat-") as directory:
        verify(Path(directory))
