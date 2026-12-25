import sys,random,pickle; sys.path.insert(0,'.'); from lib6 import *
na,nb,W,H,I=lmv('sim/inst.lmv'); print(na,nb,W,H)
ns=raw('sky/raw_ns.csv'); h0=raw('sim/raw_h.csv'); z0=raw('sim/raw_z.csv'); n0=raw('sim/raw_ns.csv')
sun=[.8862*.382133,.8725*.382133,.382133]
D={}
for a,h,z,n in zip(ns,h0,z0,n0):
    if a[3]<0: continue
    v=a[4]; S=v[5]/(sun[2]*255); hh=(h[4][5]-n[4][5])/255; zz=(z[4][5]-n[4][5])/255
    lamp=[n[4][c]+n[4][12+c]+n[4][3+c]-v[3+c] for c in range(3)] # live lamps (with lmfit002)
    D[(a[0]-na,a[1],a[2])]=(S,hh,zz,lamp,a[3])
rows=[]
for (m,x,y),d in D.items():
    s=[0]*6;c=0
    for dy in(-1,0,1):
        for dx in(-1,0,1):
            q=D.get((m,x+dx,y+dy))
            if q: c+=1; s[0]+=q[0];s[1]+=q[1];s[2]+=q[2]; s[3]+=q[3][0]; s[4]+=q[3][1]; s[5]+=q[3][2]
    k=(y*W[m]+x)*3; r=I[m][k:k+3]; o=I[na+m][k:k+3]
    rows.append((m,x,y,c,[t/c for t in s],tuple(r),tuple(o),d[4]))
pickle.dump(rows,open('rows.pkl','wb')); print(len(rows))
