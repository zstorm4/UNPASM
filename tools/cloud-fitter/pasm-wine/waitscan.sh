#!/bin/bash
export DISPLAY=:5
for i in $(seq 1 120); do sleep 5; import -window root /tmp/ws.png; c=$(convert /tmp/ws.png -format '%[pixel:p{905,592}]' info:); case "$c" in *255,255,255*|*white*) ;; *) echo "scan done ($c) after $((i*5))s"; exit 0;; esac; done; echo timeout
