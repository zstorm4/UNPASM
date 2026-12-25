import pickle,random
rows=pickle.load(open('rows.pkl','rb')); random.seed(3)
# usable: full 3x3, all channels above ambient, not saturated
U=[r for r in rows if r[3]==9 and min(r[5])>26 and max(r[5])<250]; print('usable',len(U))
def solve(A,b):
    M=[A[i][:]+list(b[i]) for i in range(3)]
    for i in range(3):
        p=max(range(i,3),key=lambda k:abs(M[k][i]))
        if abs(M[p][i])<0.02: return None
        M[i],M[p]=M[p],M[i]
        for k in range(3):
            if k!=i:
                f=M[k][i]/M[i][i]; M[k]=[a-f*c for a,c in zip(M[k],M[i])]
    return [[M[i][3+c]/M[i][i] for c in range(3)] for i in range(3)]
S=random.sample(U,min(4000,len(U))); best=[]
low=[r for r in U if sum(r[4][3:])<30]; print('little live lamp light',len(low))
def score(P,X,t=3.5):
    n=0
    for r in X:
        a,b,c=r[4][:3]; R=r[5]
        if abs(2.55+P[0][0]*a+P[1][0]*b+P[2][0]*c-R[0]-.5)<t+1 and abs(2.55+P[0][1]*a+P[1][1]*b+P[2][1]*c-R[1]-.5)<t-1 and abs(2.55+P[0][2]*a+P[1][2]*b+P[2][2]*c-R[2]-.5)<t+1: n+=1
    return n
for src in (low,U):
    T=random.sample(src,min(1500,len(src))); res=[]
    for it in range(12000):
        q=random.sample(src,3); P=solve([r[4][:3] for r in q],[[v+.5-2.55 for v in r[5]] for r in q])
        if not P or min(min(p) for p in P)<-5 or max(max(p) for p in P)>330: continue
        res.append((score(P,T[:150]),P))
    res.sort(key=lambda x:-x[0]); res=sorted(((score(P,T),P) for n,P in res[:150]),key=lambda x:-x[0])
    print(len(T),'pool'); 
    for n,P in res[:8]: print(n,'sun',[round(v,1) for v in P[0]],'h',[round(v,1) for v in P[1]],'z',[round(v,1) for v in P[2]])
