//////////////////////////////////////////////////////////////////////////////////////
// StandInData.cs - a stand-in's own segments, materials and triangles (standinrecipes.csv, -data).
//
// Retail's worlds were baked with meshes the master no longer holds, or holds in a newer version.  Most of such a mesh is
// still there: Research 1's RAT is GRMRRata_00 and grmrturret1 cut into other segments and drawn in another order, and
// Repair 1's door fills an opening its world still has.  Meshes\standin_<placed mesh>.txt says how the mesh is made of that,
// line by line:
//
//   standin <placed mesh> <vertices>		(how many the drawn meshes give, as standins.csv builds the stand-in: a check)
//   seg <name> <like> <bone> [left|right]	(a new segment, a name's spaces written ~; the number of the segment it is made as;
//											the bone it hangs on; left or right: of a mirrored mesh of points)
//   mtl <segment>.<material> <lod> <flags> [<set>]	(a material as that one's, with these; its triangles follow)
//
// A mesh of the drawn meshes' triangles (_Corners).  Their vertices and triangles are counted through all segments and
// materials, from 0; the new vertices are numbered as the triangles first name them.
//
//   turn <name> <9 values, by rows> <x> <y> <z>	(place = M p + this, normal = M n)
//   as <name>|-							(what follows in the segment is turned so, or no longer)
//   move <x> <y> <z>						(what follows in the segment is moved)
//   tri <a>[-<b>][/<r>] ...				(those triangles, from corner r)
//   cor <corner> <corner> <corner>		(a triangle by its corners: place[/normal[/uv]], vertex numbers; x before one mirrors it
//											in x; +u[,v] after the uv is added to it; * at the end: a vertex apart)
//   same <a>=<b> ...						(vertex a is read as b)
//   share <a> ...							(a material's vertices are those of its set, 0 or 1: these are one in both)
//   paint <colour> <set>|- <a>[-<b>] ...	(these vertices' colour, grey)
//   snap <distance> <x> <y> <z> ...		(a corner turned by "hatch" goes to the listed place within that distance)
//   smooth <degrees>|off					(the triangles that follow: normals worked out afresh, over those within the angle)
//   pipe <a> <x> <u> <b> <x> <u> <v> <k> <vertex> ...	(two rings about the x axis' direction, corners <a>0..<a>n and <b>0..<b>n: the n
//											vertices' (y, z) drawn k times out from their middle, at x; uv (u, v + i / n); the rest as that vertex's)
//   face <corner>.<corner>.<corner> ...	(triangles of those corners)
//
// A mesh of points (_Points): each with a left and a right place (x, y), and depths.
//
//   depth <n> <z>
//   opening <world> <object> <point> <x> <y> ...	(the corner of that world's geometry nearest (x, y), left: -x, in the first
//											placement's own space, within 1.5 depths of its plane)
//   shrink <f> <x> <y> <point> <of> ...	(a point = that one drawn towards (x, y))
//   point|pointl|pointr <point> <x> <y> ...	(both halves, the left one's x turned round but for g h i j m n, on the centre line;
//											the left's; the right's)
//   colour <r> <g> <b>
//   face <degrees> <corner>.<corner>.<corner> ...	(a corner: point, depth, side + or -, and ' for a second vertex there; normals over
//											the material's faces of the same degrees at that corner, within them)
//
// Everything is worked out in doubles and written as floats.  Places that differ by a few millionths do so on purpose: pasm
// makes one vertex of those equal in everything, and the vertex colours a world holds would no longer fit.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/29/26 Claude      Created (LC2's recipes; R1S's pipe).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class StandInData {
		class _Turn { public double[] M = { 1, 0, 0, 0, 1, 0, 0, 0, 1 }, Move = new double[3]; }

		// A triangle's corner: what it is known by (corners known alike are one vertex), and the vertex...
		class _Corner { public string Key; public int From = -1; public ApeVert V; public double Smooth = -1; }

		class _Mtl { public ApeMaterial M; public int Set; public List<_Corner[]> Tris = new List<_Corner[]>(); public List<_Face> Faces = new List<_Face>(); }

		class _Face { public double Degrees; public string[] Corners; public double[][] P; public double[] N; }

		class _Seg {
			public ApeSegment S;
			public ApeVert Like;
			public int Bone, Side;
			public List<_Mtl> Mtls = new List<_Mtl>();
			public Dictionary<int, int> Same = new Dictionary<int, int>();
			public HashSet<int> Share = new HashSet<int>();
			public Dictionary<string, float> Paint = new Dictionary<string, float>();		// ("<set> <vertex>")
		}

		static double _D( string s ) { return double.Parse( s, CultureInfo.InvariantCulture ); }
		static int _I( string s ) { return int.Parse( s, CultureInfo.InvariantCulture ); }

		public static void Apply( ApeFile Ape, StandInRecipe r, Func<IEnumerable<XbWorld>> Worlds ) {
			string sPath = Path.Combine( MeshOrders.Folder ?? Path.Combine( AppDomain.CurrentDomain.BaseDirectory, "Meshes" ), "standin_" + r.Placed.ToLowerInvariant() + ".txt" );
			if( !File.Exists( sPath ) ) {
				Console.WriteLine( "unpasm: {0}: {1} not found: written as the drawn mesh", r.Placed, sPath );
				return;
			}
			List<ApeVert> Old = Ape.Segments.SelectMany( s => s.Verts ).ToList();
			List<int[]> OldTris = new List<int[]>();
			int nBase = 0;
			foreach( ApeSegment s in Ape.Segments ) {
				foreach( ApeMaterial m in s.Materials ) {
					int nAt = nBase;
					OldTris.AddRange( MeshOrders.TrisOf( s, m ).Select( t => t.Select( i => (int)i + nAt ).ToArray() ) );
				}
				nBase += s.Verts.Count;
			}
			Dictionary<string, _Turn> Turns = new Dictionary<string, _Turn> { { "-", new _Turn() } };
			Dictionary<string, double[]> Points = new Dictionary<string, double[]>();		// ("<point>-" left, "<point>+" right)
			Dictionary<string, double> Depths = new Dictionary<string, double>();
			Dictionary<string, ApeVert> Rings = new Dictionary<string, ApeVert>();
			List<double[]> Snaps = new List<double[]>();
			double dSnap = 0, dSmooth = -1;
			double[] adMove = new double[3];
			float[] afColour = { 1, 1, 1 };
			string sTurn = "-";
			List<_Seg> Segs = new List<_Seg>();
			_Seg Seg = null;
			int nLine = 0;
			// (the recipe was made for the Xbox mst's drawn meshes: another mst's, e.g. a GameCube disc's, with other vertex counts,
			// gets the plain drawn mesh, as before the recipe, and not a failed step)...
			string sCount = File.ReadLines( sPath ).Select( x => x.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries ) ).Where( x => x.Length > 2 && x[0] == "standin" ).Select( x => x[2] ).FirstOrDefault();
			if( sCount != null && _I( sCount ) != Old.Count ) {
				Console.WriteLine( "unpasm: {0}: {1} is for {2} vertices, the drawn meshes here give {3}: written as the drawn mesh", r.Placed, sPath, sCount, Old.Count );
				return;
			}
			foreach( string sLine in File.ReadLines( sPath ) ) {
				nLine++;
				string[] a = sLine.Split( new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries );
				if( a.Length == 0 || a[0].StartsWith( "#" ) ) {
					continue;
				}
				try {
					switch( a[0] ) {
						case "standin":
							if( _I( a[2] ) != Old.Count ) {
								throw new FormatException( string.Format( "for {0} vertices, the drawn meshes give {1}", a[2], Old.Count ) );
							}
							break;
						case "seg":
							ApeSegment From = Ape.Segments[_I( a[2] )];
							Seg = new _Seg { S = new ApeSegment { Name = a[1].Replace( '~', ' ' ), Skinned = From.Skinned, Unused = From.Unused }, Like = From.Verts[0], Bone = _I( a[3] ), Side = a.Length > 4 && a[4] == "left" ? -1 : 1 };
							Segs.Add( Seg );
							sTurn = "-"; dSmooth = -1; adMove = new double[3];
							break;
						case "mtl":
							int[] an = a[1].Split( '.' ).Select( _I ).ToArray();
							ApeMaterial m = _Copy( Ape.Segments[an[0]].Materials[an[1]] );
							m.LODIndex = ushort.Parse( a[2] );
							m.Flags = uint.Parse( a[3] );
							Seg.Mtls.Add( new _Mtl { M = m, Set = a.Length > 4 ? _I( a[4] ) : 0 } );
							break;
						case "turn":
							Turns[a[1]] = new _Turn { M = a.Skip( 2 ).Take( 9 ).Select( _D ).ToArray(), Move = new[] { _D( a[11] ), _D( a[12] ), _D( a[13] ) } };
							break;
						case "as":
							if( !Turns.ContainsKey( a[1] ) ) {
								throw new FormatException( "no turn " + a[1] );
							}
							sTurn = a[1];
							break;
						case "move":
							adMove = new[] { _D( a[1] ), _D( a[2] ), _D( a[3] ) };
							break;
						case "smooth":
							dSmooth = a[1] == "off" ? -1 : _D( a[1] );
							break;
						case "snap":
							dSnap = _D( a[1] );
							for( int i = 2; i < a.Length; i += 3 ) {
								Snaps.Add( new[] { _D( a[i] ), _D( a[i + 1] ), _D( a[i + 2] ) } );
							}
							break;
						case "same":
							foreach( string s in a.Skip( 1 ) ) {
								Seg.Same[_I( s.Split( '=' )[0] )] = _I( s.Split( '=' )[1] );
							}
							break;
						case "share":
							Seg.Share.UnionWith( a.Skip( 1 ).Select( _I ) );
							break;
						case "paint":
							foreach( int i in a.Skip( 3 ).SelectMany( _Range ) ) {
								foreach( string sSet in a[2] == "-" ? new[] { "0", "1" } : new[] { a[2] } ) {
									Seg.Paint[sSet + " " + i] = (float)_D( a[1] );
								}
							}
							break;
						case "tri":
							foreach( string s in a.Skip( 1 ) ) {
								string[] asTurn = s.Split( '/' );
								int nFirst = asTurn.Length > 1 ? _I( asTurn[1] ) : 0;
								foreach( int i in _Range( asTurn[0] ) ) {
									_AddTri( Seg, Enumerable.Range( 0, 3 ).Select( k => OldTris[i][(nFirst + k) % 3].ToString( CultureInfo.InvariantCulture ) ), Old, sTurn, Turns[sTurn], adMove, dSnap, Snaps, dSmooth );
								}
							}
							break;
						case "cor":
							if( a.Length != 4 ) {
								throw new FormatException( "not three corners" );
							}
							_AddTri( Seg, a.Skip( 1 ), Old, sTurn, Turns[sTurn], adMove, dSnap, Snaps, dSmooth );
							break;
						case "pipe":
							_Pipe( a, Old, Rings );
							break;
						case "depth":
							Depths[a[1]] = _D( a[2] );
							break;
						case "opening":
							_Opening( a, Points, 1.5 * Depths.Values.Max(), Worlds );
							break;
						case "shrink":
							double f = _D( a[1] ), cx = _D( a[2] ), cy = _D( a[3] );
							for( int i = 4; i < a.Length; i += 2 ) {
								foreach( string sSide in new[] { "-", "+" } ) {
									double[] p = Points[a[i + 1] + sSide];
									Points[a[i] + sSide] = new[] { cx + f * (p[0] - cx), cy + f * (p[1] - cy) };
								}
							}
							break;
						case "point":
						case "pointl":
						case "pointr":
							for( int i = 1; i < a.Length; i += 3 ) {
								double x = _D( a[i + 1] ), y = _D( a[i + 2] );
								if( a[0] != "pointr" ) {
									Points[a[i] + "-"] = new[] { a[0] == "point" && "ghijmn".IndexOf( a[i], StringComparison.Ordinal ) < 0 ? -x : x, y };
								}
								if( a[0] != "pointl" ) {
									Points[a[i] + "+"] = new[] { x, y };
								}
							}
							break;
						case "colour":
							afColour = a.Skip( 1 ).Take( 3 ).Select( s => (float)_D( s ) ).ToArray();
							break;
						case "face":
							if( a[1].Contains( "." ) ) {
								// (corners of a pipe's rings)
								foreach( string s in a.Skip( 1 ) ) {
									Seg.Mtls.Last().Tris.Add( s.Split( '.' ).Select( c => new _Corner { Key = "ring " + c, V = _Copy( Rings[c], Seg.Bone ) } ).ToArray() );
								}
								break;
							}
							string sHalf = Seg.Side < 0 ? "-" : "+";
							foreach( string s in a.Skip( 2 ) ) {
								string[] asCor = s.Split( '.' );
								double[][] p = asCor.Select( c => new[] { Points[c.Substring( 0, 1 ) + sHalf][0], Points[c.Substring( 0, 1 ) + sHalf][1], Depths[c.Substring( 1, 1 )] * (c[2] == '+' ? 1 : -1) } ).ToArray();
								Seg.Mtls.Last().Faces.Add( new _Face { Degrees = _D( a[1] ), Corners = asCor, P = p, N = _Normal( p ) } );
							}
							break;
						default:
							throw new FormatException( "what is \"" + a[0] + "\"?" );
					}
				} catch( Exception e ) {
					throw new FormatException( string.Format( "{0}, line {1}: {2}", sPath, nLine, e.Message ), e );
				}
			}
			foreach( _Seg g in Segs ) {
				if( g.Mtls.Any( m => m.Faces.Count > 0 ) ) {
					_Points( g, afColour );
				} else {
					_Corners( g );
				}
			}
			Ape.Segments = Segs.Select( g => g.S ).ToList();
		}

		// "7" or "7-12"...
		static IEnumerable<int> _Range( string s ) {
			int[] an = s.Split( '-' ).Select( _I ).ToArray();
			return Enumerable.Range( an[0], an[an.Length - 1] - an[0] + 1 );
		}

		static void _AddTri( _Seg Seg, IEnumerable<string> Corners, List<ApeVert> Old, string sTurn, _Turn Turn, double[] adMove, double dSnap, List<double[]> Snaps, double dSmooth ) {
			_Corner[] t = Corners.Select( c => _Make( c, Old, Seg, sTurn, Turn, adMove, dSnap, Snaps ) ).ToArray();
			t[0].Smooth = dSmooth;
			Seg.Mtls.Last().Tris.Add( t );
		}

		// One corner of a "tri" or "cor" line (the header)...
		static _Corner _Make( string sCor, List<ApeVert> Old, _Seg Seg, string sTurn, _Turn Turn, double[] adMove, double dSnap, List<double[]> Snaps ) {
			bool bOwn = sCor.EndsWith( "*" );
			string[] p = sCor.TrimEnd( '*' ).Split( '/' );
			string sNorm = p.Length > 1 ? p[1] : p[0];
			string[] asUv = (p.Length > 2 ? p[2] : p[0]).Split( new[] { '+' }, 2 );
			string[] asAdd = asUv.Length > 1 ? asUv[1].Split( ',' ) : new string[0];
			bool bMirrored = p[0][0] == 'x', bMirNorm = sNorm[0] == 'x';
			int i = _I( p[0].TrimStart( 'x' ) ), n = _I( sNorm.TrimStart( 'x' ) ), u = _I( asUv[0].TrimStart( 'x' ) );
			bool bPlain = !bOwn && asAdd.Length == 0 && !bMirrored && !bMirNorm && asUv[0][0] != 'x' && i == n && i == u;
			if( bPlain ) {
				int nSame;
				if( Seg.Same.TryGetValue( i, out nSame ) ) {
					i = nSame;
				}
				n = u = i;
			}
			ApeVert v = _Copy( Old[i], Seg.Bone );
			v.U[0] = Old[u].U[0]; v.V[0] = Old[u].V[0];
			if( asAdd.Length > 0 ) v.U[0] = (float)(v.U[0] + (float)_D( asAdd[0] ));
			if( asAdd.Length > 1 ) v.V[0] = (float)(v.V[0] + (float)_D( asAdd[1] ));
			double[] q = _Times( Turn.M, new double[] { bMirrored ? -v.Pos.X : v.Pos.X, v.Pos.Y, v.Pos.Z } );
			v.Norm = _V( _Times( Turn.M, new double[] { bMirNorm ? -Old[n].Norm.X : Old[n].Norm.X, Old[n].Norm.Y, Old[n].Norm.Z } ) );
			v.Pos = _V( new[] { q[0] + Turn.Move[0] + adMove[0], q[1] + Turn.Move[1] + adMove[1], q[2] + Turn.Move[2] + adMove[2] } );
			if( sTurn == "hatch" && Snaps.Count > 0 ) {
				double[] Best = Snaps.OrderBy( s => _Off( s, v.Pos ) ).First();
				if( _Off( Best, v.Pos ) < dSnap ) {
					v.Pos = _V( Best );
				}
			}
			return new _Corner { Key = sTurn + " " + (bPlain ? i.ToString( CultureInfo.InvariantCulture ) : sCor), From = bPlain && sTurn == "-" ? i : -1, V = v };
		}

		static double _Off( double[] s, Vec3 p ) { return Math.Max( Math.Abs( s[0] - p.X ), Math.Max( Math.Abs( s[1] - p.Y ), Math.Abs( s[2] - p.Z ) ) ); }
		static Vec3 _V( double[] p ) { return new Vec3( (float)p[0], (float)p[1], (float)p[2] ); }
		static double[] _Times( double[] M, double[] p ) {
			return new[] { M[0] * p[0] + M[1] * p[1] + M[2] * p[2], M[3] * p[0] + M[4] * p[1] + M[5] * p[2], M[6] * p[0] + M[7] * p[1] + M[8] * p[2] };
		}
		static double _Dot( double[] a, double[] b ) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
		static double[] _Cross( double[] a, double[] b ) { return new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] }; }
		static double[] _Unit( double[] a ) { double d = Math.Sqrt( _Dot( a, a ) ); return new[] { a[0] / d, a[1] / d, a[2] / d }; }
		static double[] _Less( double[] a, double[] b ) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
		static double[] _Normal( double[][] p ) { return _Unit( _Cross( _Less( p[2], p[0] ), _Less( p[1], p[0] ) ) ); }

		// "pipe <a> <x> <u> <b> <x> <u> <v> <k> <vertex> ..." (the header)...
		static void _Pipe( string[] a, List<ApeVert> Old, Dictionary<string, ApeVert> Rings ) {
			ApeVert[] Of = a.Skip( 9 ).Select( s => Old[_I( s )] ).ToArray();
			int n = Of.Length;
			double dV = _D( a[7] ), dTimes = _D( a[8] ), cy = Of.Sum( v => (double)v.Pos.Y ) / n, cz = Of.Sum( v => (double)v.Pos.Z ) / n;
			for( int nEnd = 1; nEnd <= 4; nEnd += 3 ) {
				for( int i = 0; i <= n; i++ ) {
					ApeVert v = _Copy( Of[i % n], 0 );
					double dy = v.Pos.Y - cy, dz = v.Pos.Z - cz, d = Math.Sqrt( dy * dy + dz * dz );
					v.Pos = _V( new[] { _D( a[nEnd + 1] ), cy + dTimes * dy, cz + dTimes * dz } );
					v.Norm = _V( new[] { 0, dy / d, dz / d } );
					v.U[0] = (float)_D( a[nEnd + 2] ); v.V[0] = (float)(dV + (double)i / n);
					Rings[a[nEnd] + i] = v;
				}
			}
		}

		// The segment of the drawn meshes' triangles: the smoothed ones' normals, then the vertices as the triangles first name them,
		// each set's apart...
		static void _Corners( _Seg g ) {
			var Smooth = g.Mtls.SelectMany( m => m.Tris ).Where( t => t[0].Smooth >= 0 ).Select( t => {
				double[][] p = t.Select( c => new double[] { c.V.Pos.X, c.V.Pos.Y, c.V.Pos.Z } ).ToArray();
				double[] adAngle = Enumerable.Range( 0, 3 ).Select( k => Math.Acos( Math.Max( -1, Math.Min( 1, _Dot( _Unit( _Less( p[(k + 1) % 3], p[k] ) ), _Unit( _Less( p[(k + 2) % 3], p[k] ) ) ) ) ) ) ).ToArray();
				return new { T = t, P = p, N = _Normal( p ), Angle = adAngle };
			} ).ToList();
			List<KeyValuePair<_Corner, double[]>> Norms = new List<KeyValuePair<_Corner, double[]>>();
			foreach( var t in Smooth ) {
				double dCos = Math.Cos( t.T[0].Smooth * Math.PI / 180 );
				for( int k = 0; k < 3; k++ ) {
					double[] n = new double[3];
					foreach( var o in Smooth.Where( o => _Dot( t.N, o.N ) >= dCos ) ) {
						for( int j = 0; j < 3; j++ ) {
							if( _Less( o.P[j], t.P[k] ).All( x => Math.Abs( x ) < 1e-4 ) ) {
								for( int x = 0; x < 3; x++ ) {
									n[x] += o.N[x] * o.Angle[j];
								}
							}
						}
					}
					Norms.Add( new KeyValuePair<_Corner, double[]>( t.T[k], _Unit( n ) ) );
				}
			}
			foreach( KeyValuePair<_Corner, double[]> c in Norms ) {
				ApeVert v = c.Key.V;
				v.Norm = _V( c.Value );
				c.Key.Key = "smooth " + string.Join( " ", new[] { v.Pos.X, v.Pos.Y, v.Pos.Z, v.Norm.X, v.Norm.Y, v.Norm.Z, v.U[0], v.V[0] }.Select( x => ((long)Math.Round( (double)(float)(x * 10000f) )).ToString( CultureInfo.InvariantCulture ) ) );
				c.Key.From = -1;
			}
			Dictionary<string, uint>[] Sets = { new Dictionary<string, uint>(), new Dictionary<string, uint>() };
			foreach( _Mtl m in g.Mtls ) {
				_Add( g, m.M, m.Tris.Count );
				foreach( _Corner c in m.Tris.SelectMany( t => t ) ) {
					uint n;
					if( !Sets[m.Set].TryGetValue( c.Key, out n ) ) {
						float fPaint;
						if( c.From >= 0 && g.Paint.TryGetValue( m.Set + " " + c.From, out fPaint ) ) {
							c.V.R = c.V.G = c.V.B = fPaint;
						}
						Sets[m.Set][c.Key] = n = (uint)g.S.Verts.Count;
						if( c.From >= 0 && g.Share.Contains( c.From ) ) {
							Sets[0][c.Key] = Sets[1][c.Key] = n;
						}
						g.S.Verts.Add( c.V );
					}
					g.S.Indices.Add( n );
				}
			}
		}

		// The segment of points and faces.  The texture place only keeps the vertices apart...
		static void _Points( _Seg g, float[] afColour ) {
			foreach( _Mtl m in g.Mtls ) {
				_Add( g, m.M, m.Faces.Count );
				Dictionary<string, uint> Known = new Dictionary<string, uint>();
				foreach( _Face f in m.Faces ) {
					double dCos = Math.Cos( f.Degrees * Math.PI / 180 ) - 1e-6;
					for( int k = 0; k < 3; k++ ) {
						double[] n = new double[3];
						string sAt = f.Corners[k].Substring( 0, 3 );
						foreach( _Face o in m.Faces.Where( o => o.Degrees == f.Degrees && _Dot( o.N, f.N ) >= dCos && o.Corners.Any( c => c.StartsWith( sAt, StringComparison.Ordinal ) ) ) ) {
							for( int x = 0; x < 3; x++ ) {
								n[x] += o.N[x];
							}
						}
						n = _Unit( n );
						string sKey = f.Corners[k] + " " + string.Join( " ", n.Select( x => ((int)Math.Round( x * 100 )).ToString( CultureInfo.InvariantCulture ) ) );
						uint i;
						if( !Known.TryGetValue( sKey, out i ) ) {
							Known[sKey] = i = (uint)g.S.Verts.Count;
							ApeVert v = _Copy( g.Like, g.Bone );
							v.Pos = _V( f.P[k] );
							v.Norm = _V( n );
							v.R = afColour[0]; v.G = afColour[1]; v.B = afColour[2]; v.A = 1;
							v.U[0] = (i + 1) / 64f; v.V[0] = 0;
							g.S.Verts.Add( v );
						}
						g.S.Indices.Add( i );
					}
				}
			}
		}

		// (the material last in the segment, its triangles about to be added)
		static void _Add( _Seg g, ApeMaterial m, int nTris ) {
			m.FirstIndex = (uint)g.S.Indices.Count;
			m.NumIndices = (uint)(3 * nTris);
			g.S.Materials.Add( m );
		}

		// "opening <world> <object> <point> <x> <y> ..." (the header)...
		static void _Opening( string[] a, Dictionary<string, double[]> Points, double dReach, Func<IEnumerable<XbWorld>> Worlds ) {
			XbWorld w = Worlds == null ? null : Worlds().FirstOrDefault( x => a[1].Equals( x.Name, StringComparison.OrdinalIgnoreCase ) );
			XbShapeInit At = w == null ? null : w.Shapes.FirstOrDefault( s => s.Type == XbWorld.SHAPE_MESH && a[2].Equals( s.MeshName, StringComparison.OrdinalIgnoreCase ) );
			if( At == null ) {
				throw new FormatException( a[2] + " is not placed in " + a[1] );
			}
			Func<Vec3, double[]> D = p => new double[] { p.X, p.Y, p.Z };
			double[] R = D( At.Mtx.Right ), U = D( At.Mtx.Up ), F = D( At.Mtx.Front ), O = D( At.Mtx.Pos );
			double[] UF = _Cross( U, F ), FR = _Cross( F, R ), RU = _Cross( R, U );
			double dDet = _Dot( R, UF );
			// (the world's corners in the placement's space, in the order of their places in the world: the first of the nearest is taken)
			List<double[]> Corners = StandInCut._WorldTris( w ).SelectMany( t => t ).Distinct().OrderBy( p => p.X ).ThenBy( p => p.Y ).ThenBy( p => p.Z )
				.Select( p => _Less( D( p ), O ) ).Select( p => new[] { _Dot( p, UF ) / dDet, _Dot( p, FR ) / dDet, _Dot( p, RU ) / dDet } ).Where( p => Math.Abs( p[2] ) < dReach ).ToList();
			for( int i = 3; i < a.Length; i += 3 ) {
				for( int nSide = -1; nSide <= 1; nSide += 2 ) {
					double x = nSide * _D( a[i + 1] ), y = _D( a[i + 2] ), dBest = 1e30;
					double[] Best = null;
					foreach( double[] p in Corners ) {
						double d = Math.Max( Math.Abs( p[0] - x ), Math.Abs( p[1] - y ) );
						if( d < dBest ) {
							dBest = d;
							Best = p;
						}
					}
					if( dBest >= 0.1 ) {
						throw new FormatException( string.Format( CultureInfo.InvariantCulture, "no corner of {0} at ({1}, {2})", a[1], x, y ) );
					}
					Points[a[i] + (nSide < 0 ? "-" : "+")] = new[] { Best[0], Best[1] };
				}
			}
		}

		static ApeMaterial _Copy( ApeMaterial m ) {
			return new ApeMaterial { Layers = m.Layers, LayersUsed = m.LayersUsed, Commands = m.Commands, AffectAngle = m.AffectAngle, Unused = m.Unused };
		}

		// (hung on the one bone; a mesh without bones keeps its vertices without)
		static ApeVert _Copy( ApeVert v, int nBone ) {
			int nOn = v.NumWeights == 0 ? 0 : 1;
			return new ApeVert { Pos = v.Pos, Norm = v.Norm, R = v.R, G = v.G, B = v.B, A = v.A, U = (float[])v.U.Clone(), V = (float[])v.V.Clone(), NumWeights = nOn,
				BoneIndex = new float[] { nBone, 0, 0, 0 }, Weight = new float[] { nOn, 0, 0, 0 } };
		}
	}
}
