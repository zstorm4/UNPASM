# tab.py <tag> [world[=copy]...] : the four measures of LC/sc/<tag>, to 3-4 decimals, worst last
import sys,os,re,glob; sys.path.insert(0,'D:/UNPASM/duet'); import score
H='D:/unpasm-source/Output/meshwork/LC/sc/'; T=sys.argv[1]; O=[]
for c in ([a.split('=')[-1] for a in sys.argv[2:]] or [d for d in os.listdir(H+T) if d!='all']):
	p=H+T+'/'+c+'/score.txt'
	if not os.path.exists(p): continue
	s=open(p,encoding='latin1').read(); f=glob.glob(H+T+'/'+c+'/lmv/*.lmv'); R=list(score.rows(f[0])) if f else []
	tri=score.rms(R) if R else 0; off=sum(not r[3] for r in R)
	g=lambda e:re.search(e,s); m=g(r'all texels rms ([\d.]+)/([\d.]+)/([\d.]+)'); tex=sum(map(float,m.groups()))/3 if m else 0
	m=g(r'by face: RMS ([\d.]+) over (\d+) faces, (\d+)'); vl=m.groups() if m else ('?','?','?')
	m=g(r'over 20: (.*); vertex RMS ([\d.]+)'); ob=m.groups() if m else ('?','?')
	w=s.split('\n')[0].split('= ')[-1]; m=re.search(r'^%s\s+(DIFF|EXACT|MEM|LIT|SIZE)\b'%re.escape(w),s,re.M); v=m[1] if m else '?'
	n=[k for k in ('lmsettings','worldinfo') if k+" as retail's" not in s]
	O.append((max(tri,float(vl[0]) if vl[0]!='?' else 0,float(ob[1]) if ob[1]!='?' else 0,tex),'%-12s %-5s tri %.4f (%d off) tex %.3f vlit %s (%s of %s over 2) obj %s [%s] %s'%(c,v,tri,off,tex,vl[0],vl[2],vl[1],ob[1],ob[0],' '.join(n))))
for a in sorted(O): print(a[1])
