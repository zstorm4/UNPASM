# bis.sh <commit> : that commit's we10 / we14 / we02 against the deployed tool's
cd /d/unpasm-source/Output/meshwork/a3w; git -C bis reset -q --hard; git -C bis checkout -q $1 || exit 125
sed -i "s/CollOnlyPlace = true/CollOnlyPlace = false/;s/CollOnlyPacketOrder = true/CollOnlyPacketOrder = false/" bis/src/core/Decompile.cs
powershell -ExecutionPolicy Bypass -File bis/src/build.ps1 -OutDir "D:\\unpasm-source\\Output\\meshwork\\a3w\\bisb" >/dev/null 2>&1 || { echo "$1 build failed"; exit 125; }
for f in standins pasmlayout blenderlayout lmpass lmtexel; do cp -p b13/$f.csv bisb/; done; mkdir -p rec/bis
UNPASM_STORE='D:\unpasm-source\Code\unpasm\Recovered' ./bisb/lmtools.exe worlds /d/unpasm-source/Original_Sources/retailxbox.mst rec/bis we10multi10 we02multi02 --recover > /dev/null 2>&1
for w in we10multi10 we02multi02; do echo "$(git -C bis log -1 --format=%h) $w $(cmp -l rec/bis/$w.wld rec/dep/$w.wld | wc -l) bytes"; done
