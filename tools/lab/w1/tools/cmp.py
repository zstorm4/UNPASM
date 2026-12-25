import os,difflib,glob
M='D:/unpasm-source/Output/meshwork/'; B=M+'w1/tools/base/src'
rd=lambda p:[l.rstrip() for l in open(p,encoding='latin1').read().replace('\r','').split('\n')]
files=lambda r:{os.path.relpath(os.path.join(d,f),r).replace('\\','/') for d,_,F in os.walk(r) for f in F if f.endswith('.cs')}
b=files(B)
def root(p): return next((r for r in (M+p+'/src',M+p) if os.path.isdir(r+'/core')),None)
for p in ('ww4/src','w3m/src','w4n/srcs','w4n/srck','w5c/srcm','w7/src','w7/srcs','L6/src','L1/src','LC/src'):
    r=root(p)
    if not r: print('==',p,'no core folder'); continue
    f=files(r); o=[]
    for x in sorted(f):
        if x not in b: o.append('%s NEW %d lines'%(x,len(rd(r+'/'+x)))); continue
        A,C=rd(B+'/'+x),rd(r+'/'+x)
        if A!=C: d=[l for l in difflib.unified_diff(A,C,lineterm='',n=0) if l[0] in '+-' and l[:3] not in('+++','---')]; o.append('%s +%d -%d'%(x,sum(l[0]=='+' for l in d),sum(l[0]=='-' for l in d)))
    print('==',p,'|','; '.join(o) or 'same as w1-int','| gone',sorted(b-f))
