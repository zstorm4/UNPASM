# artcmp.py : malpha.tsv's textures with a fitted alpha beside the art's top-left alpha (read to compare only) -> malpha_art.tsv
import artalpha_lib as A, collections
c=collections.Counter(); o=open('malpha_art.tsv','w')
for l in open('malpha.tsv').read().split('\n')[1:]:
	f=l.split('\t')
	if len(f)<7: continue
	t,our,step,b,fx,br,w=f; lo,hi=map(int,b.split('-')); arts=A.alphas(t); fitted=int(fx)>int(br); inn=[a for a in arts if isinstance(a,int)]
	if not arts: v='no art file'
	elif not inn: v='art has no alpha'
	elif any(lo<=a<=hi for a in inn): v='agrees'
	else: v='DISAGREES by %d'%min(min(abs(a-lo),abs(a-hi)) for a in inn)
	if fitted: c[v.split(' by')[0]]+=1; print('%-12s ours %s fit %s art %s %s | fixed %s broken %s | %s'%(t,our,b,arts,v,fx,br,w[:110]))
	else: c['unfitted: '+('art = ours' if int(our) in inn else 'art in the free range' if v=='agrees' else v.split(' by')[0])]+=1
	o.write('\t'.join([t,our,step,b,','.join(map(str,arts)),v,fx,br,w])+'\n')
print(c)
