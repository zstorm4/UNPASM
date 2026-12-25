exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
import re
ed('core/NvStrip.cs',[
("		public static long ScoreNow( List<int[]> R ) { return _LastScore( R ); }","		// (the measures of an open list kept, and set again: two lists asked in turn)\n		public static object[] Snap() { return new object[] { _LastScore, _LastWhole, _LastFirstUse, _nLastPerfect, _nLastFUPerfect, TargetStrips, LastLo }; }\n		public static void Restore( object[] a ) { _LastScore = (Func<List<int[]>, long>)a[0]; _LastWhole = (Func<List<int[]>, bool>)a[1]; _LastFirstUse = (Func<List<int[]>, long>)a[2]; _nLastPerfect = (long)a[3]; _nLastFUPerfect = (long)a[4]; TargetStrips = (List<int[]>)a[5]; LastLo = (int)a[6]; }\n		public static long ScoreNow( List<int[]> R ) { return _LastScore( R ); }"),
])
p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
def r(a,b,n=1):
	global s
	assert s.count(a)==n,(s.count(a),a[:80]); s=s.replace(a,b)
r("Strip = L.Want.Count >= 12 && L.M.M.Layers[0].TwoSided == 0 };","Strip = L.Want.Count >= 12, Two = L.M.M.Layers[0].TwoSided != 0 };")
r("public bool Strip, Right,","public bool Two, Strip, Right,")
r("_Work( x ).Where( a => a.Strip && (nOnlyVol","_Work( x ).Where( a => a.Strip && !a.Two && (nOnlyVol")
r("foreach( LJ a in All.Where( a => a.Strip ).OrderBy( a => a.K.Count ) ) {","foreach( LJ a in All.Where( a => a.Strip && !a.Two ).OrderBy( a => a.K.Count ) ) {")
r("Where( a => a.Strip && a.Right ).Distinct().ToList(); var BestP","Where( a => a.Strip && !a.Two && a.Right ).Distinct().ToList(); var BestP")
r("!Fixed.Contains( q ) && q.Strip && q.Right )","!Fixed.Contains( q ) && q.Strip && !q.Two && q.Right )")
r("var Free = g.Where( a => a.Strip && a.Right && a.K.Count > 1 )","var Free = g.Where( a => a.Strip && !a.Two && a.Right && a.K.Count > 1 )")
r("if( !a.Strip ) { bOk = false; break; }","if( !a.Strip || a.Two ) { bOk = false; break; }")
r("		static void _UnitsAll( World x,",open('../../work/two_part.cs',encoding='utf-8').read()+"		static void _UnitsAll( World x,")
r('				if( Opt( "-units" ) > 0 ) {','				if( Opt( "-parfronts" ) > 0 ) { _ParFronts( x, asArgs[Opt( "-parfronts" ) + 1], asArgs[Opt( "-parfronts" ) + 2], sWorld ); return; }\n				if( Opt( "-twos" ) > 0 ) { _TwosAll( x, asArgs[Opt( "-twos" ) + 1], asArgs[Opt( "-twos" ) + 2], Opt( "-runs" ) > 0 ? long.Parse( asArgs[Opt( "-runs" ) + 1] ) : 60000, sWorld ); return; }\n				if( Opt( "-units" ) > 0 ) {')
open(p,'w',encoding='utf-8',newline='').write(s)
