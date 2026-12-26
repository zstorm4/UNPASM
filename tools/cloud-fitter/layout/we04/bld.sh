#!/bin/bash
cd $1 && rm -rf out && UNPASM_LOCAL=- UNPASM_STORE=$PWD/store timeout 280 /home/user/build/lmtools/bin/Release/net8.0/lmtools worlds /home/user/work/retailxbox.mst out we04multi04 --recover > build.log 2>&1
UNPASM_LOCAL=- /home/user/build/lmtools-main/bin/Release/net8.0/lmtools lmpack out/we04multi04.wld -check /home/user/work/retailxbox.mst we04multi04 -out main.csv > pk.log 2>&1
grep -o 'failed.*\|rror.*\|warnings: .*' build.log | head -2
grep "^vol\|^all" pk.log | grep -o 'vol [0-9]*\|[0-9]* at the same\|[0-9]* of [0-9]* tri' | tr '\n' ' '; echo
