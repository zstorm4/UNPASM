import difflib
W=[]
for z in open('x/w4_12.27.0.txt').read().split():
	if int(z) not in W: W.append(int(z))
on=False; C=[]
for l in open('x/show.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0]=='L': on=q[1]=='12.27.0'
	elif on and q[0]=='in':
		for z in q[1].split():
			if int(z) not in C: C.append(int(z))
for t,i,j,k,l in difflib.SequenceMatcher(None,W,C,False).get_opcodes():
	if t!='equal': print(t,'after',W[max(0,i-1)],'W4',W[i:j],'ours',C[k:l])
