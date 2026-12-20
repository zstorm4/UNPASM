from h import *
def diag(st,mat='44',v=3):
    T=b.build(st); E=rep.neighbours(T)
    idx=[i for i,t in enumerate(T) if t['vol']==v and t['mat']==mat]
    for i in idx:
        t=T[i]
        print(i,'%s:%d%s'%lab(t),'N',[round(x,2) for x in t['N']],'E',['%s:%d%s'%lab(T[j]) if j>=0 else '-' for j in E[i]])
if __name__=='__main__':
    st=base_state()
    s=copy.deepcopy(st[(3,'44')]); 
    diag(st)
