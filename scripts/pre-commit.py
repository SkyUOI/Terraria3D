import shutil
import subprocess
import sys


def _run_tool(name: str, args: list[str]) -> int:
    exe = shutil.which(name)
    if exe is None:
        print(f"{name} is not installed. Skipping.")
        return 0
    result = subprocess.run([exe, *args], check=False)
    return result.returncode


def main() -> int:
    check_only = "--check" in sys.argv[1:]
    dotnet_args = ["format", "Terraria3D.sln", "--exclude", "addons"]
    ruff_args = ["format"]
    if check_only:
        dotnet_args.append("--verify-no-changes")
        ruff_args.append("--check")

    rc = 0
    rc |= _run_tool("dotnet", dotnet_args)
    rc |= _run_tool("ruff", ruff_args)
    return 1 if rc else 0


if __name__ == "__main__":
    raise SystemExit(main())
