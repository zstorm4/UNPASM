exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _CutCheck( World x, string sFile, string sWorld, bool bSay ) {","		static Dictionary<int, int> _CutCheck( World x, string sFile, string sWorld, bool bSay ) {"),
("Fit.Values.Count( b => b != 0 ), Fit.Values.Count( b => b == 0 ) );\n","Fit.Values.Count( b => b != 0 ), Fit.Values.Count( b => b == 0 ) );\n			foreach( int p in Par.Values.Distinct() ) if( !Cu.ContainsKey( p ) ) Fit[p] = -1;		// (not what the clipper makes: left cut)\n			return Fit;\n"),
("			var Ls = _Work( x ); var Par = _ParentOf( sFile, Ls ); nCircles = 0;\n","			var Ls = _Work( x ); var Par = _ParentOf( sFile, Ls ); nCircles = 0; var Fit = _CutCheck( x, sFile, sWorld, false ); s_Open = null;\n			foreach( int i in Par.Keys.ToList() ) { int f; if( Fit.TryGetValue( Par[i], out f ) && f < 0 ) Par.Remove( i ); }\n"),
("						float[] q = Corner[(int)(-1L - n)]; nPar++;\n						for( int c = 0; c < 3; c++ ) { double","						float[] q0 = Corner[(int)(-1L - n)], q = new float[9]; nPar++; int nR, nBits; if( !Fit.TryGetValue( (int)(-1L - n), out nBits ) || nBits <= 0 ) nBits = 7; nR = (nBits & 1) != 0 ? 0 : (nBits & 2) != 0 ? 1 : 2;\n						for( int c = 0; c < 9; c++ ) q[c] = q0[(nR * 3 + c) % 9];\n						for( int c = 0; c < 3; c++ ) { double"),
])
