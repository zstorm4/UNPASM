#!/bin/bash
# prog.sh: the queue's results so far, one line a list
cd /d/unpasm-source/Output/meshwork/a8
tail -1 s/time.txt
grep -a -h "invert:" s/*.out | sed 's/.*invert: //' | awk '!s[$1" "$4]++ {print}' | sed -E 's/\(first orders [^[)]*//g; s/ \[the other searches.*//' | cut -c1-330
