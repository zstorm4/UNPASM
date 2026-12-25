cd /d/unpasm-source/Output/meshwork/w7/lab7
sed 's/static int Main( string\[\] asArgs )/internal static int MainOld( string[] asArgs )/' ../srcw7/lmtools/Program.cs > Program_.cs
L=$(ls ../srcw7/lmtools/*.cs | grep -v /Program.cs)
MSYS2_ARG_CONV_EXCL='*' /c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /optimize+ /unsafe /platform:x64 /target:exe /nowarn:0675,0162,0168,0219,0649,0169 /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /define:LMTOOLS /main:Unpasm.Lab /out:lab.exe $(ls ../srcw7/core/*.cs | tr / '\\') $(echo $L | tr / '\\') Program_.cs Lab.cs Decode.cs $(ls X*.cs 2>/dev/null) | grep -v "^$" | head -20
