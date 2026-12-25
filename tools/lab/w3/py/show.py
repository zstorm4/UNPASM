# show.py <world> <folder> <kind> <list key> <sib spec>: a compiled list and the one this order gives, by the sibling's objects and numbers
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from ord import *; from cost import cost
w,d,k,key,sib=sys.argv[1:6]; os.chdir(W); cost(w,d,int(k),['-show','x/show_%s.txt'%k if 0 else 'x/show.txt']); A,got=cached(d+'/'+w+'.wld',sib) if sib!='-' else (list(tris(d+'/'+w+'.wld')),{}); ns=[n for n,x in enumerate(A) if x[1]==0 and x[2]==int(k)]
def lab(z): 
	n=ns[z]; g=got.get(n); return (nm(g)+(':u' if g[3]=='u' else ''),g[1]) if g else ('-',z)
def runs(L):
	o=[]
	for z in L:
		if z<0: o.append(['?',0,0,1,0]); continue
		b,i=lab(z)
		if o and o[-1][0]==b and b!='-' and abs(i-o[-1][2])<=3 and (o[-1][4]==0 or (i>o[-1][2])==(o[-1][4]>0)): o[-1][4]=1 if i>o[-1][2] else -1; o[-1][2]=i; o[-1][3]+=1
		elif o and b=='-' and o[-1][0]=='-' and i==o[-1][2]+1: o[-1][2]=i; o[-1][3]+=1
		else: o.append([b,i,i,1,0])
	return ' '.join('%s:%s'%(x[0],x[1] if x[3]==1 else '%d-%d(%d)'%(x[1],x[2],x[3])) for x in o)
if len(sys.argv)>6:		# (d: only where the two lists differ)
	import difflib; H={}; on=False
	for l in open('x/show_%s.txt'%k if 0 else 'x/show.txt'):
		q=l.rstrip('\n').split('\t')
		if q[0] in('pt','ix','pk','wx'): continue
		if q[0]=='L': on=q[1]==key
		elif on: H.setdefault(q[0],[]).extend([int(z) for z in q[1].split()])
	for a,b in (('rs','os'),('rl','ol')):
		A_,B_=H.get(a,[]),H.get(b,[])
		for t,i,j,k,l in difflib.SequenceMatcher(None,A_,B_,False).get_opcodes():
			if t!='equal': print(a,t,'at',i,'after',runs(A_[max(0,i-1):i]),'retail:',runs(A_[i:j]),'| ours:',runs(B_[k:l]),'| before',runs(A_[j:j+1]))
	sys.exit()
on=False
for l in open('x/show_%s.txt'%k if 0 else 'x/show.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0] in('pt','ix','pk','wx'): continue
	if q[0]=='L': on=q[1]==key; 
	if on: print(q[0],q[1:] if q[0]=='L' else runs([int(z) for z in q[1].split()]))
