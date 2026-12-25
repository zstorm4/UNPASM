# todata.py <lamp file> <data out> [-snap]: live's data file on the solved sky with its lamp lines replaced; -snap: the families at the designers' values
import sys
cr=['1','0.9961','0.8392']; gr=['0.83','1','0.77']; L=[]
for l in open(sys.argv[1]):
    p=l.split()
    if len(p)<13 or l[0]=='#': continue
    n=p[0]; e=float(p[8])*float(p[12])
    if [('%.2f'%float(v)) for v in p[9:12]]==['1.00','1.00','0.83']: p[9:12]=cr
    if n=='wA1X': p[2:5]=['71.77','36.47','347.40']; e=120; p[8]='40'; p[12]='3'
    if '-snap' in sys.argv and n[0] in 'gwdhrs':
        s=min((48,60,80,120,160),key=lambda v:abs(v/e-1)); 
        if abs(s/e-1)<.14: p[8]='40'; p[12]='%g'%(s/40)
    if '-snap' in sys.argv and n=='uR61': p[8]='40'; p[12]='4'
    p[0]='lm'+n; L.append(' '.join(p))
o=[]; done=False
for l in open('data/sk.txt',encoding='latin1',newline=''):
    q=l.split()
    if not l.startswith('#') and len(q)>12 and q[1] in '01':
        if not done: nl=l[len(l.rstrip()):]; o+=[x+nl for x in L]; done=True
        continue
    o.append(l)
open(sys.argv[2],'w',encoding='latin1',newline='').write(''.join(o)); print(sys.argv[2],len(L),'lamps')
