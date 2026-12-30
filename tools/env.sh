# Where Godot and .NET live on this machine (Windows programs, called from WSL).
G=/mnt/c/Users/kotaf/Downloads/Godot_v4.8-stable_mono_win64/Godot_v4.8-stable_mono_win64
GODOT=${GODOT:-$G/Godot_v4.8-stable_mono_win64_console.exe}
DOTNET=${DOTNET:-/mnt/c/Program Files/dotnet/dotnet.exe}
WIN=$(wslpath -w "$PWD")
# WSL may have started before .NET was installed; the Godot editor looks for it in the Windows PATH.
export PATH="$PATH:/mnt/c/Program Files/dotnet" WSLENV="${WSLENV:+$WSLENV:}PATH/l"
