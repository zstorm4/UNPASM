p='core/KindOrder.cs';s=open(p,encoding='utf-8').read()
a=s.index("		// Whether the volumes' sequences all fit one order;");b=s.index("		// The world's materials as pasm's one kong segment had them (see")
s=s[:a]+'''		// How many kinds lie on circles when each volume's sequence has to hold in one order; Stuck marks them...
		static int _Circles( List<int[]> Seqs, int nKinds, bool[] Stuck ) {
			var To = new List<int>[nKinds];
			foreach( int[] q in Seqs ) for( int i = 1; i < q.Length; i++ ) { if( To[q[i - 1]] == null ) To[q[i - 1]] = new List<int>(); To[q[i - 1]].Add( q[i] ); }
			// (Tarjan, without recursion)
			int[] anNum = new int[nKinds], anLow = new int[nKinds], anNext = new int[nKinds]; bool[] abOn = new bool[nKinds];
			var Path = new Stack<int>(); var Call = new Stack<int>();
			int nNum = 0, nStuck = 0;
			for( int r = 0; r < nKinds; r++ ) {
				if( anNum[r] != 0 ) continue;
				Call.Push( r );
				while( Call.Count > 0 ) {
					int k = Call.Peek();
					if( anNum[k] == 0 ) { anNum[k] = anLow[k] = ++nNum; Path.Push( k ); abOn[k] = true; }
					bool bDown = false;
					for( ; To[k] != null && anNext[k] < To[k].Count; anNext[k]++ ) {
						int t = To[k][anNext[k]];
						if( anNum[t] == 0 ) { Call.Push( t ); bDown = true; break; }
						if( abOn[t] ) anLow[k] = Math.Min( anLow[k], anLow[t] );
					}
					if( bDown ) continue;
					Call.Pop();
					if( anLow[k] != anNum[k] ) continue;
					int nSize = 0, x;
					var Group = new List<int>();
					do { x = Path.Pop(); abOn[x] = false; Group.Add( x ); nSize++; } while( x != k );
					if( nSize < 2 ) continue;
					nStuck += nSize;
					if( Stuck != null ) foreach( int g in Group ) Stuck[g] = true;
				}
			}
			return nStuck;
		}

		// The one order the sequences leave, first come first where they leave it open...
		static List<int> _Order( List<int[]> Seqs, int nKinds ) {
			var To = new HashSet<int>[nKinds]; int[] anIn = new int[nKinds], anRank = new int[nKinds]; var At = new List<int>();
			for( int i = 0; i < nKinds; i++ ) { To[i] = new HashSet<int>(); anRank[i] = -1; }
			foreach( int[] q in Seqs ) for( int i = 0; i < q.Length; i++ ) {
				if( anRank[q[i]] < 0 ) { anRank[q[i]] = At.Count; At.Add( q[i] ); }
				if( i > 0 && To[q[i - 1]].Add( q[i] ) ) anIn[q[i]]++;
			}
			var Free = new SortedSet<int>( At.Where( k => anIn[k] == 0 ).Select( k => anRank[k] ) );
			var Out = new List<int>();
			while( Free.Count > 0 ) {
				int k = At[Free.Min]; Free.Remove( Free.Min ); Out.Add( k );
				foreach( int t in To[k] ) if( --anIn[t] == 0 ) Free.Add( anRank[t] );
			}
			return Out;
		}

		// Where the volumes agree on no order, one of the kinds is two that differ in something the master does not keep.  The kind
		// whose parting leaves the fewest others on circles is parted, each volume's put to the first copy that fits; Seqs is changed,
		// Base gets each new kind's own...
		static bool _Part( List<int[]> Seqs, List<int> Base ) {
			for( int nRound = 0; nRound < 60; nRound++ ) {
				bool[] Stuck = new bool[Base.Count];
				int nStuck = _Circles( Seqs, Base.Count, Stuck );
				if( nStuck == 0 ) return true;
				int nBest = -1, nBestLeft = int.MaxValue, nBestCopies = 0; int[] Best = null;
				for( int k = 0; k < Base.Count; k++ ) {
					if( !Stuck[k] ) continue;
					var Now = Seqs.Select( q => q.Contains( k ) ? q.Where( x => x != k ).ToArray() : q ).ToList();
					int nLeft = _Circles( Now, Base.Count, null );
					if( nLeft > nBestLeft ) continue;
					int[] Copy = new int[Seqs.Count]; int nCopies = 1;
					for( int v = 0; v < Seqs.Count; v++ ) {
						int nAt = Array.IndexOf( Seqs[v], k );
						if( nAt < 0 ) continue;
						int c = 0;
						for( ; ; c++ ) {
							int[] q = Seqs[v].ToArray(); q[nAt] = c == 0 ? k : Base.Count + c - 1; Now[v] = q;
							if( c >= nCopies || _Circles( Now, Base.Count + nCopies, null ) <= nLeft ) break;
						}
						Copy[v] = c; nCopies = Math.Max( nCopies, c + 1 );
					}
					if( nCopies > 1 && (nLeft < nBestLeft || nCopies < nBestCopies) ) { nBest = k; Best = Copy; nBestLeft = nLeft; nBestCopies = nCopies; }
				}
				if( nBest < 0 ) return false;
				int nFirst = Base.Count;
				for( int c = 1; c < nBestCopies; c++ ) Base.Add( Base[nBest] );
				for( int v = 0; v < Seqs.Count; v++ ) if( Best[v] > 0 ) { int nAt = Array.IndexOf( Seqs[v], nBest ); if( nAt >= 0 ) { Seqs[v] = Seqs[v].ToArray(); Seqs[v][nAt] = nFirst + Best[v] - 1; } }
			}
			return false;
		}

'''+s[b:]
a=s.index("			Func<List<List<string>>> Names = ");b=s.index("			// (undrawn materials with no place: last)")
s=s[:a]+'''			// (one of a kind a volume: an undrawn kind the decompiler wrote as two is one again, at its first place; a drawn one is another kind)
			foreach( Mat a in L ) a.Name = a.Kind;
			int nSplit = 0;
			for( int v = 0; v < Seqs.Count; v++ ) {
				var One = new List<Mat>();
				foreach( Mat a in Seqs[v] ) {
					int n = One.Count( x => x.Kind == a.Kind );
					if( n > 0 && a.Compiled < 0 ) continue;
					if( n > 0 ) { a.Name = a.Kind + "~" + n; nSplit++; }
					One.Add( a );
				}
				Seqs[v] = One;
			}
			var Num = new Dictionary<string, int>(); var Names = new List<string>();
			foreach( var q in Seqs ) foreach( Mat a in q ) if( !Num.ContainsKey( a.Name ) ) { Num[a.Name] = Names.Count; Names.Add( a.Name ); }
			var Nums = Seqs.Select( q => q.Select( a => Num[a.Name] ).ToArray() ).ToList();
			var Base = Enumerable.Range( 0, Names.Count ).ToList();
			if( !_Part( Nums, Base ) ) return "kinds: no one order of the materials found; left as they were";
			int nWhole = Names.Count;
			for( int k = nWhole; k < Base.Count; k++ ) {
				Names.Add( Names[Base[k]] + "~s" + k ); nSplit++;
				if( s_bSay ) { Mat a = L.First( x => x.Name == Names[Base[k]] ); Console.WriteLine( "  parted: {0}/{1}{2}", a.Tex, a.M.Commands.ShaderNum, a.Compiled < 0 ? " undrawn" : "" ); }
			}
			for( int v = 0; v < Seqs.Count; v++ ) for( int i = 0; i < Seqs[v].Count; i++ ) Seqs[v][i].Name = Names[Nums[v][i]];
			var Order = _Order( Nums, Names.Count ).Select( k => Names[k] ).ToList();
'''+s[b:]
s=s.replace("	static class KindOrder {\n","	static class KindOrder {\n		public static bool s_bSay = false;		// (the kinds parted, told)\n",1)
open(p,'w',encoding='utf-8').write(s)
