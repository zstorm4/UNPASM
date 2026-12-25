import csv,collections,sys
R=[r for r in csv.DictReader(open(sys.argv[1])) if r['map']=='-1']; V=list(csv.DictReader(open(sys.argv[2] if len(sys.argv)>2 else 'sim2/vdx.csv'))); S=collections.defaultdict(lambda:[0,0,0,0,0])
for r,v in zip(R,V):
    s=S[(v['mesh'],v['px'],v['py'],v['pz'])]; s[0]+=1
    for i,c in enumerate('RGB'): d=int(r['o'+c])-float(v['a'+c]); s[1]+=d*d; s[2+i]+=d
for k,s in sorted(S.items(),key=lambda x:-x[1][1]/x[1][0]): print('%-12s %s n %d rms %.2f mean %+.1f/%+.1f/%+.1f'%(k[0],k[1:],s[0],(s[1]/3/s[0])**.5,s[2]/s[0],s[3]/s[0],s[4]/s[0]))
