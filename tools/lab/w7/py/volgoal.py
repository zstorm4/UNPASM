# volgoal.py <full dump> <laid-out .wld> <vol> <retail volume .ape> <reciprocal's steps off 1/n> : a volume's own average as a goal for the fitter: the sum before this material, its pieces by item, what comes after
import sys,struct; sys.path[:0]=['D:/unpasm-source/Output/meshwork/w5/py']; import wldsrc
from ctypes import c_float
d,f,v,r,RD=sys.argv[1:6]; RD=int(RD); s=[z for z in wldsrc.load(f) if z.name.startswith('vol%02d'%int(v))][0]; W=struct.unpack_from('<3f',open(r,'rb').read(),184); F=lambda x:struct.unpack('<f',struct.pack('<f',x))[0]
V=[x for x in open(d).read().split('vol\t') if x.startswith(v+'\t')][0].split('\n'); D=[(int(t[3]),int(t[4]),tuple(F(float(z)) for z in t[7].split())) for t in (l.split('\t') for l in V) if t[0]=='t' and t[1]==v and t[3]!='-1']
M=[[tuple(x for i in s.ix[m.first+3*n:m.first+3*n+3] for x in struct.unpack('<3f',s.pos[i])) for n in range(m.num//3)] for m in s.mats]; k=[i for i,m in enumerate(M) if m==[x[2] for x in D]]; assert len(k)==1 and not any(x[1] for x in D),(k,len(D)); k=k[0]
S=[0.0]*3; n=sum(map(len,M))*3
for m in M[:k]:
    for t in m:
        for a in range(9): S[a%3]=c_float(S[a%3]+t[a]).value
mu=struct.unpack('<f',struct.pack('<i',struct.unpack('<i',struct.pack('<f',1.0/n))[0]+RD))[0]; g=lambda x:repr(float(x)); print('vgoal\t%s\t%s\t%s\t%s'%(v,'\t'.join(map(g,W)),g(mu),'\t'.join(map(g,S)))); B={}
for i,_,t in D: B.setdefault(i,[]).extend(t)
for i,t in B.items(): print('f\t0\t%d\t%s'%(i,' '.join(map(g,t))))
print('s\t'+' '.join(g(x) for m in M[k+1:] for t in m for x in t))
