cd /d/unpasm-source/Output/meshwork/L1/cs6; py - <<'P'
s=open('sim10b.cs',encoding='utf-8-sig').read().replace('\r\n','\n')
k="		if( bBounce ) {\n			var all = Texels2"; assert s.count(k)==1
s=s.replace(k,"		if( Environment.GetEnvironmentVariable( \"L6MODE\" ) != null ) { LmvPath = a[1]; L6Main( Environment.GetEnvironmentVariable( \"L6MODE\" ), sLtFile, nTri0, amb ); return 0; }\n"+k)
i=s.rstrip().rfind('}'); s=s[:i]+open('l6.inc').read()+"}\n"
open('simv.cs','w',encoding='utf-8').write(s)
P
/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe -nologo -optimize -unsafe -platform:x64 -out:simv.exe simv.cs IntelSse.cs 2>&1 | grep -v "warning" | grep -i error
