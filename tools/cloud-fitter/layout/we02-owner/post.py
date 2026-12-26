# post.py: pasm's post-process (GrowData 9, BlurFilter 3x3 over non-zero, floor 16) on a window of map 1, from the sim's raw texels
import sys, math, re
sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
X0,X1,Y0,Y1=560,680,500,570
def load_ld(fn,tex='0012multi02'):
    raw={}
    for line in open(fn):
        if not line.startswith(tex): continue
        t=line.split(); x=int(t[1]); y=int(t[2])
        if not (X0<=x<X1 and Y0<=y<Y1): continue
        s=[0.0,0.0,0.0]; per={}
        for it in t[6:]:
            j,v=it.split(':'); c=[float(a) for a in v.split('/')]; per[j]=c
            for k in range(3): s[k]+=c[k]
        raw[(x,y)]=(s,per)
    return raw
def texel(s):
    r,g,b=[(a+2.55)/255 for a in s]; m=math.sqrt(r*r+g*g+b*b)
    if m>2: k=2/m; r*=k; g*=k; b*=k
    return [int(max(0,min(1,a))*255) for a in (r,g,b)]
def post(T):
    W=X1-X0; H=Y1-Y0
    img=[[T.get((X0+i,Y0+j),[0,0,0]) for i in range(W)] for j in range(H)]
    for it in range(9):
        old=[[p[:] for p in row] for row in img]
        for i in range(W):
            for j in range(H):
                if old[j][i]==[0,0,0]:
                    for (a,b) in ((i-1,j),(i+1,j),(i,j-1),(i,j+1)):
                        if 0<=a<W and 0<=b<H and old[b][a]!=[0,0,0]: img[j][i]=old[b][a][:]; break
    old=[[p[:] for p in row] for row in img]; mult=[1/n for n in range(1,10)]
    for j in range(H):
        for i in range(W):
            if old[j][i]==[0,0,0]: continue
            s=[0,0,0]; n=0
            for dj in (-1,0,1):
                for di in (-1,0,1):
                    a=min(W-1,max(0,i+di)); b=min(H-1,max(0,j+dj)); q=old[b][a]
                    if q!=[0,0,0]: n+=1; s=[s[k]+q[k] for k in range(3)]
            img[j][i]=[max(16,int(s[k]*mult[n-1])) for k in range(3)]
    for j in range(H):
        for i in range(W):
            if img[j][i]==[0,0,0]: img[j][i]=[16,16,16]
    return {(X0+i,Y0+j):img[j][i] for i in range(W) for j in range(H)}
