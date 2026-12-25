import os,difflib,sys
M='D:/unpasm-source/Output/meshwork/'
rd=lambda p:[l.rstrip() for l in open(p,encoding='latin1').read().replace('\r','').split('\n')]
root=lambda p:next((r for r in (M+p+'/src/src',M+p+'/src',M+p) if os.path.isdir(r+'/lmtools') or os.path.isdir(r+'/core')),None)
P=['w3m/src','w3m/srcs','w4n/srcs','w5c/srcm','w5c/srcw','w7/srcw5','w7/srcw6','w7/srcw7']; R={p:root(p) for p in P}; print({p:(r or 'NONE').replace(M,'') for p,r in R.items()})
for f in ('lmtools/WalkJoin.cs','lmtools/JointOrder.cs','lmtools/LightPack.cs','lmtools/Program.cs','lmtools/WorldKeys.cs','lmtools/WalkMaker.cs','core/KindOrder.cs','core/NvStrip.cs'):
    V={p:rd(R[p]+'/'+f) for p in P if R[p] and os.path.exists(R[p]+'/'+f)}; V['main']=rd(M+'w1/tools/main/src/'+f); print(f,{p:len(v) for p,v in V.items()})
    for a in V:
        print('   %-9s lines not in:'%a,' '.join('%s:%d'%(c,sum(1 for l in difflib.ndiff([],[]) ) if 0 else sum(1 for t in difflib.SequenceMatcher(None,V[a],V[c],autojunk=False).get_opcodes() if t[0] in('replace','delete') for _ in range(t[1],t[2]))) for c in V if c!=a))
