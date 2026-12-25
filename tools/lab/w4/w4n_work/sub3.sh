A="$1"; shift; for x in "$@"; do echo "$A" | tr ',' '\n' | grep -vxF "$(echo $x | tr '+' '\n')" | paste -sd,; done
