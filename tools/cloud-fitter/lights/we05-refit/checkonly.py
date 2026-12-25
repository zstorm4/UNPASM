# checkonly.py <candidate>: every non-light line identical and in order vs the current data file; LF only
import sys
SRC='/home/user/src/data/Worlds/we05multi05.txt'
a=open(SRC,'rb').read(); b=open(sys.argv[1],'rb').read()
islight=lambda l: not l.startswith(b'#') and len(l.split())>=13 and l.split()[1] in (b'0',b'1',b'2',b'3')
A=[l for l in a.split(b'\n') if not islight(l)]; B=[l for l in b.split(b'\n') if not islight(l)]
la=[l for l in a.split(b'\n') if islight(l)]; lb=[l for l in b.split(b'\n') if islight(l)]
print('non-light lines identical:',A==B, len(A), '| CR in file:', b'\r' in b, '| ends with LF same:', a.endswith(b'\n')==b.endswith(b'\n'),
      '| light lines', len(la),'->',len(lb), '| unchanged', len(set(la)&set(lb)), 'changed/new', len(set(lb)-set(la)), 'removed', len(set(la)-set(lb)))
