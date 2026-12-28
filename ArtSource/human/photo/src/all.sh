# all.sh 大きさ 接頭 絵 写真…
R=$1; N=$2; V=$3; shift 3; Y=../gnm/v/Scripts/python.exe
DET=1 $Y head.py $R "$@" 2>&1 | grep -v WARN; $Y eyetex.py | tail -1; $Y fin.py | head -1; $Y hairfin.py ${CARDS:-300} 2>&1 | grep -v WARN
"/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" -b --factory-startup --python-exit-code 1 -P person.py -- $N $V ${SPP:-20} 2>&1 | grep -i "error\|Trace\|File"
