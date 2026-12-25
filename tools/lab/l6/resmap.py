import csv,sys,collections
R=[r for r in csv.DictReader(open(sys.argv[1]))]; sg=1
G=collections.defaultdict(lambda:[0,0,0,0,0,0]); 
B=[]
for r in R:
    d=[int(r['r'+c])-int(r['o'+c]) for c in 'RGB']; k=(int(float(r['px'])//40)*40,int(float(r['py'])//40)*40,int(float(r['pz'])//40)*40)
    if float(r['loss'])>0:
        g=G[k]; g[0]+=1; g[5]+=float(r['loss'])
        for c in range(3): g[1+c]+=d[c]
        if d[1]<0: g[4]+=1
print('cells %d'%len(G)); T=sum(g[5] for g in G.values())
for k,g in sorted(G.items(),key=lambda x:-x[1][5])[:45]: print(k,'n',g[0],'missing R/G/B %.0f/%.0f/%.0f'%tuple(g[1+c]/g[0] for c in range(3)),'too bright',g[4],'share %.1f%%'%(100*g[5]/T))
