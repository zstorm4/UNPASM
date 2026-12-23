#!/bin/bash
cd $1 && rm -rf out && UNPASM_LOCAL=- UNPASM_STORE=$PWD/store timeout 280 /home/user/build/lmtools/bin/Release/net8.0/lmtools worlds /home/user/work/retailxbox.mst out we01multi01 --recover > build.log 2>&1
UNPASM_LOCAL=- /home/user/build/lmtools-main/bin/Release/net8.0/lmtools lmpack out/we01multi01.wld -check /home/user/work/retailxbox.mst we01multi01 -out main.csv > pk.log 2>&1
grep -o 'failed.*\|rror.*\|warnings: .*' build.log | head -2 | cut -c1-200
grep "^vol" pk.log | awk '{print $2 $NF=="" ? "" : ""}' >/dev/null
python3 - <<'P'
import re
for l in open('pk.log'):
    m=re.match(r'vol (\d+):.*page (\d+x\d+),.*page \S+ (\d+x\d+), (\d+) at',l)
    if m: print('v%s:%s%s'%(m.group(1),m.group(4),'' if m.group(2)==m.group(3) else '(PAGE %s!=%s)'%(m.group(2),m.group(3))),end=' ')
    if l.startswith('all'): print('\n'+l.strip())
P
