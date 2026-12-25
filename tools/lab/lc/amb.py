# amb.py <lights file (alights)>: pasm's ambient minimum from the world's lights: the LAST type-3 light with the lightmap flag 0x20
# (LightMapGen.cpp 660-667: m_fAmb = colour x 0.5 x intensity, each later one overwriting), as r,g,b levels (truncated)...
import sys,re
amb='0,0,0'
for ln in open(sys.argv[1]):
	m=re.search(r'type 3 flags (0x[0-9a-f]+) .* colour ([-\d.eE]+)/([-\d.eE]+)/([-\d.eE]+) x([-\d.eE]+)',ln)
	if m and int(m.group(1),16)&0x20: c=[float(m.group(k)) for k in (2,3,4)]; x=float(m.group(5)); amb=','.join(str(int(q*0.5*x*255+1e-3)) for q in c)
print(amb)
