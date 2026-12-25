# retpages.py <world>... : retail's lightmap pages as ret/<world>/<n>.bin (DXT blocks) and pages.txt (n W H name)
import sys,re,glob,os; sys.path.insert(0,'D:/UNPASM/duet'); import score,lmdiff
g,r=lmdiff.rd(lmdiff.R)
for w in sys.argv[1:]:
	pat=re.compile(r'^\d\d\d'+re.escape(w[3:])+r'\.tga$'); ks=sorted(k for k in r if pat.match(k)); na,nb,S,I,T=score.read(glob.glob('sc/live/%s/lmv/*.lmv'%w)[0]); os.makedirs('ret/'+w,exist_ok=True); o=open('ret/%s/pages.txt'%w,'w')
	for n,k in enumerate(ks[:na]): open('ret/%s/%d.bin'%(w,n),'wb').write(g(k)[128:]); o.write('%d %d %d %s\n'%(n,S[n][0],S[n][1],k[:3]))
