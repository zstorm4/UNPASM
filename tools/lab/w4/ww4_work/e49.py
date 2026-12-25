exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			int nNone = 0;\n			for( int i = 0; i < x.T.Count; i++ ) {\n				LightPack.Tri t = x.T[i];\n				if( t.Vol != nVol || t.Unlit ) continue;\n				Tuple<KindOrder.ListIn, int> h;","			int nNone = 0;\n			// (a chart larger than its page is squeezed to it: its scale and offset, from the triangles large enough to show them; a first pass finds them)\n			var Sq = new List<Tuple<string, double[], RChart>>();\n			for( int nPass = 0; nPass < 2; nPass++ )\n			for( int i = 0; i < x.T.Count; i++ ) {\n				LightPack.Tri t = x.T[i];\n				if( t.Vol != nVol || t.Unlit ) continue;\n				Tuple<KindOrder.ListIn, int> h;"),
("				u /= 3; v /= 3;\n				string sKey = nAxis + (t.N[nAxis] < 0 ? \"-\" : \"+\") + sTex;\n","""				u /= 3; v /= 3;
				string sKey = nAxis + (t.N[nAxis] < 0 ? "-" : "+") + sTex;
				double[] afT = new double[6], afP = new double[6]; double fSpread = 0;
				for( int c = 0; c < 3; c++ ) { var q = h.Item1.Mesh.GetVertex( h.Item1.C.VB, h.Item1.In[h.Item2][c] ); afT[2 * c] = q.LMU[nSet] * Tx.Width; afT[2 * c + 1] = q.LMV[nSet] * Tx.Height; afP[2 * c] = t.P[3 * c + nU] / fLumel; afP[2 * c + 1] = t.P[3 * c + nV] / fLumel; fSpread = Math.Max( fSpread, Math.Max( Math.Abs( afT[2 * c] - afP[2 * c] - u ), Math.Abs( afT[2 * c + 1] - afP[2 * c + 1] - v ) ) ); }
				if( nPass == 0 ) {
					double[] s = { 1, 1 }; bool bSq = false;
					for( int e = 0; e < 2; e++ ) { int lo = 0, hi = 0; for( int c = 1; c < 3; c++ ) { if( afP[2 * c + e] < afP[2 * lo + e] ) lo = c; if( afP[2 * c + e] > afP[2 * hi + e] ) hi = c; } double fD = afP[2 * hi + e] - afP[2 * lo + e]; if( fD < 6 ) continue; s[e] = (afT[2 * hi + e] - afT[2 * lo + e]) / fD; if( s[e] < 0.985 ) bSq = true; else s[e] = 1; }
					if( !bSq ) continue;
					double[] o = { s[0], s[1], (afT[0] + afT[2] + afT[4] - s[0] * (afP[0] + afP[2] + afP[4])) / 3, (afT[1] + afT[3] + afT[5] - s[1] * (afP[1] + afP[3] + afP[5])) / 3 };
					if( !Sq.Any( q => q.Item1 == sKey && Math.Abs( q.Item2[0] - o[0] ) < 0.01 && Math.Abs( q.Item2[1] - o[1] ) < 0.01 ) ) Sq.Add( Tuple.Create( sKey, o, new RChart { Squeezed = true } ) );
					continue;
				}
				var sq = Sq.Where( q => q.Item1 == sKey ).Select( q => new { q, f = Enumerable.Range( 0, 6 ).Max( c => Math.Abs( afT[c] - q.Item2[c % 2] * afP[c] - q.Item2[2 + c % 2] ) ) } ).OrderBy( q => q.f ).FirstOrDefault();
				if( sq != null && sq.f < 0.3 && sq.f <= fSpread + 0.02 ) { if( sq.q.Item3.Tris.Count == 0 ) Out.Add( sq.q.Item3 ); sq.q.Item3.Tris.Add( i ); continue; }
"""),
("			if( nNone > 0 ) Say.Add(","""			foreach( var q in Sq ) if( q.Item3.Tris.Count > 0 ) {
				var b = new LightPack.Chart(); b.Tris = q.Item3.Tris; LightPack._Boxes( x.T, new List<LightPack.Chart> { b }, (float)fLumel ); RChart c = q.Item3;
				double fU = q.Item2[2] + q.Item2[0] * b.Min[b.AxU] / fLumel - 0.5, fV = q.Item2[3] + q.Item2[1] * b.Min[b.AxV] / fLumel - 0.5;
				c.U = (int)Math.Round( fU ); c.V = (int)Math.Round( fV ); c.W = Math.Min( W, Math.Max( 6, b.W ) ); c.H = Math.Min( H, Math.Max( 6, b.H ) ); c.Whole = Math.Abs( fU - c.U ) <= 0.35 && Math.Abs( fV - c.V ) <= 0.35; if( Off != null ) Off[c] = new[] { q.Item2[2], q.Item2[3] };
			}
			if( nNone > 0 ) Say.Add("""),
("public bool Whole = true; public List<RChart> Under","public bool Whole = true, Squeezed; public List<RChart> Under"),
("			foreach( RChart c in C ) {\n				int n = c.Tris.Count;","			foreach( RChart c in C ) {\n				if( c.Squeezed ) { Out.Add( c ); continue; }\n				int n = c.Tris.Count;"),
])
