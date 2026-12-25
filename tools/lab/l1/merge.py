# merge.py <data in> <data out> [name=x,y,z]... [-cream]: a data file with lamps put at given places; -cream: every cream lamp at 255/254/213
import sys
fix={a.split('=')[0]:a.split('=')[1].split(',') for a in sys.argv[3:] if '=' in a}; n=0
o=[]
for l in open(sys.argv[1],encoding='latin1',newline=''):
    p=l.split()
    if not l.startswith('#') and len(p)>12 and p[1] in '01':
        nl=l[len(l.rstrip()):]
        if p[0] in fix: p[2:5]=fix[p[0]]; n+=1
        if '-cream' in sys.argv and abs(float(p[9])-1)<.005 and abs(float(p[10])-.9961)<.002 and abs(float(p[11])-.8392)<.002: p[9:12]=['1','0.99608','0.83529']; n+=1
        l=' '.join(p)+nl
    o.append(l)
open(sys.argv[2],'w',encoding='latin1',newline='').write(''.join(o)); print(sys.argv[2],n,'changes')
