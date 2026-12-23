//////////////////////////////////////////////////////////////////////////////////////
// ListCache.cs - what the search of a display list's order found, kept: the same search is not made twice.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// StripOrder.Solve gives the same order from the same list, collision triangles, wanted sums, seed and settings.  The
// passes over a mesh ask it again and again (a segment's lists, a material's), and a full run asks what the run before
// asked, where only a later pass has changed.  So each answer is kept under a hash of all it was given:
//   - in memory for the mesh at hand;
//   - with a folder (lmtools meshes --listcache <folder>) in a file a mesh, for the next run.  The searches' own source is
//     part of the hash (searchhash.txt beside the exe, written by build.ps1), so a changed search asks everything anew;
//   - --listcacheright: an order kept by another version of the searches is taken too, where it is right in everything
//     asked (strips, indices, first uses, collision data, sum): only the lists not right are searched with the new one.
// An answer the search came to without once asking for the sum does for every sum (a list left is left whatever the sum).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/22/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Unpasm {

	static partial class Decompile {
		public static bool ListMemo = true;			// (--nolistmemo)
		public static string ListCacheDir;			// (--listcache)
		public static bool ListCacheRight;			// (--listcacheright)
		public static int ListAsked, ListKept, ListKeptRight;
		// (set by a caller whose sum has no spec: what else its answer depends on; and the orders its sum looks out for, kept with the answer)
		static ulong _ExtraKey;
		static List<List<int[]>> _SolveCands;

		class _Kept {
			public int[] Order;						// (triangle * 3 + turn, or null: none found)
			public string Note = "", Prefix = "";
			public int[] Counts;
			public List<int[]> Cands = new List<int[]>();
		}
		static Dictionary<ulong, _Kept> _KeptOf = new Dictionary<ulong, _Kept>();
		static HashSet<ulong> _KeptNew = new HashSet<ulong>();
		static XbMesh _KeptMesh;
		static ulong _nKeptVersion;
		static FieldInfo[] _KeptCounters;

		struct _Fnv {
			public ulong H;
			public void Add( int n ) { H = (H ^ (uint)n) * 0x9E3779B97F4A7C15UL; H ^= H >> 31; }
			public void Add( ulong n ) { Add( (int)n ); Add( (int)(n >> 32) ); }
			public void Add( float f ) { Add( BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 ) ); }
			public void Add( Vec3 p ) { Add( p.X ); Add( p.Y ); Add( p.Z ); }
			public void Add( string s ) { foreach( char c in s ) Add( (int)c ); Add( s.Length ); }
		}
		// Before the first mesh: the settings of the searches (their public fields as they stand; the counters are all 0) and their source...
		public static void ListCacheOpen( string sSearchHash ) {
			_Fnv h = new _Fnv { H = 17 };
			foreach( Type t in new[] { typeof( StripOrder ), typeof( StripInvert ), typeof( StripSim ), typeof( NvStrip ) } ) {
				foreach( FieldInfo f in t.GetFields( BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly ).OrderBy( f => f.Name, StringComparer.Ordinal ) ) {
					if( !f.FieldType.IsPrimitive ) continue;
					h.Add( t.Name + "." + f.Name + "=" + Convert.ToString( f.GetValue( null ), CultureInfo.InvariantCulture ) );
				}
			}
			foreach( System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>().OrderBy( e => (string)e.Key, StringComparer.Ordinal ) ) {
				string s = (string)e.Key;
				if( s.StartsWith( "UNPASM_" ) && !s.Contains( "DIAG" ) && s != "UNPASM_TIMES" && s != "UNPASM_SAMPLE" && s != "UNPASM_RUNCHECK" ) h.Add( s + "=" + e.Value );
			}
			// (of the decompiler's own only what the orders looked out for hang on: all else comes in with what is asked)
			h.Add( JointSegSum ? JointCands : 0 );
			h.Add( sSearchHash );
			_nKeptVersion = h.H;
		}
		static FieldInfo[] _Counters() {
			if( _KeptCounters == null ) _KeptCounters = new[] { typeof( StripOrder ), typeof( StripInvert ) }.SelectMany( t => t.GetFields( BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly ) )
				.Where( f => f.FieldType == typeof( int ) && !f.IsLiteral && !f.IsInitOnly && f.Name != "LoOverride" && f.Name != "LastLo" ).OrderBy( f => f.DeclaringType.Name + "." + f.Name, StringComparer.Ordinal ).ToArray();
			return _KeptCounters;
		}

		static void _KeptBegin( XbMesh Mesh ) {
			if( _KeptMesh == Mesh ) return;
			_KeptMesh = Mesh;
			StripInvert.NoneClear();
			StripOrder.OldClear();
			_KeptOf.Clear();
			_KeptNew.Clear();
			if( ListCacheDir == null ) return;
			string sFile = Path.Combine( ListCacheDir, (Mesh.EntryName ?? Mesh.Name).ToLowerInvariant() + ".txt" );
			if( !File.Exists( sFile ) ) return;
			Func<string, int[]> Ints = s => s == "" ? new int[0] : s.Split( ' ' ).Select( x => int.Parse( x, CultureInfo.InvariantCulture ) ).ToArray();
			string[] asLines;
			try { asLines = File.ReadAllLines( sFile ); } catch( IOException ) { return; } catch( UnauthorizedAccessException ) { return; }
			foreach( string sLine in asLines ) {
				string[] a = sLine.Split( '\t' );
				if( a.Length < 6 ) continue;
				_Kept k = new _Kept { Order = a[1] == "-" ? null : Ints( a[1] ), Counts = Ints( a[2] ), Note = a[3], Prefix = a[4] };
				if( a[5] != "" ) k.Cands.AddRange( a[5].Split( '|' ).Select( Ints ) );
				_KeptOf[ulong.Parse( a[0], NumberStyles.HexNumber )] = k;
			}
		}
		// (after a mesh: its file with what was asked this time, the entries of other versions kept while there are few)
		static void _KeptEnd( XbMesh Mesh ) {
			if( ListCacheDir != null && _KeptMesh == Mesh && _KeptNew.Count > 0 ) {
				Func<int[], string> Text = an => string.Join( " ", an );
				Directory.CreateDirectory( ListCacheDir );
				string sFile = Path.Combine( ListCacheDir, (Mesh.EntryName ?? Mesh.Name).ToLowerInvariant() + ".txt" ), sNew = sFile + "." + System.Diagnostics.Process.GetCurrentProcess().Id;
				File.WriteAllLines( sNew, _KeptOf.Select( q => q.Key.ToString( "x16" ) + "\t" + (q.Value.Order == null ? "-" : Text( q.Value.Order )) + "\t" + Text( q.Value.Counts ) + "\t"
					+ q.Value.Note.Replace( '\t', ' ' ) + "\t" + q.Value.Prefix + "\t" + string.Join( "|", q.Value.Cands.Select( Text ) ) ) );
				// (put in its place whole: another process may read or write the same mesh's, a stand-in's parts)
				try {
					if( File.Exists( sFile ) ) File.Replace( sNew, sFile, null ); else File.Move( sNew, sFile );
				} catch( IOException ) { File.Delete( sNew ); } catch( UnauthorizedAccessException ) { File.Delete( sNew ); }
			}
			_KeptMesh = null;
			_KeptOf.Clear();
			_KeptNew.Clear();
		}

		// (an order by the list's triangles; null where it has others)
		static int[] _OrderCode( List<int[]> P, Dictionary<ulong, List<int>> At, List<int[]> VBTris ) {
			Dictionary<ulong, int> Next = new Dictionary<ulong, int>();
			int[] an = new int[P.Count];
			for( int i = 0; i < P.Count; i++ ) {
				int[] f = P[i];
				ulong nKey = _RotKeyN( f[0], f[1], f[2] );
				List<int> L;
				int n;
				if( !At.TryGetValue( nKey, out L ) ) return null;
				Next.TryGetValue( nKey, out n );
				if( n >= L.Count ) return null;
				Next[nKey] = n + 1;
				an[i] = L[n] * 3 + Array.IndexOf( VBTris[L[n]], f[0] );
			}
			return an;
		}
		static List<int[]> _OrderOf( int[] an, List<int[]> VBTris ) {
			return an.Select( c => { int[] f = VBTris[c / 3]; int r = c % 3; return new[] { f[r], f[(r + 1) % 3], f[(r + 2) % 3] }; } ).ToList();
		}
		static void _AddSpec( ref _Fnv h, StripInvert.SumSpec s, int[] anV ) {
			if( s == null ) { h.Add( 0 ); return; }
			h.Add( s.What );
			h.Add( s.SX ); h.Add( s.SY ); h.Add( s.SZ ); h.Add( s.Mul ); h.Add( s.Want );
			h.Add( s.After == null ? -1 : s.After.Length );
			if( s.After != null ) foreach( Vec3 p in s.After ) h.Add( p );
			foreach( int v in anV ) { Vec3? p = s.PosOf( v ); if( p == null ) h.Add( 1 ); else h.Add( p.Value ); }
		}

		// StripOrder.Solve, or its answer where it was asked the same before...
		static List<int[]> _SolveKept( XbMesh Mesh, XbCluster c, List<int[]> VBTris, List<int[]> ListFaces, List<int[]> StripFaces, int nBudget, int nSeed, Func<Func<int[], int[]>> MakeChain, Func<List<int[]>, bool> Sum ) {
			ListAsked++;
			if( !ListMemo || StripOrder.OpenOnly || s_bCollectOnly || (Sum != null && StripInvert.Specs == null) || (_ExtraSum != null && _ExtraSpec == null && _ExtraKey == 0) ) return StripOrder.Solve( ListFaces, StripFaces, nBudget, nSeed, null, MakeChain, Sum );
			_KeptBegin( Mesh );
			int[] anV = VBTris.SelectMany( f => f ).Distinct().OrderBy( v => v ).ToArray();
			// (what is asked: the list, its strips, the collision triangles its faces are dealt, its vertices' places; then the sum; then by whom)
			_Fnv h = new _Fnv { H = 29 };
			h.Add( ListFaces.Count );
			foreach( int[] f in VBTris ) foreach( int v in f ) h.Add( v );
			foreach( int[] st in StripOrder.TargetStrips ) { h.Add( st.Length ); foreach( int v in st ) h.Add( v ); }
			h.Add( StripOrder.LoOverride );
			h.Add( (StripOrder.UseInvert ? 1 : 0) + (StripOrder.FirstUseWanted ? 2 : 0) );
			if( MakeChain == null ) h.Add( -1 );
			else {
				_CollFaces C = _CollOf( Mesh, c );
				foreach( int[] f in VBTris ) {
					_CollFace F;
					if( !C.ByFace.TryGetValue( _RotKeyN( f[0], f[1], f[2] ), out F ) ) { h.Add( -2 ); continue; }
					h.Add( F.T.Length );
					foreach( int[] a in F.T ) { h.Add( a[0] ); h.Add( a[1] ); h.Add( a[2] ); }
				}
			}
			foreach( int v in anV ) { Vec3? p = StripInvert.PosOf( v ); if( p != null ) h.Add( p.Value ); }
			ulong nList = h.H;
			h.Add( Sum == null ? 0 : 1 );
			if( Sum != null ) {
				h.Add( StripInvert.Specs.Count );
				foreach( StripInvert.SumSpec s in StripInvert.Specs ) _AddSpec( ref h, s, anV );
				h.Add( _ExtraSum == null ? 1 : _ExtraSpec != null ? 2 : 3 );
				h.Add( _ExtraKey );
				h.Add( _SolveCands != null ? 1 : 0 );
			}
			ulong nAsked = h.H;
			Func<ulong, ulong> Mine = n => { _Fnv g = new _Fnv { H = n }; g.Add( _nKeptVersion ); g.Add( nBudget ); g.Add( nSeed ); return g.H; };
			ulong nExact = Mine( nAsked ), nAny = Mine( nList + 1 ), nRight = nAsked + 2;
			_Kept k;
			bool bRight = false;
			if( !_KeptOf.TryGetValue( nExact, out k ) && !_KeptOf.TryGetValue( nAny, out k ) && ListCacheRight ) bRight = _KeptOf.TryGetValue( nRight, out k );
			FieldInfo[] aF = _Counters();
			int[] anWas = aF.Select( f => (int)f.GetValue( null ) ).ToArray();
			if( k != null && (k.Counts.Length == aF.Length || bRight) ) {
				// (the stripper's measures set for the list, as after a search)
				List<int[]> P0 = k.Order == null ? null : _OrderOf( k.Order, VBTris );
				bool bOpen = StripOrder.OpenOnly;
				StripOrder.OpenOnly = true;
				StripOrder.Solve( ListFaces, StripFaces, nBudget, nSeed, P0 ?? VBTris, null, null );
				StripOrder.OpenOnly = bOpen;
				bool bTake = !bRight || (P0 != null && StripOrder.Perfect( P0 ) && StripOrder.IndicesRight( P0 ) && (MakeChain == null || _SegCollOrderOk( Mesh, c, P0 )) && (Sum == null || Sum( P0 )));
				for( int i = 0; i < aF.Length; i++ ) aF[i].SetValue( null, anWas[i] + (bTake && k.Counts.Length == aF.Length ? k.Counts[i] : 0) );
				if( bTake ) {
					if( bRight ) ListKeptRight++; else ListKept++;
					StripOrder.InvertNote = k.Note;
					StripOrder.LastPrefix = k.Prefix;
					if( _SolveCands != null ) foreach( int[] an in k.Cands ) _SolveCands.Add( _OrderOf( an, VBTris ) );
					return P0;
				}
			}
			bool bAsked = false;
			string sPrefix = StripOrder.LastPrefix;
			Func<List<int[]>, bool> SumC = Sum == null ? Sum : (O => { bAsked = true; return Sum( O ); });
			List<int[]> P = StripOrder.Solve( ListFaces, StripFaces, nBudget, nSeed, null, MakeChain, SumC );
			k = new _Kept { Note = StripOrder.InvertNote, Prefix = StripOrder.LastPrefix, Counts = aF.Select( ( f, i ) => (int)f.GetValue( null ) - anWas[i] ).ToArray() };
			Dictionary<ulong, List<int>> At = new Dictionary<ulong, List<int>>();
			for( int t = 0; t < VBTris.Count; t++ ) {
				ulong nKey = _RotKeyN( VBTris[t][0], VBTris[t][1], VBTris[t][2] );
				List<int> L;
				if( !At.TryGetValue( nKey, out L ) ) At[nKey] = L = new List<int>();
				L.Add( t );
			}
			if( P != null && (k.Order = _OrderCode( P, At, VBTris )) == null ) return P;
			if( _SolveCands != null ) foreach( List<int[]> O in _SolveCands ) { int[] an = _OrderCode( O, At, VBTris ); if( an == null ) return P; k.Cands.Add( an ); }
			_KeptOf[nExact] = k; _KeptNew.Add( nExact );
			// (the sum never asked for: the same whatever it is; none found without one: no order came so far that one would have been)
			if( Sum == null ? P == null : !bAsked ) { _KeptOf[nAny] = k; _KeptNew.Add( nAny ); }
			if( ListCacheDir != null && P != null && StripOrder.Perfect( P ) && StripOrder.IndicesRight( P ) && (MakeChain == null || _SegCollOrderOk( Mesh, c, P )) && (Sum == null || Sum( P )) ) { _KeptOf[nRight] = k; _KeptNew.Add( nRight ); }
			return P;
		}
	}
}
