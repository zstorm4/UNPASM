p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
i=s.index("		static void _Segs( World x,"); j=s.index("		// The lists of a kind made to follow some of them,",i); b=s[i:j]
def r(a,c,n=1):
	global b
	assert b.count(a)==n,(b.count(a),a[:90]); b=b.replace(a,c)
r("			foreach( var g in All.GroupBy( m => m.Seg ) ) {\n				if( g.All( m => m.Mine.Count == 0 ) ) continue;","			// (one segment: 0 right or its box's centre, 1 put right, 2 left)\n			Func<IGrouping<int, Mat>, int, bool, int> One = ( g, nMost, bTell ) => {\n				if( g.All( m => m.Mine.Count == 0 ) ) return 0;")
r("W, out f ) ) continue; if( f > 0.01f ) { nBox++; continue; }","W, out f ) ) return 0; if( f > 0.01f ) { nBox++; return 0; }")
b=b.replace("nTried < s_nSegTries","nTried < nMost").replace("if( bSay && nTried < 100000 )","if( bTell && nTried < 100000 )").replace("if( bSay && !bDone","if( bTell && !bDone").replace("if( bDone ) nPut++; if( bSay )","if( bDone ) nPut++; if( bTell )")
k=b.index("\"    segment of volume"); e=b.index("\n",k)+1
assert b[e:].startswith("			}\n"),b[e:e+40]
b=b[:e]+'''				return bDone ? 1 : 2;
			};
			var Gs = All.GroupBy( m => m.Seg ).ToList(); var Bad = new List<IGrouping<int, Mat>>(); foreach( var g in Gs ) if( One( g, s_nSegTries, bSay ) == 2 ) Bad.Add( g ); int nAll1 = nAll, nBox1 = nBox, nWas1 = nWas;
			// (where the cut triangles' own order must be another: a list of the segment made anew without it, the lists of the other volumes made to follow, and
			// every segment the kind lies in right again)
			var Clock = System.Diagnostics.Stopwatch.StartNew(); int nAsked = 0, nFollowed = 0, nHit = 0; var ByC = Ls.ToDictionary( a => a.L.C, a => a );
			while( Bad.Count > 0 && Clock.Elapsed.TotalSeconds < s_nSegSecs ) {
				var g = Bad[Rng.Next( Bad.Count )]; var Cand = g.Where( q => !q.Two && q.Mine.Any( a => a.Strip && a.Right && a.T.Any( i => Par.ContainsKey( i ) ) ) ).ToList(); if( Cand.Count == 0 ) { Bad.Remove( g ); nHopeless++; continue; }
				Mat m = Cand[Rng.Next( Cand.Count )]; string sKind = KindOrder.FullKey( x.F.Segments[m.Seg].Materials[m.Mtl] ); var Ms = All.Where( q => KindOrder.FullKey( x.F.Segments[q.Seg].Materials[q.Mtl] ) == sKind ).ToList(); var Segs = Ms.Select( q => q.Seg ).Distinct().ToList(); var Touch = All.Where( q => Segs.Contains( q.Seg ) ).ToList();
				var WasL = Touch.SelectMany( q => q.Mine ).Distinct().ToDictionary( a => a, a => Tuple.Create( a.P, a.K ) ); var WasM = Touch.Select( q => new { q, q.M, q.Forced, q.BackForced, q.End, q.Hot, q.Prio } ).ToList(); var WasI = Segs.ToDictionary( q => q, q => x.F.Segments[q].Indices.ToList() ); var WasA = Alts.ToDictionary( kv => kv.Key, kv => kv.Value );
				bool b = true; bool bB; var Fixed = m.Mine.Where( a => a.Strip && a.Right ).ToList(); nAsked++;
				foreach( LJ a in Fixed ) { int[] Nr = new int[a.K.Count]; int nBy = 4 << Rng.Next( 7 ); for( int z = 0; z < a.K.Count; z++ ) Nr[a.K[z]] = z * 4 + Rng.Next( nBy ); string s2; s_Open = null; List<int[]> P = _SolveUnits( a, Par, Cu, 100, Rng.Next(), out s2, k => Nr[k] ); s_Open = null; if( P == null ) { b = false; break; } _Take( a, P ); }
				if( b ) b = _SumOff( Fixed[0].L.Mesh, Fixed[0].L.Mesh.Materials[Fixed[0].L.M.Compiled], c => ByC[c].P, out bB ) == 0;
				if( b ) { int nF = m.Forced + m.BackForced; b = m.Run() && m.Forced + m.BackForced <= nF; Lk.Put( m ); if( b ) b = Lk.Off( m.Vol, m.Of, null ) <= OffOf[m.Vol]; }
				if( b ) b = _Follow( x, Ms, Fixed, Lk, Par, Cu, OffOf, Rng, ByC ) && Ms.Where( q => q.Mine.Count > 0 && !q.Two ).All( q => { bool b2; LJ a0 = q.Mine[0]; return _SumOff( a0.L.Mesh, a0.L.Mesh.Materials[a0.L.M.Compiled], c => ByC[c].P, out b2 ) == 0; } );
				if( b ) { int nC; _Rank( x, Ms.Select( q => q.M.Select( n => q.First + n ).ToList() ), Par, null, Rng, out nC ); b = nC == 0; }
				if( b ) { nFollowed++; foreach( var q in Ms.Where( q => q.Mine.Count > 0 ) ) Alts.Remove( q.Mine[0].L.M.Vol + "." + q.Mine[0].L.M.Compiled ); b = One( g, 20000, false ) != 2; }
				if( b ) { nHit++; foreach( var h in Gs.Where( h => h.Key != g.Key && Segs.Contains( h.Key ) && !Bad.Contains( h ) ) ) if( One( h, 60000, false ) == 2 ) { b = false; break; } }
				if( b ) { Bad.Remove( g ); foreach( var h in Bad.Where( h => Segs.Contains( h.Key ) ).ToList() ) if( One( h, 60000, false ) != 2 ) Bad.Remove( h ); if( bSay ) Console.WriteLine( "      the cut triangles of {0} in another order: volume {1} right, {2} segments left, {3:0} s", x.F.Segments[m.Seg].Materials[m.Mtl].Layers[0].Texnames[0], m.Vol, Bad.Count, Clock.Elapsed.TotalSeconds ); continue; }
				foreach( var kv in WasL ) { kv.Key.P = kv.Value.Item1; kv.Key.K = kv.Value.Item2; } foreach( var q in WasM ) { q.q.M = q.M; q.q.Forced = q.Forced; q.q.BackForced = q.BackForced; q.q.End = q.End; q.q.Hot = q.Hot; q.q.Prio = q.Prio; Lk.Put( q.q ); } foreach( var kv in WasI ) { x.F.Segments[kv.Key].Indices.Clear(); x.F.Segments[kv.Key].Indices.AddRange( kv.Value ); } Alts.Clear(); foreach( var kv in WasA ) Alts[kv.Key] = kv.Value;
			}
			if( nAsked > 0 ) Console.WriteLine( "{0}: segments with another order of the cut triangles: {1} asked, {2} followed by the other volumes, {3} met the sum; {4} segments left", sWorld, nAsked, nFollowed, nHit, Bad.Count + nHopeless );
			nAll = nAll1; nBox = nBox1; nWas = nWas1; nPut = nWas1 - Bad.Count - nHopeless;
'''+b[e+len("			}\n"):]
b=b.replace("int nAll = 0, nBox = 0, nWas = 0, nPut = 0;","int nAll = 0, nBox = 0, nWas = 0, nPut = 0, nHopeless = 0;",1)
s=s[:i]+b+s[j:]
s=s.replace("s_nSegTries = 200000;","s_nSegTries = 200000, s_nSegSecs = 60;",1)
a='				if( Opt( "-keys" ) > 0 ) s_nKeys'
assert a in s
s=s.replace(a,'				if( Opt( "-segsecs" ) > 0 ) s_nSegSecs = int.Parse( asArgs[Opt( "-segsecs" ) + 1] );\n'+a,1)
open(p,'w',encoding='utf-8',newline='').write(s)
