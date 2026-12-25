# vdiff.py <vol> : section-level places of masked differences
import sys,os,struct
vol=sys.argv[1]
os.chdir('../..'); sys.path.insert(0,'.'); import spare
src=open('masked2.py').read(); src=src[:src.index('import struct as _st')].replace("tags = sys.argv[1:]; R = spare.load('sec_ret.tsv')","")
exec(src)
R=spare.load('a3w/work/sec_ret.tsv');a=open('a3w/work/ret/%s.ape'%vol,'rb').read();b=open('a3w/work/live/%s.ape'%vol,'rb').read();m=maskof(a,R[vol])
for k,o,s in sorted(R[vol],key=lambda x:x[1]):
	d=[i for i in range(o,min(o+s,len(a),len(b))) if a[i]!=b[i] and not m[i]]
	if d and k!='file': print(k,hex(o),s,'n=%d'%len(d),'first+%d last+%d'%(d[0]-o,d[-1]-o), (a[d[0]&~3:(d[0]&~3)+8].hex(),b[d[0]&~3:(d[0]&~3)+8].hex()) if len(d)<9 else '')
