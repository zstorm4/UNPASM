p='D:/unpasm-source/Output/meshwork/wld/a3_NOTES.md';s=open(p,encoding='utf-8').read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a[:50]);s=s.replace(a,b)
i=s.index("- Journey 1: the kinds' order takes");j=s.index("- The volume keys give more")
s=s[:i]+"""- **The kinds' order alone costs no chart in any world** (b24, `lp_d4.txt`, lmpack): 52 worlds the same, six better (Research 2 +377, Station 2 +130, Coliseum
  1-4 +7 +4 +7 +4). An earlier build lost 502 triangles in Journey 1: two kinds that differ only in their collision setting compile to one material, which
  stands where the first was made and says of the other only that it came later. Fixed (b8d3ed9). The table above is from before that fix (b11).
"""+s[j:]
r("Before that: Journey 1, the 100 IDs left, ties settled by the volume keys.","Before that: the 100 IDs left (62 of them Station 2), ties settled by the volume keys.")
r("commit 3a2ed1b, build `a3w\\b13`","commit b8d3ed9, build `a3w\\b24`; the recover fix alone: branch `mesh-a3w-recover`, c4cccaf, build `a3w\\b22`")
r("a new\n  switch that can move","a new\n  switch that can move")
s+="""- **Check**: all 58 worlds written, all 116 files (.wld and .aid) byte-equal to the deployed lmtools' (`rec\\dep` against `rec\\final`, build b21; the clean branch's b22
  rebuilt on 5 worlds, equal). Object meshes: 4 decompiled again, equal to bm36's; not run on the rest.
"""
open(p,'w',encoding='utf-8',newline='\n').write(s)
