# ogreedy.py vol mat out.pkl init.pkl...: one-sided material built chart by chart in retail order (rchart_v<vol>.pkl): for each
# chart, the seed (first member), member order and members' corner forms (0/3/4) chosen so the volume's chart prefix grows.
import sys,copy,itertools,pickle
V,M,out=sys.argv[1],sys.argv[2],sys.argv[3]
sys.argv=[sys.argv[0],V,M,'0','0']+sys.argv[4:]
sys.path.insert(0,'tools'); import osearch as O
V=int(V); RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
blocks=[[t for (m,t,sd) in l if m==M] for n,l,*_ in RC if any(x[0]==M for x in l)]
blocks=[bl for bl in blocks if bl]
cur=copy.deepcopy(O.st0[(V,M)]); cur.setdefault('form',{})
def mk(blocks,form):
    s=copy.deepcopy(cur); s['F']=[t for bl in blocks for t in bl]; s['form']=dict(form); return s
def sc(s):
    st=dict(O.st0); st[(V,M)]=s; return O.score(st)
form=dict(cur['form']); best=sc(mk(blocks,form)); print('init',best,flush=True)
start=best[0]
for q in range(len(blocks)):
    bl=blocks[q]; cand=None
    perms=list(itertools.permutations(bl)) if len(bl)<=4 else [tuple([x]+[y for y in bl if y!=x]) for x in bl]
    for p in perms:
        for fm in itertools.product((0,3,4),repeat=min(len(bl),4)):
            f=dict(form)
            for t,x in zip(p,fm):
                if x: f[t]=x
                else: f.pop(t,None)
            B=list(blocks); B[q]=list(p); r=sc(mk(B,f))
            if cand is None or r>cand[0]: cand=(r,B,f)
            if r[0]>best[0]: break
        if cand[0][0]>best[0]: break
    if cand[0]>=best: best,blocks,form=cand
    print('block',q,bl,'->',best,flush=True)
s=mk(blocks,form); print('END',best,s); pickle.dump({(V,M):s},open(out,'wb'))
