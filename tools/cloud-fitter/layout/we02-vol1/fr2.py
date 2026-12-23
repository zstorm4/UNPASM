# fr2.py vol state.pkl.. : skyline placement now vs retail spot, for the retail groups not yet formed (by min tri index)
import sys,os,pickle; sys.path.insert(0,'tools')
sys.argv=[sys.argv[0],sys.argv[1],'/dev/null','0']+sys.argv[2:]
exec(open('tools/cons.py').read().split('cur,d,T=sc(st)')[0])
cur,d,T=sc(st); f,ch,per=d[V]; print('cur',cur)
Top=np.zeros(W,dtype=np.int64)
for k in range(f):
    w,h=box(T,ch[k]); m=swv(Top,w).max(1); x=int(np.argmin(m)); Top[x:x+w]=int(m[x])+h
taken=set(i for k in range(f) for i in ch[k]); tl=set(lab(T,i) for i in taken)
li={lab(T,i):i for i,t in enumerate(T) if t['vol']==V}
n=0
for g in S:
    gl=frozenset((vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in g['g'])
    if gl&tl: continue
    mem=[li[x] for x in gl if x in li]
    w,h=box(T,sorted(mem)); m=swv(Top,w).max(1); x=int(np.argmin(m)); y=int(m[x])
    print('ret',g['U'],g['V'],w,h,'sky',x,y,g['ph'],' '.join(sorted('%s:%d%s'%(a,b_,'b' if c else '') for a,b_,c in gl))[:80])
    n+=1
    if n>12: break
print('Top min',Top.min(),'argmin',int(np.argmin(Top)))
