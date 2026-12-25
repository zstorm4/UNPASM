# exact.py <data in> <data out> [name=E]... [-free name,name]: the solved families' colours (0-255 whole numbers) and energies (radius 40 x strength) put into a data file; places kept
import sys
c=lambda r,g,b:['%.6g'%(v/255) for v in (r,g,b)]
cream,green,warm,blue=c(255,254,213),c(211,255,198),c(255,209,182),c(162,186,255)
FAM={}
def put(names,col,e):
    for n in names.split(): FAM[n]=(col,e)
put('gA1 gA2 gA3 wB1 wB4',green,80); put('gC1 gC2 gC3 gC4 wE1',warm,80); put('wE2',warm,48); put('gD1 gD2 gD3 gD4',blue,60); put('wD1',blue,120); put('wD2',blue,80); put('gB1 gB2',cream,48)
put('wA1 wA2 wB2 wB3 wC2 wn5 wn6 wn1 wn4 hB hC hD hE',cream,120); put('wn2 wn3 st01 st02 st03 st04 st05 st06 st07 st08 st09 st10',cream,160); put('wB5 wC1 rw1 rw2 dL1 dL2 dL3 dH1 dH2 dH3',cream,80)
put('st11 ufit132 upil01',cream,240); put('ufit100',cream,100); put('ug109',c(114,255,103),100); put('fl1 fl2',cream,500); put('cd1 cd2',cream,None)
free=[]
for i,a in enumerate(sys.argv[3:]):
    if a=='-free': free=sys.argv[4+i].split(',')
    elif '=' in a: n,e=a.split('='); FAM[n]=(FAM[n][0] if n in FAM else None,float(e))
o=[]; k=0
for l in open(sys.argv[1],encoding='latin1',newline=''):
    p=l.split()
    if not l.startswith('#') and len(p)>12 and p[1] in '01' and p[0][2:] in FAM and p[0][2:] not in free:
        col,e=FAM[p[0][2:]]; nl=l[len(l.rstrip()):]
        if col: p[9:12]=col
        if e: p[8]='40'; p[12]='%g'%(e/40)
        l=' '.join(p)+nl; k+=1
    o.append(l)
open(sys.argv[2],'w',encoding='latin1',newline='').write(''.join(o)); print(sys.argv[2],k,'lamps at exact values')
