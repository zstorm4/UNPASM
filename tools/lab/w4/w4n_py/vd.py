# vd.py <vertdiff output>: the vertices paired by place and normal, what differs in each pair, alike ones once
import sys,re,collections
g=collections.defaultdict(lambda:([],[])); vb=0; vol=0
for l in open(sys.argv[1]):
	if l.startswith('VB'):
		if l.startswith('VB 0'): vol+=1
		vb=l.split()[1]; print('mesh',vol,l.strip()); continue
	m=re.match(r'\s+(first |second) (\d+)x (.*)',l)
	if not m: continue
	d=dict(re.findall(r'(\w+)=(\([^)]*\)|\S*)',m[3])); g[(vol,vb,d['Pos'])][0 if m[1]=='first ' else 1].extend([d]*int(m[2]))
C=collections.Counter()
for (vol,vb,p),(a,b) in g.items():
	b=list(b)
	for x in a:
		if not b: C[(vol,vb,p,'only retail')]+=1; continue
		y=min(b,key=lambda y:sum(x[k]!=y[k] for k in x)); b.remove(y); C[(vol,vb,p,' '.join('%s %s>%s'%(k,x[k].split('/0/')[0],y[k].split('/0/')[0]) for k in x if x[k]!=y[k] and not k.startswith('LM')) or 'LM only '+x['LMU']+'>'+y['LMU'])]+=1
	for y in b: C[(vol,vb,p,'only ours U '+y['U'].split('/0/')[0]+' V '+y['V'].split('/0/')[0]+' n '+y['Norm']+' argb '+y['ARGB'])]+=1
for k,n in sorted(C.items()): print(n,*k)
