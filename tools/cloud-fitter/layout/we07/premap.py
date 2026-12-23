# base row -> pre-order (vol, material, triangle) and corner rotation offset (base corners = pre corners rotated by off)
import csv,pickle,collections
D='/home/user/work/we07/swarm/agentC/'
ks=['x0','y0','z0','x1','y1','z1','x2','y2','z2']
def cs(r): return [tuple(r[k] for k in ks[3*c:3*c+3]) for c in range(3)]
pre=collections.defaultdict(list)
for r in csv.DictReader(open(D+'noord/sim.csv')):
    c=cs(r); m=min(range(3),key=lambda k:c[k]); key=tuple(c[(m+k)%3] for k in range(3))
    pre[key].append((int(r['vol']),int(r['material']),int(r['triangle']),c))
out={}; offs=collections.Counter(); amb=0
for r in csv.DictReader(open(D+'base/sim.csv')):
    c=cs(r); m=min(range(3),key=lambda k:c[k]); key=tuple(c[(m+k)%3] for k in range(3))
    L=pre[key]
    if len(L)!=1: amb+=1
    if not L: continue
    v,mt,t,pc=L[0]
    off=[o for o in range(3) if [pc[(q+o)%3] for q in range(3)]==c][0]
    offs[off]+=1; out[int(r['i'])]=(v,mt,t,off)
print('mapped',len(out),'ambiguous',amb,'offsets',offs)
pickle.dump(out,open(D+'premap.pkl','wb'))
