# viol.py vol: retail charts that our links contradict whatever the seed (a linked neighbour in a LATER retail chart that every possible seed would take)
import sys,pickle,collections; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); nb=fastnb.install(b)
V=int(sys.argv[1]); T=b.build(b.state); E=rep.neighbours(T)
RC=pickle.load(open('rchart_v%d.pkl'%V,'rb'))
idx={(t['mat'],t['id'][0]):i for i,t in enumerate(T) if t['vol']==V}
pos={}
for n,lab,*_ in RC:
    for m,t,s in lab: pos[(m,t)]=n
out=[]
for n,lab,*_ in RC:
    mem=[idx[(m,t)] for m,t,s in lab]
    for i in mem:
        for j in E[i]:
            if j<0 or T[j]['vol']!=V: continue
            k=pos[(T[j]['mat'],T[j]['id'][0])]
            if k<=n: continue
            if all(sum(a*c for a,c in zip(T[s]['N'],T[j]['N']))>0.9 and rep.axis(T[s]['N'])==rep.axis(T[j]['N']) for s in mem):
                out.append((n,(T[i]['mat'],T[i]['id'][0]),(T[j]['mat'],T[j]['id'][0]),k))
print(len(out)); print(out[:60])
