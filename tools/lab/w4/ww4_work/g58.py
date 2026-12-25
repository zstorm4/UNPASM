# g58.py <tag> <world>...: one line a world, live against the gate bake: fine by-triangle, all texels, vertex-lit by face, objects, settings, volumes equal to retail (uninitialised bytes aside)
import sys,re,glob,os
sys.path.insert(0,'D:/UNPASM/duet')
import score
T=sys.argv[1];txt={k:open('work/sc_%s_%s.txt'%(T,k),encoding='latin1').read() for k in('live','new')}
def part(k,w):
	s=txt[k];b=s.split('=== %s = '%w)[1].split('\n=== ')[0];r={}
	f=glob.glob('sc/%s_%s/%s/lmv/*.lmv'%(T,k,w));r['tri']='%.4f'%score.rms(list(score.rows(f[0]))) if f else 'none'
	m=re.search(r'all texels rms (\S+)',b);r['tex']=m.group(1) if m else 'none'
	m=re.search(r'(under 2.*)',b);r['obj']=m.group(1).split(': ',1)[-1] if m else 'none'
	m=re.search(re.escape(w)+r' vertex-lit by face: (.*)',s);r['vlit']=m.group(1) if m else 'none'
	for q in('instkinds','lmsettings','worldinfo'):
		p='sc/%s_%s/%s/%s.diff'%(T,k,w,q);r[q]=open(p,encoding='latin1').read() if os.path.exists(p) else 'none'
	m=re.search(r'^'+re.escape(w)+r'\s+(DIFF|EXACT|MEM|LIT|SIZE)\s+pieces\s+(.*?size\s+\d+)',s,re.M);r['pieces']=re.sub(r'\s+',' ',m.group(2)) if m else 'none'
	return r
for w in sys.argv[2:]:
	a,b=part('live',w),part('new',w);d=[k for k in a if a[k]!=b[k] and k!='pieces']
	print(w,'lightmap measures the same' if not d else 'CHANGED: '+'; '.join('%s: %s -> %s'%(k,a[k].strip()[:160],b[k].strip()[:160]) for k in d));print('   tri',b['tri'],'tex',b['tex'],'vlit',b['vlit'][:40],'obj',b['obj']);print('   pieces',a['pieces'],'->',b['pieces'])
