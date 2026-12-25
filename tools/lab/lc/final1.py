# final1.py : the alpha list for the column, round 1 -> alpha_list_r1.tsv: texture, ours, fitted range, value (from the fit alone: the range's middle), confidence, art says, cloud worlds using it, other multiplayer worlds, worlds that narrow it
use={l.split('\t')[0]:l.rstrip('\n').split('\t')[1].split() for l in open('usetex.tsv')}; R=[]
for l in open('malpha_art.tsv'):
	t,our,step,b,art,v,fx,br,w=l.rstrip('\n').split('\t'); fx,br=int(fx),int(br)
	if fx<=br: continue
	lo,hi=map(int,b.split('-')); val=(lo+hi)//2; two=sum(1 for x in w.split('; ') if not x.endswith('+0'))
	conf='firm' if (fx-br>=10 and br*2<=fx) or (two>1 and br*4<=fx) else 'weak'
	u=use.get(t,[]); cl=[x for x in u if x.endswith('*')]; mp=[x for x in u if x.startswith(('we0','we1')) and len(x)==4]
	R.append((conf,t,our,b,val,art or '-',v,fx,br,' '.join(cl) or '-',' '.join(mp) or '-',w))
R.sort(key=lambda r:(r[0],-(r[7]-r[8])))
open('alpha_list_r1.tsv','w').write('\n'.join(['confidence\ttexture\tours\tfitted\tvalue\tart says\tagainst art\tblocks fixed\tbroken\tcloud worlds\tother mp worlds\tworlds']+['\t'.join(map(str,r)) for r in R])+'\n')
print(len(R),'firm',sum(r[0]=='firm' for r in R),'firm and agreeing with the art',sum(r[0]=='firm' and r[6]=='agrees' for r in R)); 
for r in R:
	if r[0]=='weak': print('weak',r[1:9])
print('in cloud worlds:',[(r[1],r[9]) for r in R if r[9]!='-']); print('other mp:',[(r[1],r[10]) for r in R if r[10]!='-'])
print('firm, art not agreeing:',[(r[1],r[3],r[5],r[6]) for r in R if r[0]=='firm' and r[6]!='agrees'])
