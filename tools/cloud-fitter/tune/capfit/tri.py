import pickle,sys,numpy as np
rows=pickle.load(open('rows33.pkl','rb')); tot=sum(r['e'].sum() for r in rows)
for t in map(int,sys.argv[1:]):
    r=rows[t]
    print('tri %d map %d area %.2f width %.2f share %.2f%% n %s P %s'%(t,r['b'],r['area'],r['width'],100*r['e'].sum()/tot,r['n'].round(2),r['P'].round(1).tolist()))
    for s in r['S']: print('   ret',s['r'].round(0),'ours',s['o'].round(0),'unc',s['u'].round(0),'texels',[(y,x) for y,x,w in s['tb'] if w>0.05])
