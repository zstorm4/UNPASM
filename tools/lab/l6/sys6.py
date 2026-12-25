import csv,sys,collections,math
R=[r for r in csv.DictReader(open(sys.argv[1])) if r['map']!='-1']; cell=float(sys.argv[2]) if len(sys.argv)>2 else 50
G=collections.defaultdict(list)
for r in R:
    if int(r['rG'])<=22 and int(r['oG'])<=22: continue
    if int(r['rG'])>=250 and int(r['oG'])>=250: continue
    n=(float(r['nx']),float(r['ny']),float(r['nz'])); a=max(range(3),key=lambda i:abs(n[i])); nd='xyz'[a]+('+' if n[a]>0 else '-')
    G[(nd,)+tuple(int(float(r['p'+c])//cell*cell) for c in 'xyz')].append([int(r['o'+c])-int(r['r'+c]) for c in 'RGB'])
o=[]
for k,v in G.items():
    if len(v)<8: continue
    m=[sum(x[c] for x in v)/len(v) for c in range(3)]; md=sorted(x[1] for x in v)[len(v)//2]; sd=math.sqrt(sum((x[1]-m[1])**2 for x in v)/len(v))+.7; o.append((abs(m[1])*len(v)**.5/sd*1,k,len(v),m,md))
o.sort(reverse=True); print('cells',len(o))
for s,k,n,m,md in o[:int(sys.argv[3]) if len(sys.argv)>3 else 40]: print('%5.1f %s n %3d ours-retail R/G/B %+.1f/%+.1f/%+.1f median G %+d'%(s,k,n,*m,md))
