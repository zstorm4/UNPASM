import os,re,glob,collections
os.chdir('D:/unpasm-source/Output/meshwork'); N=[n for n in os.listdir('w1')]
F=[]
for r in ['wld','w1','w1/setm','w1/py','w2g','w2g/work','w3','w3/work','w3/py','w3n','w3n/py','w3m','w3m/py','w4n','w4n/py','ww4','ww4/work','w5','w5b','w5b/py','w5c','w5c/py','w5c/py3','w6','w6/py','a3w/work','a8m','a8x','.']:
    for e in ('*.sh','*.py','*.md','*.txt','*.ps1','*.bat'): F+=glob.glob(r+'/'+e)
F+=glob.glob('D:/unpasm-source/Docs/*.md')+glob.glob('D:/UNPASM/*.md')+glob.glob('D:/unpasm-source/Code/tools/**/*.sh',recursive=True)+glob.glob('D:/unpasm-source/Output/inv/q2/*.sh')+glob.glob('D:/unpasm-source/Output/inv/q2/*.py')
F=[f for f in set(F) if os.path.getsize(f)<3e6]
S=collections.defaultdict(collections.Counter); own=collections.defaultdict(set)
rx=re.compile(r'(?<![A-Za-z0-9_])w1[\\/]+([A-Za-z0-9_.]+)')
for f in F:
    t=open(f,encoding='latin1').read(); k='note' if f.endswith('.md') else 'script'
    for m in rx.findall(t): S[m.rstrip('.')][k]+=1; own[m.rstrip('.')].add(os.path.basename(f))
    if f.replace('\\','/').startswith('w1/') and k=='script':
        for n in N:
            if re.search(r'(?<![\w./\\])'+re.escape(n)+r'(?![\w])',t): S[n]['w1script']+=1; own[n].add(os.path.basename(f))
for n in sorted(N): print(n,dict(S[n]),sorted(own[n])[:6])
