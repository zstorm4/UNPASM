import sys
for w in ('we10multi10','we02multi02'):
	a=open('rec/bis/%s.wld'%w,'rb').read();b=open('rec/dep/%s.wld'%w,'rb').read()
	if len(a)!=len(b): print(w,'size');continue
	t=bytes.fromhex('803f0000803f0000803f');a2=bytearray(a);i=a.find(t)
	while i>=0:
		if not any(b[i:i+10]): a2[i:i+10]=b[i:i+10]
		i=a.find(t,i+1)
	print(w,sum(x!=y for x,y in zip(a2,b)),end='  ')
print()
