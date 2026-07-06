import os
import sys

def msg_system(command: str, error_msg: str = "Error executing command: {command}\n"):
    if os.system(command) != 0:
        print(error_msg.format(command=command), file=sys.stderr)
        sys.exit(1)

def init_repo():
    global target_path
    msg_system(f"git clone git@github.com:godotengine/godot.git {target_path} --depth=1")
    msg_system(f"git clone git@github.com:Zylann/godot_voxel.git {os.path.join(target_path,'modules/voxel')} --depth=1")

def is_inited() -> bool:
    global target_path
    return os.path.exists(os.path.join(target_path, ".git")) and os.path.exists(os.path.join(target_path, "modules/voxel/.git"))

def update_repo():
    msg_system("git pull")
    os.chdir("modules/voxel")
    msg_system("git pull")
    os.chdir("../..")

def compile_godot():
    msg_system("scons platform=linuxbsd module_mono_enabled=yes", "Error compiling Godot with Mono support. Please check the output for details.\n")
    msg_system("./bin/godot.linuxbsd.editor.x86_64.mono --headless --generate-mono-glue modules/mono/glue", "Error generating Mono glue. Please check the output for details.\n")
    if os.system("dotnet nuget add source ~/MyLocalNugetSource --name MyLocalNugetSource"):
        print("Local source MyLocalNugetSource exists. Skipped...")

def main():
    global target_path
    if len(sys.argv) < 2:
        target_path = "./terraria3d-specified-version"
    else:
        target_path = sys.argv[1]
    os.chdir(target_path)
    if is_inited():
        update_repo()
    else:
        init_repo()

if __name__ == "__main__":
    main()

