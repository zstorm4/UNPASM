# focused annealing at the frontier: rows of the next retail charts (+ partners, 1 level) shuffled inside their own
# slots (and corner turns), score = 1000*first + link (gs5's objective). usage: sa.py vol state out seconds seed
import os,sys,pickle,time,random,math; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
sys.argv=[sys.argv[0]]+sys.argv[1:]
V,ST,OUT,V_TL,SEED=sys.argv[1],sys.argv[2],sys.argv[3],float(sys.argv[4]),int(sys.argv[5])
os.environ['ALLOWLOSS']='1'
src=open('/home/user/work/we07/swarm/agentC/tools/gs5.py').read().split("o,pos,rot,E,_,info=evaluate(st,set(),True); NOLOSS")[0]
sys.argv=['gs5',V,ST,OUT,'1',str(SEED)]
exec(compile(src,'gs5','exec')); TL=float(V_TL)
random.seed(SEED)
o,pos,rot,E,_,info=evaluate(st,set(),True); BASEPLACED=set(info[1][i] for i in range(len(info[1])) if info[2][i])
chs,sets,res=info; k=o[0]; placed=set(sets[:k])
nxt=[c for c in RTORD if c not in placed][:2]
X=set().union(*nxt)|set(sets[k])
XL=set(X)
for x in list(X):
    for j in w.part[x]:
        if j in vrows: XL.add(j)
rows=[r for r in XL]
print('start',o,'rows',len(rows),flush=True)
def score(s2,chg):
    o2,pos,rot,E,comps,inf=evaluate(s2,chg,quick=True)
    return o2[0]*1000-linkbad(XL|X,E,rot,pos),o2,pos,rot,E,comps
cur=st; cs,co,_,_,_,_=score(cur,set(rows)); best=(cs,cur); t0=time.time(); it=0
T0=3.0
while time.time()-t0<TL:
    it+=1; T=T0*(1-(time.time()-t0)/TL)+0.05
    r=random.random(); x=random.choice(rows)
    if r<0.15: mv=('rot',x,random.choice((1,2)))
    else:
        same=[y for y in rows if blk[y]==blk[x] and y!=x]
        if not same: continue
        mv=('mv',x,random.choice(same),random.random()<0.5)
    s2,chg=apply(cur,mv)
    if s2 is None: continue
    sc,o2,pos,rot,E,comps=score(s2,chg)
    if sc>=cs or random.random()<math.exp((sc-cs)/T):
        if o2[0]<co[0]-0 and sc<cs-1500: continue
        cur,cs,co=s2,sc,o2; cur_E=E
        if sc>best[0]:
            best=(sc,cur); print(round(time.time()-t0),it,'best',sc,o2,flush=True)
            pickle.dump(cur,open(OUT+'_best.pkl','wb'))
print('end',best[0],it)
