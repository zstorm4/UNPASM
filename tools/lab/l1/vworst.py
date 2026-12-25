# vworst.py <master> <copy>: vertex-lit corners against retail, grouped by place: mean retail / ours, squared error share; and vl_<copy>.csv (x,y,z,nx,ny,nz, retail, ours)
import sys,glob,os,subprocess,collections,shutil
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
M,C=sys.argv[1:3]; W='we01multi01'; U='D:/unpasm-source/Instances/w3/unpasm/lmtools.exe'
d='vl/w_'+C; shutil.rmtree(d,ignore_errors=True); os.makedirs(d+'/t'); subprocess.run([U,'raw',M,d+'/raw','wld'],capture_output=True); shutil.copy(d+'/raw/%s.wld'%C,d+'/t/%s.wld'%W); shutil.rmtree(d+'/raw')
subprocess.run(['py','-I','../wld/wsplit.py',d+'/t',d+'/vol'],capture_output=True)
def faces(p):
    m=wm.load(p); a=m.a
    for x in m.mats:
        if x.lms: continue
        for c in x.cl:
            v=m.vbs[c.vb]; co=wm.VT[v['inf']][1]
            for t in wm.tris(m,c):
                yield (x.layers,)+tuple(tuple(round(f,2) for f in wm.pos(m,c.vb,i)) for i in t),[tuple(a[v['o']+i*v['st']+co:v['o']+i*v['st']+co+3]) for i in t]
S=collections.defaultdict(lambda:[0,0.0,[0,0,0],[0,0,0],[0,0,0]]); T=0; out=set()
for p in sorted(glob.glob('../a3w/work/ret/%s_v*.ape'%W)):
    D=collections.defaultdict(list)
    for k,c in faces(d+'/vol/'+os.path.basename(p)): D[k].append(c)
    for k,c in faces(p):
        if not D.get(k): continue
        o=D[k].pop(0)
        for q,r,s in zip(k[1:],c,o):
            r=r[::-1]; s=s[::-1]; e=sum((x-y)**2 for x,y in zip(r,s)); T+=e; g=S[tuple(int(v//20) for v in q)]; g[0]+=1; g[1]+=e; out.add((*q,*r,*s))
            for i in range(3): g[2][i]+=q[i]; g[3][i]+=r[i]; g[4][i]+=s[i]
shutil.rmtree(d); open('vl_%s.csv'%C,'w').write('\n'.join(','.join(map(str,o)) for o in sorted(out)))
for k,g in sorted(S.items(),key=lambda z:-z[1][1])[:int(sys.argv[3]) if len(sys.argv)>3 else 25]:
    n=g[0]; print('at (%4.0f %4.0f %4.0f) corners %3d  %4.1f%%  retail %3.0f/%3.0f/%3.0f ours %3.0f/%3.0f/%3.0f'%(*[v/n for v in g[2]],n,100*g[1]/T,*[v/n for v in g[3]],*[v/n for v in g[4]]))
