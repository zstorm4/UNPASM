p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read(); nl='\r\n' if '\r\n' in s else '\n'
a='				// (lab: -offs:'
add='''				if( Opt( "-objs" ) > 0 ) { _Objs( x, asArgs[Opt( "-objs" ) + 1], asArgs[Opt( "-objs" ) + 2], asArgs[Opt( "-objs" ) + 3], sWorld ); return 0; }
'''.replace('\n',nl)
assert a in s; s=s.replace(a,add+a,1)
b='		public static int Run( string[] asArgs ) {'
fn='''		// lmjoint -objs <labels> <parents> <out>: a list numbers its vertices as the source first uses them, so the objects of the source lie in it in the order of
		// their lowest own vertices.  A line a list: its key, texture, then <object>:<lowest>-<highest>:<triangles> ... by the lowest; "?" what has no label...
		static void _Objs( World x, string sLabels, string sParents, string sOut, string sWorld ) {
			var IC = System.Globalization.CultureInfo.InvariantCulture; Func<float[], string> Key = p => string.Join( "|", Enumerable.Range( 0, 3 ).Select( c => p[c * 3].ToString( "R", IC ) + "," + p[c * 3 + 1].ToString( "R", IC ) + "," + p[c * 3 + 2].ToString( "R", IC ) ).OrderBy( q => q, StringComparer.Ordinal ) );
			var Lab = new Dictionary<string, List<string[]>>(); foreach( string l in File.ReadAllLines( sLabels ) ) { string[] q = l.Split( '\\t' ); string k = q[1] + "|" + Key( q[5].Split( ' ' ).Select( v => float.Parse( v, IC ) ).ToArray() ); List<string[]> h; if( !Lab.TryGetValue( k, out h ) ) Lab[k] = h = new List<string[]>(); h.Add( q ); }
			var All = _Work( x ); var Par = _ParentOf( sParents, All ); var PLines = File.ReadAllLines( sParents ).Select( l => l.Split( '\\t' )[0].Split( ' ' ).Select( v => float.Parse( v, IC ) ).ToArray() ).ToArray(); int nNone = 0, nAll = 0;
			using( var W = new StreamWriter( sOut ) ) foreach( LJ a in All ) {
				s_Open = null; Rule Ru = new Rule( a, a.L.In.ToArray() ); string sTex = a.L.M.M.Layers[0].Texnames[0].ToLowerInvariant(); var Lo = new Dictionary<string, int[]>();
				for( int k = 0; k < a.L.In.Count; k++ ) {
					nAll++; int p; float[] P = a.T[k] >= 0 && Par.TryGetValue( a.T[k], out p ) ? PLines[p] : a.L.In[k].SelectMany( i => { Vec3 v = Decompile._VPos( a.L.Mesh, a.L.C.VB, i ); return new[] { v.X, v.Y, v.Z }; } ).ToArray();
					List<string[]> h; string o = "?"; if( Lab.TryGetValue( sTex + "|" + Key( P ), out h ) ) o = h[0][3]; else nNone++;
					int[] e; if( !Lo.TryGetValue( o, out e ) ) Lo[o] = e = new[] { int.MaxValue, -1, 0 }; e[2]++; foreach( int v in Ru.V[k] ) if( v >= 0 ) { e[0] = Math.Min( e[0], v ); e[1] = Math.Max( e[1], v ); }
				}
				W.WriteLine( a.Key + "\\t" + sTex + "\\t" + (a.Two ? 2 : a.Strip ? 1 : 0) + "\\t" + string.Join( " ", Lo.OrderBy( q => q.Value[0] ).Select( q => q.Key + ":" + q.Value[0] + "-" + q.Value[1] + ":" + q.Value[2] ) ) );
			}
			Console.WriteLine( "{0}: {1} of {2} triangles without a label", sWorld, nNone, nAll );
		}

'''.replace('\n',nl)
s=s.replace(b,fn+b,1); open(p,'w',encoding='utf-8-sig',newline='').write(s)
