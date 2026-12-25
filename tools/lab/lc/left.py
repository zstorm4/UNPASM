import sys,re
w=sys.argv[1]; b=set(open('tmp/lb_%s.txt'%w).read().split()); s=set()
for l in open('tmp2/b_%s.txt'%w):
	q=re.match(r'(\d+) .*sim unlike retail \d+ blocks ([^|]*)',l)
	if q: s|={q[1]+':'+x for x in q[2].split()}
print(len(b&s),'of',len(b))
