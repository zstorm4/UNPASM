#!/bin/bash
# keeps the energy cache under 1.5 GB
d=/home/user/work/we05m/agentD/lc; s=$(du -sb $d | cut -f1); [ $s -gt 1500000000 ] && rm -f $d/*; true
