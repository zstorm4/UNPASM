# near.py <rt output> <pages> <least lb in the raw file> : blocks unlike retail as lb,x,y,margin
import sys,re
off=int(sys.argv[2]) if int(sys.argv[3])>=int(sys.argv[2]) else 0
for l in open(sys.argv[1]):
	q=re.match(r'(\d+) .*sim unlike retail \d+ blocks ([^|]*)',l)
	if q:
		for b in q[2].split(): print('%d,%s,10'%(int(q[1])+off,b))
