import pickle,numpy as np,collections
cols,tgt,ptmap=pickle.load(open('reach_cols.pkl','rb')); so=pickle.load(open('solve_out.pkl','rb'))
y=tgt.reshape(-1); T0=(y**2).sum()
for key in ('B','C'):
    names,x=so[key]; g=collections.defaultdict(lambda:np.zeros_like(y)); co=collections.defaultdict(list)
    for k,c in zip(names,x):
        g[k[0]]+=cols[k].reshape(-1)*c; co[k[0]].append((k[1],k[2],round(float(c),3)))
    gain={n:(T0-((y-v)**2).sum())/T0 for n,v in g.items()}
    tops=sorted(gain,key=lambda n:-gain[n])[:12]
    print(key,'sum of individual gains %.1f%%'%(100*sum(max(0,v) for v in gain.values())))
    for n in tops: print('  %-9s %.2f%% %s'%(n,100*gain[n],[c for c in co[n] if abs(c[2])>0.05]))
