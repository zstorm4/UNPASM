import sys,random,copy,subprocess; sys.path.insert(0,'tools')
from fsim import *; from writer import write
b=Base('base/pkx.csv','base/store/we06multi06.txt')
random.seed(5); st=dict(b.state)
for key in ((2,'24'),(2,'25'),(3,'43')):
    s=copy.deepcopy(st[key]); F=s['F']; i,j=random.sample(range(len(F)),2); F.insert(j,F.pop(i))
    B=s['B']; i,j=random.sample(range(len(B)),2); B.insert(j,B.pop(i)); k=random.randrange(len(B)); B[k]=(B[k][0],random.choice((1,2)))
    st[key]=s
T=b.build(st); r,d=evaluate(b,T,(1,2,3,4)); print('sim',r)
write(b,st,'tw/store/we06multi06.txt')
print(subprocess.run(['./pk.sh','/home/user/work/we06/swarm/agent9/tw'],capture_output=True,text=True).stdout)
R=list(csv.DictReader(open('tw/pk.csv')))
E=rep.neighbours(T); 
for v in (2,):
    ch=rep.charts(T,E,v); pk=pack(T,ch,v)
    sim={}
    for (C,Mn,au,av,x,bb) in pk:
        for i in C:
            t=T[i]; sim[i]=[(t['P'][3*c+au]-Mn[au])/L+x+0.5 for c in range(3)]
    vi=[i for i,t in enumerate(T) if t['vol']==v]; Rv=[r for r in R if r['vol']==str(v)]
    for i,r in zip(vi,Rv):
        su=sim[i]; lu=[float(r['u0']),float(r['u1']),float(r['u2'])]
        if max(abs(a-c) for a,c in zip(su,lu))>0.01: print(i,T[i]['mat'],T[i]['id'],r['material'],r['triangle'],r['back'],r['chart'],su,lu)
