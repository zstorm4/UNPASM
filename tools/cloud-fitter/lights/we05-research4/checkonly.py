import sys
a=open(sys.argv[1],'rb').read(); b=open(sys.argv[2],'rb').read()
assert b'\r' not in b, 'CR found'
print('trailing newline same:', a.endswith(b'\n')==b.endswith(b'\n'))
la=a.decode('latin-1').split('\n'); lb=b.decode('latin-1').split('\n')
isl=lambda l: l and not l.startswith('#') and len(l.split())>=13
issky=lambda l: l.startswith('#! aid light_map_skylight_')
na=[l for l in la if not isl(l) and not issky(l)]; nb=[l for l in lb if not isl(l) and not issky(l)]
print('non-light lines identical (in order):', na==nb, len(na))
print('light lines: %d -> %d; changed/added/removed light lines: %d' % (sum(map(bool,map(isl,la))), sum(map(bool,map(isl,lb))), len(set(filter(isl,la))^set(filter(isl,lb)))))
print('sky lines identical:', [l for l in la if issky(l)]==[l for l in lb if issky(l)])
# positions of non-light lines unchanged relative to each other: check line index of first #! walk etc
print('first non-light line indices same:', [i for i,l in enumerate(la) if not isl(l)][:20]==[i for i,l in enumerate(lb) if not isl(l)][:20])
