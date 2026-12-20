import numpy as np,pickle,sys
from scipy.spatial import cKDTree
rows=pickle.load(open('rows33.pkl','rb'))
pts=np.load('pts.npy');E=np.load('E.npy');N=np.load('N.npy');TI=np.load('TI.npy');S2=np.load('S2.npy');S4=np.load('S4.npy')
e2=(E**2).sum(1); tot=e2.sum(); s4=(S4**2).sum(1)
print('total smooth4 energy share %.1f%%, smooth2 %.1f%%'%(100*s4.sum()/tot,100*(S2**2).sum()/tot))
tree=cKDTree(pts); R=float(sys.argv[1]) if len(sys.argv)>1 else 30
key=s4 if (len(sys.argv)>2 and sys.argv[2]=='s4') else e2
loc=np.array([key[l].sum() for l in tree.query_ball_point(pts,R)])
used=np.zeros(len(pts),bool); out=[]
for i in np.argsort(-loc):
    if len(out)>=10: break
    if used[i]: continue
    l=np.array(tree.query_ball_point(pts[i],R)); l=l[~used[l]]
    if key[l].sum()<0.3*loc[i]: continue
    used[l]=True; tris=sorted(set(TI[l]))
    nm=(N[l]*e2[l,None]).sum(0); nm/=np.linalg.norm(nm)
    out.append(dict(share=e2[l].sum()/tot,s4=s4[l].sum()/tot,s2=(S2[l]**2).sum()/tot,c=pts[i],nt=len(tris),small=sum(rows[t]['area']<1 for t in tris),
       mean=E[l].mean(0),rms=np.sqrt((E[l]**2).mean(0)),n=nm,maps=sorted(set(rows[t]['b'] for t in tris)),tris=tris,idx=l))
out.sort(key=lambda o:-o['share'])
for k,o in enumerate(out):
    worst=sorted(o['tris'],key=lambda t:-rows[t]['e'].sum())[:4]
    print('K%d err %.1f%% (smooth4 %.1f%%, smooth2 %.1f%%) at (%.0f,%.0f,%.0f) n %s tris %d (<1tx %d) maps %s mean %s rms %s worst %s'%(k,100*o['share'],100*o['s4'],100*o['s2'],*o['c'],o['n'].round(2),o['nt'],o['small'],o['maps'],o['mean'].round(1),o['rms'].round(1),[int(w) for w in worst]))
print('top10 err %.1f%%, of which smooth4 %.1f%%'%(100*sum(o['share'] for o in out),100*sum(o['s4'] for o in out)))
pickle.dump(out,open('clus_%s.pkl'%('s4' if key is s4 else 'e'),'wb'))
