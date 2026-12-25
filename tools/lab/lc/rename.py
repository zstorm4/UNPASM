# rename.py <in.wld> <out.wld> <texture> <new name> : the texture's name (16-byte fields) replaced in a test source
import sys
a=open(sys.argv[1],'rb').read(); o,n=[x.encode().ljust(16,b'\0') for x in sys.argv[3:5]]; assert len(sys.argv[4])<=11; k=a.count(o); a=a.replace(o,n); print(k,'fields renamed; upper / other case left:',a.lower().count(o)); open(sys.argv[2],'wb').write(a)
