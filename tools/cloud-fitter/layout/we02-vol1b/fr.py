# fr.py vol state.pkl.. : frontier diag: our charts f-2..f+3 and the retail groups whose box the skyline puts at their spot
import sys,os,pickle; sys.path.insert(0,'tools')
sys.argv=[sys.argv[0],sys.argv[1],'/dev/null','0']+sys.argv[2:]
exec(open('tools/cons.py').read().split('cur,d,T=sc(st)')[0])
cur,d,T=sc(st); f,ch,per=d[V]; print('cur',cur)
L_=lambda i:'%s:%d%s'%(T[i]['mat'],T[i]['id'][0],'b' if T[i]['id'][1] else '')
for k in range(max(0,f-2),min(len(ch),f+4)): print(k,per[k],' '.join(L_(i) for i in ch[k][:20]))
Top=np.zeros(W,dtype=np.int64)
for k in range(f):
    w,h=box(T,ch[k]); m=swv(Top,w).max(1); x=int(np.argmin(m)); Top[x:x+w]=int(m[x])+h
taken=set(i for k in range(f) for i in ch[k]); tl=set(lab(T,i) for i in taken)
li={lab(T,i):i for i,t in enumerate(T) if t['vol']==V}
for g in G:
    if g['lab']&tl: continue
    mem=[li[x] for x in g['lab'] if x in li]
    w,h=box(T,sorted(mem)); m=swv(Top,w).max(1); x=int(np.argmin(m)); y=int(m[x])
    if g['ph'] or (x==g['U'] and y==g['V']): print('cand',g['ph'],' '.join(sorted('%s:%d%s'%(a,b_,'b' if c else '') for a,b_,c in g['lab'])))
