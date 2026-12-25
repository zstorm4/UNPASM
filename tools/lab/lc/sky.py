# sky.py <in data file> <out> hR,hG,hB,zR,zG,zB,intens : only the "#! aid light_map_skylight_*" lines change
import sys,re
s=open(sys.argv[1],'rb').read().decode('latin1'); v=sys.argv[3].split(','); n=0
for k,x in zip('horiz_red horiz_green horiz_blue zenith_red zenith_green zenith_blue intens'.split(),v):
	s,m=re.subn(r'(?m)^(#! aid light_map_skylight_%s=)[0-9.]+'%k,lambda q:q.group(1)+x,s); n+=m
print('sky lines changed',n,'of',len(v)); open(sys.argv[2],'wb').write(s.encode('latin1'))
