# kick.py <lane> <minutes> <sec each> <starts,...>: large kicks (2 to 5 items of the hard area moved within their limits), then a short annealing; the best kept in x/kick...
import sys,random,subprocess,time,os,re,shutil
sys.path.insert(0,'py')
W='D:/unpasm-source/Output/meshwork/w7/'; os.chdir(W); lane,mins,sec=int(sys.argv[1]),float(sys.argv[2]),sys.argv[3]; st=sys.argv[4].split(',')
os.makedirs('x/kick',exist_ok=True); R=random.Random(lane*7919+int(time.time())); end=time.time()+60*mins; n=0
S=[x for x in open('x/k13.txt').read().split('\nL\t') if x.startswith('9.5.0')][0]; ix=[l for l in S.split('\n') if l.startswith('ix\t') and ':' in l][0][3:].split(); c={}
for z in ix: c[z.split(':')[0]]=c.get(z.split(':')[0],0)+1
def rd(f): return [l.split()[0] for l in open(f)]
def cost(o): 
    m=re.findall(r'best ([\d.]+) after',o); return float(m[-1]) if m else 1e9
def wins(i,o):
    t=subprocess.run([W+'lab7/run3.exe','win','x/k13.txt','9.5.0',i,o],capture_output=True,text=True).stdout
    m=re.search(r'at (\d+) can be (\d+)\.\.(\d+)',t); return tuple(map(int,m.groups())) if m else None
best={s:None for s in st}
while time.time()<end and not os.path.exists('x/kick/ZERO'):
    n+=1; f=R.choice(st); L=rd(f); log=[]
    tmp='x/kick/k%d.txt'%lane; k=R.randint(2,5)
    for _ in range(k):
        pl=[];p=0
        for x in L:
            if x in c: pl.append((p,x)); p+=c[x]
        ar=[x for q,x in pl if 114<=q<=275]; it=R.choice(ar)
        open(tmp,'w').write(''.join(x+'\t0\n' for x in L)); w=wins(it,tmp)
        if not w: continue
        a,b=max(w[1],110),min(w[2],290)
        if a>=b: continue
        to=R.randint(a,b); cand=[x for q,x in pl if q<=to and x!=it]; ref=cand[-1]; L.remove(it); L.insert(L.index(ref)+1,it); log.append('%s:%d>%d'%(it,w[0],to))
    open(tmp,'w').write(''.join(x+'\t0\n' for x in L)); out='x/kick/o%d.txt'%lane
    if os.path.exists(out): os.remove(out)
    h=R.choice(['0.5','1','1.5','2'])
    t=subprocess.run([W+'lab7/run3.exe','fitd','x/k13.txt','9.5.0',tmp,str(R.randint(1,99999)),sec,h,out],capture_output=True,text=True).stdout; co=cost(t)
    open('x/kick/log%d'%lane,'a').write('%d %s heat %s %s: %s\n'%(n,f,h,' '.join(log),co))
    if co<=14 and os.path.exists(out):
        g='x/kick/%06d_%d_%d.txt'%(int(co*100),lane,n); shutil.copy(out,g)
        if co<10 or (co<=13.5 and R.random()<.5): st.append(g); st=sorted(set(st),key=lambda s:(0,s) if 'kick' in s else (1,s))[:8] if len(st)>8 else st
        if co==0: shutil.copy(out,'x/kick/ZERO')
