//////////////////////////////////////////////////////////////////////////////////////
// StandInCut.cs - a stand-in's shape read from the world's own geometry at its placements (standins.csv, -cut).
//
// Repair 1 places gosr_door2 in its four upper doorways; the master has no such mesh and the game draws gosr_door1
// there (mesh= game data), which is another shape: 20.2 wide and 18.8 tall where the doorway is 16.67 by 16.73.  The
// level's designers cut the world along the door they placed, and the world is in the master:
//
//   - the walls that run along the placement's front axis (their normals square to it), taken by the stretch of the axis
//     they cover and joined end to end, make closed outlines about the placement.  A doorway is three of them in a row: a
//     frame cut to the door, a wider pocket the door slides aside in, a frame cut to the door again.  The outline is the
//     tightest of those at the placement's plane or next to it (gosr_door2: the slot wall tegc_mwal01, 12 corners, the
//     same at all four placements to 0.003).
//   - the room is the pocket's depth, and a door is thinner than its room by a clearance.  The drawn mesh in its own
//     doorways gives the clearance (gosr_door1, eight lower doorways: pocket 1.600, the mesh 1.512 thick, so 0.089); the
//     stand-in is the placed mesh's room less that (pocket 1.356, so 1.267).
//   - the check of the rule is the drawn mesh itself: at each of gosr_door1's eight placements the same code gives
//     gosr_door1's own outline (10 corners, each within 0.03 of the mesh's, 0.001 with the mesh's own 0.026 off its
//     centre line taken out; UNPASM_CUTDEBUG=1 in lmtools lists them).
//
// The stand-in is the outline as a slab of that thickness about the placement's plane, its origin at the outline's bottom
// centre (as the drawn mesh's is), in two halves on the drawn mesh's outermost segments (their names, bones, vertex format
// and first material: gosr_door1's two leaves Door2 and Door3), every bone of the drawn mesh kept.  Nothing is read but
// the master.  Where the worlds show no one outline the drawn mesh is written unchanged, with a line saying so.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/23/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static class StandInCut {
		const double JOIN = 0.03;		// (two wall ends are one corner)
		const double FLAT = 0.02;		// (a wall along the front axis: its unit normal's front part)

		// One placement's cut: the outline in the placement's space (x right, y up), and the room along its front axis...
		class Cut {
			public List<double[]> Loop;
			public double Room;
			public bool Pocket;		// (the room is a pocket's depth, not the stretch at the placement's plane)
		}

		// Ape (the drawn mesh, decompiled) reshaped into the placed mesh's cut; left as it is, with a warning, when the
		// worlds don't show one...
		public static void Shape( ApeFile Ape, StandInRecipe r, IEnumerable<XbWorld> Worlds ) {
			double dReach = 0, dZ0 = 1e30, dZ1 = -1e30;
			foreach( ApeVert v in Ape.Segments.SelectMany( s => s.Verts ) ) {
				dReach = Math.Max( dReach, Math.Sqrt( (double)v.Pos.X * v.Pos.X + (double)v.Pos.Y * v.Pos.Y + (double)v.Pos.Z * v.Pos.Z ) );
				dZ0 = Math.Min( dZ0, v.Pos.Z ); dZ1 = Math.Max( dZ1, v.Pos.Z );
			}
			dReach *= 1.5;
			List<Cut> Placed = new List<Cut>(), Drawn = new List<Cut>();
			int nPlaced = 0, nDrawn = 0;
			foreach( XbWorld w in Worlds ) {
				List<Vec3[]> Tris = null;
				foreach( XbShapeInit s in w.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && s.MeshName != null ) ) {
					bool bPlaced = s.MeshName.Equals( r.Placed, StringComparison.OrdinalIgnoreCase );
					if( !bPlaced && !s.MeshName.Equals( r.Base, StringComparison.OrdinalIgnoreCase ) ) {
						continue;
					}
					Tris = Tris ?? _WorldTris( w );
					Cut c = _CutAt( Tris, s.Mtx, dReach );
					if( bPlaced ) nPlaced++; else nDrawn++;
					if( c != null ) {
						(bPlaced ? Placed : Drawn).Add( c );
					}
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_CUTDEBUG" ) == "1" ) {
						Console.WriteLine( "cut: {0} at ({1:F3}, {2:F3}, {3:F3}): {4}", s.MeshName, s.Mtx.Pos.X, s.Mtx.Pos.Y, s.Mtx.Pos.Z,
							c == null ? "none" : string.Format( "room {0:F3} ({1}), {2} corners: {3}", c.Room, c.Pocket ? "the pocket" : "at the plane", c.Loop.Count,
								string.Join( " ", c.Loop.Select( p => string.Format( "({0:F3} {1:F3})", p[0], p[1] ) ) ) ) );
					}
#endif
				}
			}
			// The outline: every placement's, its bottom centre at the origin, corner by corner the same within a tenth...
			List<double[]> Outline = null;
			List<List<double[]>> Loops = Placed.Select( c => _AtBottomCentre( c.Loop ) ).ToList();
			if( Loops.Count > 0 && Loops.All( l => l.Count == Loops[0].Count ) ) {
				Outline = Enumerable.Range( 0, Loops[0].Count ).Select( i => new[] { Loops.Average( l => l[i][0] ), Loops.Average( l => l[i][1] ) } ).ToList();
				if( Loops.Any( l => Enumerable.Range( 0, l.Count ).Any( i => Math.Abs( l[i][0] - Outline[i][0] ) > 0.1 || Math.Abs( l[i][1] - Outline[i][1] ) > 0.1 ) ) ) {
					Outline = null;
				}
			}
			if( Outline == null || Placed.Count < nPlaced ) {
				Console.WriteLine( "unpasm: {0}: the worlds are not cut to one outline at its {1} placements ({2} found): written as {3} unchanged", r.Placed, nPlaced, Placed.Count, r.Base );
				return;
			}
			// (the two sides made one: a level's doorway is cut as a mirror image to within its modelling)
			Outline = _Mirrored( Outline );
			// The thickness: the room (the least of the placements': one mesh has to fit them all) less the drawn mesh's
			// clearance in its own cuts (none known: a tenth of the room)...
			double dRoom = Placed.Min( c => c.Room );
			double dClear = Drawn.Count > 0 ? _Median( Drawn.Select( c => c.Room ) ) - (dZ1 - dZ0) : dRoom * 0.1;
			if( dClear < 0 || dClear > dRoom * 0.5 ) {
				dClear = dRoom * 0.1;
			}
			double dThick = dRoom - dClear;
			_Slab( Ape, Outline, dThick );
			Console.WriteLine( "unpasm: {0}: the world's cut at its {1} placements: an outline of {2} corners, {3:F2} wide, {4:F2} tall, room {5:F3}; written {6:F3} thick (the room less {7}'s clearance {8:F3}, from {9} of its {10} placements)",
				r.Placed, nPlaced, Outline.Count, Outline.Max( p => p[0] ) - Outline.Min( p => p[0] ), Outline.Max( p => p[1] ) - Outline.Min( p => p[1] ), dRoom, dThick, r.Base, dClear, Drawn.Count, nDrawn );
		}

		internal static List<Vec3[]> _WorldTris( XbWorld w ) {
			List<Vec3[]> Tris = new List<Vec3[]>();
			foreach( XbMesh m in w.Meshes ) {
				foreach( XbCluster c in m.Materials.SelectMany( t => t.Clusters ) ) {
					Dictionary<int, Vec3> Pos = new Dictionary<int, Vec3>();
					foreach( int[] t in m.Triangles( c ) ) {
						Vec3[] a = new Vec3[3];
						for( int i = 0; i < 3; i++ ) {
							if( !Pos.TryGetValue( t[i], out a[i] ) ) {
								Pos[t[i]] = a[i] = m.GetVertex( c.VB, t[i] ).Pos;
							}
						}
						Tris.Add( a );
					}
				}
			}
			return Tris;
		}

		// The cut at one placement: the world's walls along its front axis, by the stretch of the axis they cover, each
		// stretch's walls joined into closed outlines about the placement's origin; the outline and the room from those
		// (the header)...
		static Cut _CutAt( List<Vec3[]> Tris, Mtx43 Place, double dReach ) {
			Mtx43 Inv = StandIn._Inverse( Place );
			List<double[]> Walls = new List<double[]>();		// z0, z1, ax, ay, bx, by
			foreach( Vec3[] t in Tris ) {
				if( t.Any( p => Math.Abs( p.X - Place.Pos.X ) > dReach || Math.Abs( p.Y - Place.Pos.Y ) > dReach || Math.Abs( p.Z - Place.Pos.Z ) > dReach ) ) {
					continue;
				}
				double[][] q = t.Select( p => { Vec3 v = StandIn._Xform( Inv, p ); return new double[] { v.X, v.Y, v.Z }; } ).ToArray();
				double[] e1 = { q[1][0] - q[0][0], q[1][1] - q[0][1], q[1][2] - q[0][2] }, e2 = { q[2][0] - q[0][0], q[2][1] - q[0][1], q[2][2] - q[0][2] };
				double[] n = { e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0] };
				double dLen = Math.Sqrt( n[0] * n[0] + n[1] * n[1] + n[2] * n[2] );
				double dZ0 = q.Min( p => p[2] ), dZ1 = q.Max( p => p[2] );
				if( dLen < 1e-4 || Math.Abs( n[2] ) / dLen > FLAT || dZ1 - dZ0 < 0.2 ) {
					continue;
				}
				// (its trace on the placement's plane: the two corners furthest apart)
				int nA = 0, nB = 1;
				double dBest = -1;
				for( int i = 0; i < 3; i++ ) {
					int j = (i + 1) % 3;
					double d = (q[i][0] - q[j][0]) * (q[i][0] - q[j][0]) + (q[i][1] - q[j][1]) * (q[i][1] - q[j][1]);
					if( d > dBest ) { dBest = d; nA = i; nB = j; }
				}
				if( dBest < JOIN * JOIN ) {
					continue;
				}
				Walls.Add( new[] { dZ0, dZ1, q[nA][0], q[nA][1], q[nB][0], q[nB][1] } );
			}
			// The stretches, and each one's outline about the origin...
			List<Cut> Found = new List<Cut>();
			List<double[]> Stretches = new List<double[]>();
			while( Walls.Count > 0 ) {
				double[] f = Walls[0];
				List<double[]> Same = Walls.Where( k => Math.Abs( k[0] - f[0] ) < JOIN && Math.Abs( k[1] - f[1] ) < JOIN ).ToList();
				Walls = Walls.Except( Same ).ToList();
				List<double[]> Loop = _LoopAbout( Same );
				if( Loop != null ) {
					Found.Add( new Cut { Loop = Loop, Room = f[1] - f[0] } );
					Stretches.Add( new[] { f[0], f[1] } );
				}
			}
			// The room: the stretch of the walls across the placement's plane (the shallowest), else the gap between the
			// nearest before and behind it...
			int nAcross = -1, nBefore = -1, nBehind = -1;
			for( int i = 0; i < Found.Count; i++ ) {
				double[] s = Stretches[i];
				if( s[0] < -JOIN && s[1] > JOIN ) {
					if( nAcross < 0 || s[1] - s[0] < Stretches[nAcross][1] - Stretches[nAcross][0] ) nAcross = i;
				} else if( s[1] <= JOIN ) {
					if( nBefore < 0 || s[1] > Stretches[nBefore][1] ) nBefore = i;
				} else {
					if( nBehind < 0 || s[0] < Stretches[nBehind][0] ) nBehind = i;
				}
			}
			if( nAcross < 0 && (nBefore < 0 || nBehind < 0) ) {
				return null;
			}
			double dLo = nAcross >= 0 ? Stretches[nAcross][0] : Stretches[nBefore][1], dHi = nAcross >= 0 ? Stretches[nAcross][1] : Stretches[nBehind][0];
			// The outline: the tightest about the origin, of the walls in the room or ending at it (a door that slides
			// aside has a pocket across its plane wider than itself; the frames before and behind it are cut to the door)...
			int nBest = -1;
			for( int i = 0; i < Found.Count; i++ ) {
				if( Stretches[i][1] < dLo - JOIN || Stretches[i][0] > dHi + JOIN ) {
					continue;
				}
				if( nBest < 0 || Math.Abs( _Area( Found[i].Loop ) ) < Math.Abs( _Area( Found[nBest].Loop ) ) - 1e-6 ) nBest = i;
			}
			// The room: the pocket, the wider cut next to the outline's walls along the axis (the nearest to the placement's
			// plane, of those that hold the outline's box); none: the stretch or gap at the plane...
			int nPocket = -1;
			for( int i = 0; i < Found.Count; i++ ) {
				bool bNext = Math.Abs( Stretches[i][0] - Stretches[nBest][1] ) < JOIN || Math.Abs( Stretches[i][1] - Stretches[nBest][0] ) < JOIN;
				if( i == nBest || !bNext || !_Holds( Found[i].Loop, Found[nBest].Loop ) || Math.Abs( _Area( Found[i].Loop ) ) < Math.Abs( _Area( Found[nBest].Loop ) ) * 1.05 ) {
					continue;
				}
				if( nPocket < 0 || _Off( Stretches[i] ) < _Off( Stretches[nPocket] ) ) nPocket = i;
			}
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_CUTDEBUG" ) == "1" ) {
				for( int i = 0; i < Found.Count; i++ ) {
					Console.WriteLine( "cut:   walls {0:F3} .. {1:F3}: {2} corners, area {3:F1}{4}{5}", Stretches[i][0], Stretches[i][1], Found[i].Loop.Count, _Area( Found[i].Loop ), i == nBest ? " <- the outline" : "", i == nPocket ? " <- the pocket" : "" );
				}
			}
#endif
			return new Cut { Loop = Found[nBest].Loop, Room = nPocket >= 0 ? Stretches[nPocket][1] - Stretches[nPocket][0] : dHi - dLo, Pocket = nPocket >= 0 };
		}

		// (a stretch's distance from the placement's plane)
		static double _Off( double[] s ) {
			return s[0] <= 0 && s[1] >= 0 ? 0 : Math.Min( Math.Abs( s[0] ), Math.Abs( s[1] ) );
		}

		// (an outline's box holds another's)
		static bool _Holds( List<double[]> a, List<double[]> b ) {
			return a.Min( p => p[0] ) <= b.Min( p => p[0] ) + JOIN && a.Max( p => p[0] ) >= b.Max( p => p[0] ) - JOIN
				&& a.Min( p => p[1] ) <= b.Min( p => p[1] ) + JOIN && a.Max( p => p[1] ) >= b.Max( p => p[1] ) - JOIN;
		}

		// Walls' traces joined end to end into closed outlines; the one the origin is in or on (within half a unit), its
		// corners counter-clockwise from the lowest left, the corners on a straight run left out...
		static List<double[]> _LoopAbout( List<double[]> Walls ) {
			List<double[]> Segs = new List<double[]>();
			foreach( double[] k in Walls ) {
				double[] s = { k[2], k[3], k[4], k[5] };
				if( !Segs.Any( o => (_Near( o, 0, s, 0 ) && _Near( o, 2, s, 2 )) || (_Near( o, 0, s, 2 ) && _Near( o, 2, s, 0 )) ) ) {
					Segs.Add( s );
				}
			}
			while( Segs.Count > 0 ) {
				List<double[]> Loop = new List<double[]> { new[] { Segs[0][0], Segs[0][1] }, new[] { Segs[0][2], Segs[0][3] } };
				Segs.RemoveAt( 0 );
				bool bClosed = false;
				for( ; ; ) {
					double[] e = Loop[Loop.Count - 1];
					if( Loop.Count > 2 && Math.Abs( e[0] - Loop[0][0] ) < JOIN && Math.Abs( e[1] - Loop[0][1] ) < JOIN ) {
						Loop.RemoveAt( Loop.Count - 1 );
						bClosed = true;
						break;
					}
					int n = Segs.FindIndex( o => (Math.Abs( o[0] - e[0] ) < JOIN && Math.Abs( o[1] - e[1] ) < JOIN) || (Math.Abs( o[2] - e[0] ) < JOIN && Math.Abs( o[3] - e[1] ) < JOIN) );
					if( n < 0 ) {
						break;
					}
					double[] o2 = Segs[n];
					Segs.RemoveAt( n );
					bool bFirst = Math.Abs( o2[0] - e[0] ) < JOIN && Math.Abs( o2[1] - e[1] ) < JOIN;
					Loop.Add( bFirst ? new[] { o2[2], o2[3] } : new[] { o2[0], o2[1] } );
				}
				if( !bClosed || Loop.Count < 3 ) {
					continue;
				}
				Loop = _Tidy( Loop );
				if( Loop.Count >= 3 && (_Inside( Loop, 0, 0 ) || _Distance( Loop, 0, 0 ) < 0.5) ) {
					return Loop;
				}
			}
			return null;
		}

		static bool _Near( double[] a, int i, double[] b, int j ) {
			return Math.Abs( a[i] - b[j] ) < JOIN && Math.Abs( a[i + 1] - b[j + 1] ) < JOIN;
		}

		// Counter-clockwise, no corner on a straight run, from the lowest corner (the leftmost of the lowest)...
		static List<double[]> _Tidy( List<double[]> Loop ) {
			if( _Area( Loop ) < 0 ) {
				Loop.Reverse();
			}
			for( int i = 0; i < Loop.Count && Loop.Count > 3; ) {
				double[] a = Loop[(i + Loop.Count - 1) % Loop.Count], b = Loop[i], c = Loop[(i + 1) % Loop.Count];
				double dCross = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
				double dBase = Math.Sqrt( (c[0] - a[0]) * (c[0] - a[0]) + (c[1] - a[1]) * (c[1] - a[1]) );
				if( dBase < 1e-9 || Math.Abs( dCross ) / dBase < JOIN ) {
					Loop.RemoveAt( i );
				} else {
					i++;
				}
			}
			double dLow = Loop.Min( p => p[1] );
			int nStart = 0;
			for( int i = 0; i < Loop.Count; i++ ) {
				if( Loop[i][1] < dLow + JOIN * 2 && (Loop[nStart][1] >= dLow + JOIN * 2 || Loop[i][0] < Loop[nStart][0]) ) nStart = i;
			}
			return Loop.Skip( nStart ).Concat( Loop.Take( nStart ) ).ToList();
		}

		static double _Area( List<double[]> Loop ) {
			double d = 0;
			for( int i = 0; i < Loop.Count; i++ ) {
				double[] a = Loop[i], b = Loop[(i + 1) % Loop.Count];
				d += a[0] * b[1] - a[1] * b[0];
			}
			return d / 2;
		}

		static bool _Inside( List<double[]> Loop, double x, double y ) {
			bool b = false;
			for( int i = 0, j = Loop.Count - 1; i < Loop.Count; j = i++ ) {
				if( (Loop[i][1] > y) != (Loop[j][1] > y) && x < (Loop[j][0] - Loop[i][0]) * (y - Loop[i][1]) / (Loop[j][1] - Loop[i][1]) + Loop[i][0] ) b = !b;
			}
			return b;
		}

		static double _Distance( List<double[]> Loop, double x, double y ) {
			double dBest = 1e30;
			for( int i = 0; i < Loop.Count; i++ ) {
				double[] a = Loop[i], b = Loop[(i + 1) % Loop.Count];
				double dx = b[0] - a[0], dy = b[1] - a[1], dLen = dx * dx + dy * dy;
				double t = dLen > 0 ? Math.Max( 0, Math.Min( 1, ((x - a[0]) * dx + (y - a[1]) * dy) / dLen ) ) : 0;
				dBest = Math.Min( dBest, Math.Sqrt( (a[0] + t * dx - x) * (a[0] + t * dx - x) + (a[1] + t * dy - y) * (a[1] + t * dy - y) ) );
			}
			return dBest;
		}

		static List<double[]> _AtBottomCentre( List<double[]> Loop ) {
			double dMid = (Loop.Min( p => p[0] ) + Loop.Max( p => p[0] )) / 2, dLow = Loop.Min( p => p[1] );
			return Loop.Select( p => new[] { p[0] - dMid, p[1] - dLow } ).ToList();
		}

		// Each corner averaged with its mirror image's, where every corner has one within a tenth (else the outline as it is)...
		static List<double[]> _Mirrored( List<double[]> Loop ) {
			List<double[]> Out = new List<double[]>();
			foreach( double[] p in Loop ) {
				double[] m = Loop.OrderBy( o => Math.Abs( o[0] + p[0] ) + Math.Abs( o[1] - p[1] ) ).First();
				if( Math.Abs( m[0] + p[0] ) > 0.1 || Math.Abs( m[1] - p[1] ) > 0.1 ) {
					return Loop;
				}
				Out.Add( new[] { (p[0] - m[0]) / 2, (p[1] + m[1]) / 2 } );
			}
			return Out;
		}

		static double _Median( IEnumerable<double> Values ) {
			List<double> a = Values.OrderBy( d => d ).ToList();
			return a.Count % 2 == 1 ? a[a.Count / 2] : (a[a.Count / 2 - 1] + a[a.Count / 2]) / 2;
		}

		// The slab: the outline's left half on the drawn mesh's leftmost segment and its right half on the rightmost (one
		// piece on the only segment of a mesh with one), each a front, a back and the rim between them, no wall at the seam;
		// the segment's name, its first material and its first vertex's bone, colour and format; the other segments dropped...
		static void _Slab( ApeFile Ape, List<double[]> Outline, double dThick ) {
			Func<ApeSegment, double> Centre = s => s.Verts.Count > 0 ? s.Verts.Average( v => (double)v.Pos.X ) : 0;
			List<ApeSegment> Segs = Ape.Segments.Where( s => s.Verts.Count > 0 && s.Materials.Count > 0 && s.Indices.Count >= 3 ).OrderBy( Centre ).ToList();
			if( Segs.Count == 0 ) {
				throw new Exception( Ape.Name + " has no segment to shape" );
			}
			List<KeyValuePair<ApeSegment, List<double[]>>> Parts = new List<KeyValuePair<ApeSegment, List<double[]>>>();
			if( Segs.Count == 1 ) {
				Parts.Add( new KeyValuePair<ApeSegment, List<double[]>>( Segs[0], Outline ) );
			} else {
				Parts.Add( new KeyValuePair<ApeSegment, List<double[]>>( Segs[0], _Half( Outline, -1 ) ) );
				Parts.Add( new KeyValuePair<ApeSegment, List<double[]>>( Segs[Segs.Count - 1], _Half( Outline, 1 ) ) );
			}
			// (the drawn mesh's winding: its first triangle against its own normal)
			ApeSegment First = Segs[0];
			ApeVert v0 = First.Verts[(int)First.Indices[0]], v1 = First.Verts[(int)First.Indices[1]], v2 = First.Verts[(int)First.Indices[2]];
			double[] f1 = { v1.Pos.X - v0.Pos.X, v1.Pos.Y - v0.Pos.Y, v1.Pos.Z - v0.Pos.Z }, f2 = { v2.Pos.X - v0.Pos.X, v2.Pos.Y - v0.Pos.Y, v2.Pos.Z - v0.Pos.Z };
			double dSide = (f1[1] * f2[2] - f1[2] * f2[1]) * v0.Norm.X + (f1[2] * f2[0] - f1[0] * f2[2]) * v0.Norm.Y + (f1[0] * f2[1] - f1[1] * f2[0]) * v0.Norm.Z;
			bool bTurn = dSide < 0;
			double dH = dThick / 2;
			foreach( KeyValuePair<ApeSegment, List<double[]>> Part in Parts ) {
				ApeSegment s = Part.Key;
				List<double[]> p = Part.Value;
				ApeVert Like = s.Verts[0];
				ApeMaterial Mtl = s.Materials[0];
				List<ApeVert> Verts = new List<ApeVert>();
				List<uint> Idx = new List<uint>();
				Action<int, int, int> Tri = ( a, b, c ) => { Idx.Add( (uint)a ); Idx.Add( (uint)(bTurn ? c : b) ); Idx.Add( (uint)(bTurn ? b : c) ); };
				// (front at +z: counter-clockwise seen from +z; back the other way round)
				List<int[]> Ears = _Ears( p );
				int nFront = Verts.Count;
				Verts.AddRange( p.Select( q => _Vert( Like, q[0], q[1], dH, 0, 0, 1, q[0], q[1] ) ) );
				foreach( int[] e in Ears ) Tri( nFront + e[0], nFront + e[1], nFront + e[2] );
				int nBack = Verts.Count;
				Verts.AddRange( p.Select( q => _Vert( Like, q[0], q[1], -dH, 0, 0, -1, -q[0], q[1] ) ) );
				foreach( int[] e in Ears ) Tri( nBack + e[0], nBack + e[2], nBack + e[1] );
				double dAlong = 0;
				for( int i = 0; i < p.Count; i++ ) {
					double[] a = p[i], b = p[(i + 1) % p.Count];
					double dx = b[0] - a[0], dy = b[1] - a[1], dLen = Math.Sqrt( dx * dx + dy * dy );
					// (the seam between the halves stays open)
					if( Parts.Count > 1 && Math.Abs( a[0] ) < 1e-6 && Math.Abs( b[0] ) < 1e-6 ) {
						continue;
					}
					double nx = dy / dLen, ny = -dx / dLen;		// (outward of a counter-clockwise outline)
					int n = Verts.Count;
					Verts.Add( _Vert( Like, a[0], a[1], dH, nx, ny, 0, dAlong, dH ) );
					Verts.Add( _Vert( Like, b[0], b[1], dH, nx, ny, 0, dAlong + dLen, dH ) );
					Verts.Add( _Vert( Like, b[0], b[1], -dH, nx, ny, 0, dAlong + dLen, -dH ) );
					Verts.Add( _Vert( Like, a[0], a[1], -dH, nx, ny, 0, dAlong, -dH ) );
					Tri( n, n + 3, n + 2 );
					Tri( n, n + 2, n + 1 );
					dAlong += dLen;
				}
				Mtl.FirstIndex = 0;
				Mtl.NumIndices = (uint)Idx.Count;
				s.Materials = new List<ApeMaterial> { Mtl };
				s.Verts = Verts;
				s.Indices = Idx;
			}
			Ape.Segments = Parts.Select( t => t.Key ).ToList();
		}

		// A vertex as the drawn mesh's (its bone, weights and colour), at this place; the texture laid flat, 8 units a tile...
		internal static ApeVert _Vert( ApeVert Like, double x, double y, double z, double nx, double ny, double nz, double u, double v ) {
			ApeVert o = new ApeVert { R = Like.R, G = Like.G, B = Like.B, A = Like.A, NumWeights = Like.NumWeights };
			Array.Copy( Like.BoneIndex, o.BoneIndex, 4 );
			Array.Copy( Like.Weight, o.Weight, 4 );
			o.Pos = new Vec3( (float)x, (float)y, (float)z );
			o.Norm = new Vec3( (float)nx, (float)ny, (float)nz );
			o.U[0] = (float)(u / 8);
			o.V[0] = (float)(v / 8);
			return o;
		}

		// The part of a counter-clockwise outline on one side of x = 0 (nSide -1: left, 1: right), cut corners on the seam...
		static List<double[]> _Half( List<double[]> Loop, int nSide ) {
			List<double[]> Out = new List<double[]>();
			for( int i = 0; i < Loop.Count; i++ ) {
				double[] a = Loop[i], b = Loop[(i + 1) % Loop.Count];
				double da = a[0] * nSide, db = b[0] * nSide;
				if( da >= -1e-9 ) {
					Out.Add( new[] { Math.Abs( a[0] ) < 1e-9 ? 0 : a[0], a[1] } );
				}
				if( (da > 1e-9 && db < -1e-9) || (da < -1e-9 && db > 1e-9) ) {
					double t = a[0] / (a[0] - b[0]);
					Out.Add( new[] { 0, a[1] + t * (b[1] - a[1]) } );
				}
			}
			return Out;
		}

		// A simple counter-clockwise outline as triangles (ears cut one at a time)...
		static List<int[]> _Ears( List<double[]> p ) {
			List<int[]> Tris = new List<int[]>();
			List<int> Left = Enumerable.Range( 0, p.Count ).ToList();
			while( Left.Count > 3 ) {
				bool bCut = false;
				for( int i = 0; i < Left.Count && !bCut; i++ ) {
					int nA = Left[(i + Left.Count - 1) % Left.Count], nB = Left[i], nC = Left[(i + 1) % Left.Count];
					double[] a = p[nA], b = p[nB], c = p[nC];
					if( (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]) <= 1e-9 ) {
						continue;
					}
					if( Left.Any( k => k != nA && k != nB && k != nC && _InTri( p[k], a, b, c ) ) ) {
						continue;
					}
					Tris.Add( new[] { nA, nB, nC } );
					Left.RemoveAt( i );
					bCut = true;
				}
				if( !bCut ) {
					throw new Exception( "an outline that can't be cut into triangles" );
				}
			}
			Tris.Add( new[] { Left[0], Left[1], Left[2] } );
			return Tris;
		}

		static bool _InTri( double[] q, double[] a, double[] b, double[] c ) {
			double d1 = (b[0] - a[0]) * (q[1] - a[1]) - (b[1] - a[1]) * (q[0] - a[0]);
			double d2 = (c[0] - b[0]) * (q[1] - b[1]) - (c[1] - b[1]) * (q[0] - b[0]);
			double d3 = (a[0] - c[0]) * (q[1] - c[1]) - (a[1] - c[1]) * (q[0] - c[0]);
			return d1 >= -1e-9 && d2 >= -1e-9 && d3 >= -1e-9;
		}
	}
}
