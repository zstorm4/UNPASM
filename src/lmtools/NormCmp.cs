//////////////////////////////////////////////////////////////////////////////////////
// NormCmp.cs - normcmp: a world's vertex normals near a point in two masters (retail's
//   compile against pasm's compile of our source), to find faces lit from the wrong side.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/22/26 3DS port    Created (we10's core wall: retail's vertex normal +z, its winding -z).
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Unpasm {

	static class NormCmp {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		// normcmp <mst a> <mst b> <world a>[=<world b>] <x> <y> <z> <radius>: every vertex within the radius in each, by material,
		// with its normal and the winding normal of its first triangle; a vertex of a, the nearest vertex of b with the same texture...
		public static int Run( string[] asArgs ) {
			string sA = asArgs[3].Split( '=' )[0], sB = asArgs[3].Contains( "=" ) ? asArgs[3].Split( '=' )[1] : sA;
			double x = double.Parse( asArgs[4], IC ), y = double.Parse( asArgs[5], IC ), z = double.Parse( asArgs[6], IC ), r = double.Parse( asArgs[7], IC );
			var Lists = new List<List<Tuple<string, double[], double[], double[]>>>();
			foreach( var p in new[] { Tuple.Create( asArgs[1], sA ), Tuple.Create( asArgs[2], sB ) } ) {
				var L = new List<Tuple<string, double[], double[], double[]>>();
				using( Mst M = new Mst( p.Item1 ) ) {
					MstEntry e = M.Entries.FirstOrDefault( q => q.Ext == "wld" && string.Equals( q.Base, p.Item2, StringComparison.OrdinalIgnoreCase ) );
					if( e == null ) { Console.WriteLine( "{0}: no {1}", p.Item1, p.Item2 ); return 1; }
					XbWorld w = XbWorld.Read( M.Read( e ) );
					for( int nM = 0; nM < w.Meshes.Count; nM++ ) {
						XbMesh m = w.Meshes[nM];
						for( int nT = 0; nT < m.Materials.Count; nT++ ) {
							XbMaterial Mtl = m.Materials[nT];
							string sTex = string.Format( "vol{0:00}:{1:000} {2}{3}", nM, nT, Mtl.Layers[0] != null ? Mtl.Layers[0].Name : "-", Mtl.LightMaps.Count > 0 ? " (lightmapped)" : "" );
							var Done = new HashSet<long>();
							foreach( XbCluster c in Mtl.Clusters ) foreach( int[] t in m.Triangles( c ) ) {
								XbMesh.Vertex[] v = t.Select( i => m.GetVertex( c.VB, i ) ).ToArray();
								double ax = v[1].Pos.X - v[0].Pos.X, ay = v[1].Pos.Y - v[0].Pos.Y, az = v[1].Pos.Z - v[0].Pos.Z, bx = v[2].Pos.X - v[0].Pos.X, by = v[2].Pos.Y - v[0].Pos.Y, bz = v[2].Pos.Z - v[0].Pos.Z;
								double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
								if( nl == 0 ) continue;
								for( int k = 0; k < 3; k++ ) {
									double dx = v[k].Pos.X - x, dy = v[k].Pos.Y - y, dz = v[k].Pos.Z - z;
									if( dx * dx + dy * dy + dz * dz > r * r ) continue;
									if( !Done.Add( ((long)c.VB << 32) | (uint)t[k] ) ) continue;
									L.Add( Tuple.Create( sTex, new double[] { v[k].Pos.X, v[k].Pos.Y, v[k].Pos.Z }, new double[] { v[k].Norm.X, v[k].Norm.Y, v[k].Norm.Z }, new[] { nx / nl, ny / nl, nz / nl } ) );
								}
							}
						}
					}
				}
				Lists.Add( L );
			}
			Func<double[], string> F = a => string.Format( IC, "({0:0.##}, {1:0.##}, {2:0.##})", a[0], a[1], a[2] );
			Func<double[], double[], double> Dot = ( a, b ) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
			int nFlip = 0;
			foreach( var a in Lists[0].OrderBy( q => q.Item1 ) ) {
				string sTexA = a.Item1.Substring( a.Item1.IndexOf( ' ' ) + 1 );
				var b = Lists[1].Where( q => q.Item1.Substring( q.Item1.IndexOf( ' ' ) + 1 ) == sTexA ).OrderBy( q => Math.Pow( q.Item2[0] - a.Item2[0], 2 ) + Math.Pow( q.Item2[1] - a.Item2[1], 2 ) + Math.Pow( q.Item2[2] - a.Item2[2], 2 ) ).FirstOrDefault();
				double d = b == null ? 0 : Dot( a.Item3, b.Item3 );
				if( b != null && d < 0 ) nFlip++;
				Console.WriteLine( "{0} at {1}: normal {2} (winding {3}){4}", a.Item1, F( a.Item2 ), F( a.Item3 ), F( a.Item4 ),
					b == null ? "; not in b" : string.Format( IC, "; b {0} at {1}: normal {2} (winding {3}){4}", b.Item1.Split( ' ' )[0], F( b.Item2 ), F( b.Item3 ), F( b.Item4 ), d < 0 ? "  FLIPPED" : "" ) );
			}
			Console.WriteLine( "{0} vertices in a, {1} in b; {2} of a's normals point the other way in b", Lists[0].Count, Lists[1].Count, nFlip );
			return 0;
		}
	}
}
