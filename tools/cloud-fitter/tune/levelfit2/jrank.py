# jrank.py <mats0> <H0 npz> <final data file> <out prefix> <N,N,..>: express the final file's lamp changes in the first linearisation's
# parameters, rank lamps by their own forecast gain there, and write sols that keep the top N lamps' changes (others back to the original line)
import sys,pickle,numpy as np
Z=pickle.load(open(sys.argv[1],'rb')); z=np.load(sys.argv[2]); H=z['H']; g=z['g']; labels=Z['labels']; info=Z['info']
A={l.split(' ')[0]:l.split(' ') for l in open('/home/user/src/data/Worlds/we02multi02.txt').read().split('\n')[1:] if l.strip() and not l.startswith('#')}
B={l.split(' ')[0]:l.split(' ') for l in open(sys.argv[3]).read().split('\n')[1:] if l.strip() and not l.startswith('#')}
x=np.zeros(len(labels))
for k,(n,t,c) in enumerate(labels):
    a=A[n]; b=B[n]; st=info[n]['st']
    if t=='s': x[k]=float(b[9+c])*float(b[12])/(float(a[9+c])*float(a[12]))-1
    elif t=='r': x[k]=(float(b[8])/float(a[8])-1)/0.1
    else: i={'x':2,'y':3,'z':4}[t]; x[k]=(float(b[i])-float(a[i]))/st
gain={}
for n in set(l[0] for l in labels):
    m=np.array([l[0]==n for l in labels]); xn=np.where(m,x,0); gain[n]=-(0.5*xn@H@xn-g@xn)
rank=sorted(gain,key=lambda n:-gain[n])
print('top 30 by own gain (first linearisation):',' '.join('%s(%.4f)'%(n,gain[n]) for n in rank[:30]))
print('lamps changed',sum(1 for n in gain if abs(gain[n])>1e-9),'; own-gain sum %.4f, joint %.4f'%(sum(gain.values()),-(0.5*x@H@x-g@x)))
pickle.dump(dict(rank=rank,gain=gain),open(sys.argv[4]+'.rank','wb'))
