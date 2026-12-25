exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("			if( Flips.Count > 0 ) Console.WriteLine( \"{0}: turned over","""			// (and a volume done without asking what must be begun before what, which can lead the merge astray)
			foreach( int nVol in Best.Keys.Where( v => Best[v] > 0 ).OrderBy( v => v ).ToList() ) {
				var B2 = new Dictionary<int, int>(); var T2 = new Dictionary<int, List<string>>(); var B3 = new Dictionary<int, int>();
				Console.SetOut( TextWriter.Null );
				try { _Merge( With( Flips ), sStore, null, nVol, sWorld, false, B3, T2 ); s_NoNeeds.Add( nVol ); _Merge( With( Flips ), sStore, null, nVol, sWorld, false, B2, T2 ); } finally { Console.SetOut( Con ); }
				Console.WriteLine( "  volume {0} without the needs: {1} -> {2}", nVol, B3[nVol], B2[nVol] );
				if( B2[nVol] >= B3[nVol] ) s_NoNeeds.Remove( nVol );
			}
			if( Flips.Count > 0 ) Console.WriteLine( \"{0}: turned over"""),
("		static void _MergeAll(","		static HashSet<int> s_NoNeeds = new HashSet<int>();\n		static void _MergeAll("),
("bRead && nPass < 6; nPass++ ) {","bRead && nPass < 6 && !s_NoNeeds.Contains( nVol ); nPass++ ) {"),
])
