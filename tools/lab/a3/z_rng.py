import sys, struct; sys.argv.append(sys.argv[1]); 
src = open('py/artdiff.py').read().replace('\nmain()\n', '\n'); exec(src)
SZ = sizes(sys.argv[1])
for i,(nm,sk,M,V,I) in enumerate(rd(sys.argv[1])):
	for j,m in enumerate(M):
		f,n=struct.unpack_from('<2I',m,1524); a=I[f:f+n]; print(i,j,n//3,'verts',min(a),max(a),len(set(a)), a[:12])
