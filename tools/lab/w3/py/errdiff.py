# errdiff.py <world> <tag a> <tag b> [object name] : where the by-triangle lightmap error of two scored bakes differs: the worst changed triangles, and the placed objects of that name
import sys,glob,struct; sys.path.insert(0,'D:/UNPASM/duet'); import score
G='D:/unpasm-source/Output/meshwork/'; w,A,B=sys.argv[1:4]
def ld(t): return list(score.rows(glob.glob(G+'w3m/sc/%s/%s/lmv/*.lmv'%(t,w))[0]))
a,b=ld(A),ld(B); print(len(a),len(b),'%.3f %.3f'%(score.rms(a),score.rms(b)))
D=sorted(zip(a,b),key=lambda p:-abs(sum(p[1][4])-sum(p[0][4]))); tot=sum(sum(p[1][4])-sum(p[0][4]) for p in D) or 1
p0=open(G+'w2g/srcI/%s.wld'%w,'rb').read(); U=struct.unpack_from; nL=U('<H',p0,36)[0]; nO=U('<H',p0,40)[0]; o=132+nL*U('<H',p0,50)[0]; O=[]
for i in range(nO): O.append((i,p0[o:o+16].split(b'\0')[0].decode('latin1'),hex(U('<I',p0,o+16)[0]),[round(x,2) for x in U('<12f',p0,o+20)])); o+=112+U('<I',p0,o+68)[0]
for x,y in D[:25]:
	g=y[6]; print('%5.1f%% map %d  before %+.0f after %+.0f n %s c %s'%(100*(sum(y[4])-sum(x[4]))/tot,y[1],x[5],y[5],tuple(round(v,1) for v in g[:3]),tuple(round(sum(g[3+k::3])/3,1) for k in range(3))))
print('changed tris',sum(abs(sum(p[1][4])-sum(p[0][4]))>1 for p in D),'brighter',sum(p[1][5]>p[0][5]+.5 for p in D),'darker',sum(p[1][5]<p[0][5]-.5 for p in D))
if len(sys.argv)>4: print([q for q in O if q[1].lower().startswith(sys.argv[4])])
