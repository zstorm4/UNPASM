import sys,re
t=sys.stdin.read()
for m in re.finditer(r'mesh (\d+) \((\S+) (\S+) (\S+) for (\S+) (\S+) (\S+)\)',t):
	a=[float(x) for x in m.groups()[1:]]; d=[abs(a[i]-a[i+3]) for i in range(3)]
	print('mesh',m[1],'off by %.6f %.6f %.6f'%tuple(d),'NEAR' if max(d)<.01 else '')
