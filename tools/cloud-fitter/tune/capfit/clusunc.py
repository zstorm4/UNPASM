import pickle,numpy as np
out=pickle.load(open('clus_e.pkl','rb')); E=np.load('E.npy'); EU=np.load('EU.npy')
rows=pickle.load(open('rows33.pkl','rb'))
O=np.array([s['o'] for r in rows for s in r['S']]); U=np.array([s['u'] for r in rows for s in r['S']]); C=O-U
bias=np.zeros((256,3))
for c in range(3):
    for lv in range(0,256,8):
        s=(U[:,c]>=lv)&(U[:,c]<lv+8)
        if s.sum()>20: bias[lv:lv+8,c]=C[s,c].mean()
EUd=EU+np.stack([bias[np.clip(U[:,c].astype(int),0,255),c] for c in range(3)],1)
for k,o in enumerate(out):
    l=o['idx']; print('K%d err %.1f%%  rms compressed %.2f  rms uncompressed(debiased) %.2f  mean unc-deb %s'%(k,100*o['share'],np.sqrt((E[l]**2).mean()),np.sqrt((EUd[l]**2).mean()),EUd[l].mean(0).round(1)))
