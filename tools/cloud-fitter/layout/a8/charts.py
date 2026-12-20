import csv,collections,sys
R=list(csv.DictReader(open(sys.argv[1])))
for vol in sys.argv[2].split(','):
    rs=[r for r in R if r['vol']==vol]
    ch=collections.OrderedDict()
    for r in rs: ch.setdefault(r['chart'],[]).append(r)
    n=0;ntri=0
    for c,l in ch.items():
        offs=set(); bad=0
        for r in l:
            ok=all(abs(float(r['m'+k])-float(r[k]))<0.5 for k in ('u0','v0','u1','v1','u2','v2'))
            if not ok: bad+=1
            offs.add((round(float(r['mu0'])-float(r['u0']),2),round(float(r['mv0'])-float(r['v0']),2)))
        us=[float(r[k]) for r in l for k in ('u0','u1','u2')]; vs=[float(r[k]) for r in l for k in ('v0','v1','v2')]
        if bad:
            n+=1; ntri+=bad
            if n<=int(sys.argv[3]): print(vol,'chart',c,'mat',l[0]['segment']+'.'+l[0]['material'],'tris',[r['triangle']+('b' if r['back']!='0' else '') for r in l],'box %.1f-%.1f x %.1f-%.1f'%(min(us),max(us),min(vs),max(vs)),'shift',offs, 'bad',bad)
    print('vol',vol,'charts off',n,'of',len(ch),'tris',ntri)
