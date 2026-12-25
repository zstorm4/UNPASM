import sys
L=[l.split()[0] for l in open(sys.argv[1])]; a,b=int(sys.argv[2]),int(sys.argv[3])
S=[x for x in open('x/k13.txt').read().split('\nL\t') if x.startswith('9.5.0')][0]; ix=[l for l in S.split('\n') if l.startswith('ix\t') and ':' in l][0][3:].split(); c={}
for z in ix: c[z.split(':')[0]]=c.get(z.split(':')[0],0)+1
p=0; o=[]
for x in L:
    if x in c: o.append('%d:%s'%(p,x)); p+=c[x]
print(' '.join(z for z in o if a<=int(z.split(':')[0])<=b))
