p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/NvStrip.cs'
b=open(p,'rb').read();a=b'bool bNoInfo = NoCollRule && InvertRule != 0'
assert b.count(a)==1
b=b.replace(a,b'bool bNoInfo = NoCollRule && FirstUseWanted && InvertRule != 0')
i=b.index(b"				// (a list with no collision data at all: StripInvert's first order is asked too, see below)");j=b.index(b'\n',i)+1
b=b[:j]+b"				// (not in a world, where neither the first uses nor the collision data are asked for: every list would count as one without, and\n				// a data file's \"#! apetris\" lines name a material's triangles by their number and corners in the order found here)\n"+b[j:]
open(p,'wb').write(b)
