#!/bin/sh
# Builds the downloads for Windows, macOS and Linux into dist/. Runs on a Mac with Apple silicon
# and needs: brew install molten-vk
set -eu
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
molten=$(brew --prefix molten-vk)
packages=${NUGET_PACKAGES:-$HOME/.nuget/packages}
work=dist/work
rm -rf dist
mkdir -p $work

for system in win-x64 osx-arm64 linux-x64; do
    out=$work/$system/Battleships
    dotnet publish src/Battleships.Game -c Release -r $system --self-contained \
        -p:DebugType=none -o "$out" -v quiet
    cp LICENSE "$out/"

    # The licences of everything that ships with the game.
    mkdir "$out/licenses"
    python3 -I - "$packages" "$out" $system <<'PY'
import glob, json, os, shutil, sys
packages, out, system = sys.argv[1:]
libraries = json.load(open("src/Battleships.Game/obj/project.assets.json"))["libraries"]
runtime = max(glob.glob(f"{packages}/microsoft.netcore.app.runtime.{system}/*"), key=os.path.getmtime)
folders = {f"{packages}/{x['path']}": name.split("/")[0]
           for name, x in libraries.items() if x["type"] == "package"}
folders[runtime] = "dotnet"
for folder, name in folders.items():
    for file in glob.glob(f"{folder}/LICENSES/*"):
        shutil.copy(file, f"{out}/licenses/")
    if name.startswith("Ahwoo."):
        name = "BRUTAL"
    for file in os.listdir(folder):
        if file.lower().startswith(("license.", "third-party-notices.", "thirdpartynotices.")):
            shutil.copy(f"{folder}/{file}", f"{out}/licenses/{name}-{file}")
PY
done

(cd $work/win-x64 && zip -qr "../../battleships-$version-windows-x64.zip" Battleships)
tar -czf "dist/battleships-$version-linux-x64.tar.gz" -C $work/linux-x64 Battleships

# MoltenVK is Vulkan for macOS. BRUTAL looks for Vulkan under the name of the usual loader.
app=$work/Battleships.app/Contents
mkdir -p $app/Resources
mv $work/osx-arm64/Battleships $app/MacOS
cp "$molten/lib/libMoltenVK.dylib" $app/MacOS/libvulkan.1.dylib
cp "$molten/LICENSE" $app/MacOS/licenses/MoltenVK-LICENSE.txt
chmod u+w $app/MacOS/libvulkan.1.dylib
cp assets/source/app-icon/icon.icns $app/Resources/
sed "s/VERSION/$version/" tools/Info.plist > $app/Info.plist
(cd $work && zip -qry "../battleships-$version-macos-arm64.zip" Battleships.app)

rm -rf $work
cd dist && shasum -a 256 battleships-* && ls -l
