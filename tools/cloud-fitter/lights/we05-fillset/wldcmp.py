import sys
a=open(sys.argv[1],'rb').read(); b=open(sys.argv[2],'rb').read()
p=0
while p<min(len(a),len(b)) and a[p]==b[p]: p+=1
s=0
while s<min(len(a),len(b))-p and a[-1-s]==b[-1-s]: s+=1
print('control',len(a),'cand',len(b),'common prefix',p,'common suffix',s,'differing span control %d-%d cand %d-%d'%(p,len(a)-s,p,len(b)-s))
