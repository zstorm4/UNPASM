//////////////////////////////////////////////////////////////////////////////////////
// LightSeeds.cs - where retail's lamps were, read off its lightmaps: lmseeds.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// A lamp a designer put a few units from a ceiling, a wall or a floor burns the lightmap
// white there. Those spots survive in the shipped lightmaps, so they give the lamps'
// places directly, where a fit from the residual alone puts its lights too far from the
// surface (we01's corridor, 11/15: retail's four ceiling spots sit 6.6 units above the
// four fitted lights, and retail's walls are brightest right under the ceiling).
//
//   1. Every lightmap texel with a channel at -level or more (default 250) is taken; texels
//      within -link units of each other (default 5) that face the same way (normals within
//      ~25 degrees) form a spot: one lamp on one surface. Spots under -min texels are dropped.
//   2. A spot's lamp is on the line from its centre along its normal. How far: the light a
//      point light at distance d leaves on the surface at r from the spot's centre is
//      K d / (d^2 + r^2)^1.5, so the unsaturated texels around the spot (same surface, out to
//      three spot radii) give d: for each d tried (0.5 to 60) K per channel and a constant
//      (the other light there) are solved by least squares, and the d that fits best is taken.
//      Saturated texels count only where the fit falls short of them.
//   3. Lamps found within -merge units of each other (default 4: one lamp seen on a wall and
//      on the floor under it) are joined, weighted by their spots' texels.
// Each lamp is written as an omni: colour and amplitude from K (amplitude = K pi / 255 =
// 2.85 x radius x intensity; radius 80), for lmloop / lmrefine to start from (they keep
// the lights of the file and refit the amplitudes).
//
// With -ref <source .wld> (a sourced world): each lamp's distance to the nearest real baked
// light (flags 0x20, omnis and spots), and how many real lights have a lamp within 6 units.
//
// lmseeds <retail mst> <world> <out lights file> [-level n] [-link f] [-min n] [-merge f]
//   [-off f] [-ref <source .wld>]
//   -off f     no profile fit: every lamp f units off its spot (the first version's rule)
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/15/26 3DS port    Created.
// 11/15/26 3DS port    Spots per surface, the distance from the falloff around the spot, lamps merged.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class LightSeeds {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;

		class Lamp {
			public double X, Y, Z, D, Fit;
			public double[] A = new double[3];		// amplitude per channel
			public int Texels;
			public string What;
		}

		static int _Find( int[] anParent, int a ) {
			while( anParent[a] != a ) { anParent[a] = anParent[anParent[a]]; a = anParent[a]; }
			return a;
		}

		static long _Cell( double x, double y, double z, double f ) {
			return (((long)Math.Floor( x / f ) + 0x80000) << 42) | (((long)Math.Floor( y / f ) + 0x80000) << 21) | ((long)Math.Floor( z / f ) + 0x80000);
		}

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			if( asArgs.Length < 4 ) { Console.Error.WriteLine( "lmseeds <retail mst> <world> <out lights file> [-level n] [-link f] [-min n] [-merge f] [-off f] [-ref <source .wld>]" ); return 1; }
			int nLevel = Opt( "-level" ) != null ? int.Parse( Opt( "-level" ) ) : 250;
			int nMin = Opt( "-min" ) != null ? int.Parse( Opt( "-min" ) ) : 30;
			double fLink = Opt( "-link" ) != null ? double.Parse( Opt( "-link" ), IC ) : 5;
			double fMerge = Opt( "-merge" ) != null ? double.Parse( Opt( "-merge" ), IC ) : 4;
			double fOff = Opt( "-off" ) != null ? double.Parse( Opt( "-off" ), IC ) : -1;
			using( Mst R = new Mst( asArgs[1] ) ) {
				XbWorld w = XbWorld.Read( R.Read( R.Entries.First( x => x.Ext == "wld" && string.Equals( x.Base, asArgs[2], StringComparison.OrdinalIgnoreCase ) ) ) );
				LmScene S = LmScene.Build( R, w, new List<Tuple<string, Mtx43>>(), 0 );
				List<LmSample> Hot = S.Samples.Where( s => Math.Max( s.R, Math.Max( s.G, s.B ) ) >= nLevel ).ToList();
				Console.WriteLine( "{0}: {1} texels, {2} at {3} or more", asArgs[2], S.Samples.Count, Hot.Count, nLevel );
				// (spots: hot texels linked within fLink units and facing the same way)
				int[] anParent = Enumerable.Range( 0, Hot.Count ).ToArray();
				Dictionary<long, List<int>> Grid = new Dictionary<long, List<int>>();
				for( int i = 0; i < Hot.Count; i++ ) {
					long k = _Cell( Hot[i].X, Hot[i].Y, Hot[i].Z, fLink );
					List<int> L;
					if( !Grid.TryGetValue( k, out L ) ) Grid[k] = L = new List<int>();
					L.Add( i );
				}
				for( int i = 0; i < Hot.Count; i++ ) {
					LmSample a = Hot[i];
					for( int dx = -1; dx <= 1; dx++ ) for( int dy = -1; dy <= 1; dy++ ) for( int dz = -1; dz <= 1; dz++ ) {
						List<int> L;
						if( !Grid.TryGetValue( _Cell( a.X + dx * fLink, a.Y + dy * fLink, a.Z + dz * fLink, fLink ), out L ) ) continue;
						foreach( int j in L ) {
							if( j <= i ) continue;
							LmSample b = Hot[j];
							if( (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z) > fLink * fLink ) continue;
							if( a.NX * b.NX + a.NY * b.NY + a.NZ * b.NZ < 0.9 ) continue;
							int ra = _Find( anParent, i ), rb = _Find( anParent, j );
							if( ra != rb ) anParent[ra] = rb;
						}
					}
				}
				var Spots = Enumerable.Range( 0, Hot.Count ).GroupBy( i => _Find( anParent, i ) ).Where( g => g.Count() >= nMin ).OrderByDescending( g => g.Count() ).ToList();
				// (every texel by cell, for the falloff around a spot)
				const double fAll = 8;
				Dictionary<long, List<int>> All = new Dictionary<long, List<int>>();
				if( fOff < 0 ) {
					for( int i = 0; i < S.Samples.Count; i++ ) {
						long k = _Cell( S.Samples[i].X, S.Samples[i].Y, S.Samples[i].Z, fAll );
						List<int> L;
						if( !All.TryGetValue( k, out L ) ) All[k] = L = new List<int>();
						L.Add( i );
					}
				}
				List<Lamp> Lamps = new List<Lamp>();
				foreach( var g in Spots ) {
					List<LmSample> T = g.Select( i => Hot[i] ).ToList();
					double cx = T.Average( s => s.X ), cy = T.Average( s => s.Y ), cz = T.Average( s => s.Z );
					double nx = T.Average( s => s.NX ), ny = T.Average( s => s.NY ), nz = T.Average( s => s.NZ ), nl = Math.Sqrt( nx * nx + ny * ny + nz * nz );
					if( nl < 1e-6 ) continue;
					nx /= nl; ny /= nl; nz /= nl;
					// (the spot's radius in its plane: the root-mean-square distance of its texels from the centre x sqrt 2)
					double fRho = Math.Sqrt( 2 * T.Average( s => (s.X - cx) * (s.X - cx) + (s.Y - cy) * (s.Y - cy) + (s.Z - cz) * (s.Z - cz) ) );
					Lamp P = new Lamp { Texels = T.Count };
					P.What = string.Format( IC, "{0} texels on a {1} at ({2:0.0}, {3:0.0}, {4:0.0}), radius {5:0.0}", T.Count, ny < -0.6 ? "ceiling" : ny > 0.6 ? "floor" : Math.Abs( ny ) < 0.4 ? "wall" : "slope", cx, cy, cz, fRho );
					double fD = fOff;
					double[] K = { 0, 0, 0 };
					if( fOff < 0 ) {
						// The surface around the spot: (r, r, g, b) of texels in its plane out to three radii (at least 12 units)...
						double fReach = Math.Max( 12, 3 * fRho );
						List<double[]> Ring = new List<double[]>();
						int nC = (int)Math.Ceiling( fReach / fAll );
						for( int dx = -nC; dx <= nC; dx++ ) for( int dy = -nC; dy <= nC; dy++ ) for( int dz = -nC; dz <= nC; dz++ ) {
							List<int> L;
							if( !All.TryGetValue( _Cell( cx + dx * fAll, cy + dy * fAll, cz + dz * fAll, fAll ), out L ) ) continue;
							foreach( int i in L ) {
								LmSample s = S.Samples[i];
								if( s.NX * nx + s.NY * ny + s.NZ * nz < 0.9 ) continue;
								double ex = s.X - cx, ey = s.Y - cy, ez = s.Z - cz, h = ex * nx + ey * ny + ez * nz;
								if( Math.Abs( h ) > 1 ) continue;
								double r2 = ex * ex + ey * ey + ez * ez - h * h;
								if( r2 > fReach * fReach ) continue;
								Ring.Add( new[] { Math.Sqrt( Math.Max( 0, r2 ) ), s.R, s.G, s.B } );
							}
						}
						double fBest = double.MaxValue;
						for( double d = 0.5; d <= 60; d *= 1.08 ) {
							double fErr = 0;
							double[] Kd = new double[3];
							for( int c = 0; c < 3; c++ ) {
								// (least squares of level = K g + C over the unsaturated texels, K, C >= 0)
								double sg = 0, sgg = 0, sl = 0, sgl = 0; int m = 0;
								foreach( double[] q in Ring ) {
									if( q[1 + c] >= 245 ) continue;
									double gq = d / Math.Pow( d * d + q[0] * q[0], 1.5 );
									sg += gq; sgg += gq * gq; sl += q[1 + c]; sgl += gq * q[1 + c]; m++;
								}
								if( m < 8 ) { fErr = double.MaxValue; break; }
								double det = m * sgg - sg * sg, k = det > 1e-12 ? (m * sgl - sg * sl) / det : 0, cc = det > 1e-12 ? (sl - k * sg) / m : sl / m;
								if( cc < 0 ) { cc = 0; k = sgg > 0 ? sgl / sgg : 0; }
								if( k < 0 ) { k = 0; cc = sl / m; }
								Kd[c] = k;
								foreach( double[] q in Ring ) {
									double v = k * d / Math.Pow( d * d + q[0] * q[0], 1.5 ) + cc;
									if( q[1 + c] >= 245 ) { if( v < 250 ) fErr += (250 - v) * (250 - v); }
									else fErr += (v - q[1 + c]) * (v - q[1 + c]);
								}
							}
							if( fErr < fBest ) { fBest = fErr; fD = d; K = Kd; }
						}
						if( fBest == double.MaxValue ) { fD = 2; }
						P.Fit = Ring.Count > 0 && fBest < double.MaxValue ? Math.Sqrt( fBest / (3 * Ring.Count) ) : -1;
					}
					P.D = fD;
					P.X = cx + nx * fD; P.Y = cy + ny * fD; P.Z = cz + nz * fD;
					for( int c = 0; c < 3; c++ ) P.A[c] = K[c] * Math.PI / 255;
					if( P.A.Max() <= 0 ) {
						// (no fit: the spot's own colour, radius 80 x intensity 1)
						double r = T.Average( s => (double)s.R ), gr = T.Average( s => (double)s.G ), b = T.Average( s => (double)s.B ), m = Math.Max( r, Math.Max( gr, b ) );
						P.A = new[] { 228 * r / m, 228 * gr / m, 228 * b / m };
					}
					Lamps.Add( P );
				}
				// One lamp seen on two surfaces: join those within fMerge units...
				List<Lamp> Joined = new List<Lamp>();
				foreach( Lamp P in Lamps ) {
					Lamp Q = Joined.FirstOrDefault( q => (q.X - P.X) * (q.X - P.X) + (q.Y - P.Y) * (q.Y - P.Y) + (q.Z - P.Z) * (q.Z - P.Z) <= fMerge * fMerge );
					if( Q == null ) { Joined.Add( P ); continue; }
					double wq = Q.Texels, wp = P.Texels, ws = wq + wp;
					Q.X = (Q.X * wq + P.X * wp) / ws; Q.Y = (Q.Y * wq + P.Y * wp) / ws; Q.Z = (Q.Z * wq + P.Z * wp) / ws;
					for( int c = 0; c < 3; c++ ) Q.A[c] = (Q.A[c] * wq + P.A[c] * wp) / ws;
					Q.Texels += P.Texels;
					Q.What += "; + " + P.What;
				}
				List<ApeLight> Real = null;
				if( Opt( "-ref" ) != null ) Real = ApeFile.Read( File.ReadAllBytes( Opt( "-ref" ) ) ).Lights.Where( l => (l.Flags & 0x20) != 0 && l.Type != 2 && l.Type != 3 ).ToList();
				List<string> Out = new List<string>();
				Out.Add( string.Format( IC, "# {0}: floor 0/0/0; sky h 0/0/0 z 0/0/0", asArgs[2] ) );
				Out.Add( string.Format( IC, "# lmseeds: {0} lamps from {1} spots of {2}+ texels at {3}+", Joined.Count, Lamps.Count, nMin, nLevel ) );
				int n = 0;
				foreach( Lamp P in Joined ) {
					n++;
					double m = P.A.Max(), fRadius = 80, fI = m / (2.85 * fRadius);
					if( fI > 2 ) { fRadius = Math.Min( 190, m / 5.7 ); fI = m / (2.85 * fRadius); }
					Out.Add( string.Format( IC, "lamp{0:000} 1 {1:0.##} {2:0.##} {3:0.##} 0 0 0 {4:0.##} {5:0.###} {6:0.###} {7:0.###} {8:0.####}", n, P.X, P.Y, P.Z, fRadius, P.A[0] / m, P.A[1] / m, P.A[2] / m, fI ) );
					string sRef = "";
					if( Real != null && Real.Count > 0 ) {
						ApeLight Near = Real.OrderBy( l => (l.Sphere.Pos.X - P.X) * (l.Sphere.Pos.X - P.X) + (l.Sphere.Pos.Y - P.Y) * (l.Sphere.Pos.Y - P.Y) + (l.Sphere.Pos.Z - P.Z) * (l.Sphere.Pos.Z - P.Z) ).First();
						double d = Math.Sqrt( (Near.Sphere.Pos.X - P.X) * (Near.Sphere.Pos.X - P.X) + (Near.Sphere.Pos.Y - P.Y) * (Near.Sphere.Pos.Y - P.Y) + (Near.Sphere.Pos.Z - P.Z) * (Near.Sphere.Pos.Z - P.Z) );
						sRef = string.Format( IC, "; nearest real light {0:0.0} away (radius {1:0} x {2:0.##} = amp {3:0})", d, Near.Sphere.Radius, Near.Intensity, 2.85 * Near.Sphere.Radius * Near.Intensity * (Near.Type == 0 ? 20 : 1) );
					}
					Console.WriteLine( string.Format( IC, "  lamp{0:000} at ({1:0.0}, {2:0.0}, {3:0.0}), {4:0.0} off, amp {5:0}/{6:0}/{7:0}: {8}{9}", n, P.X, P.Y, P.Z, P.D, P.A[0], P.A[1], P.A[2], P.What, sRef ) );
				}
				File.WriteAllLines( asArgs[3], Out );
				Console.WriteLine( "{0} lamps written: {1}", Joined.Count, asArgs[3] );
				if( Real != null ) {
					Func<double, double, double, double> NearReal = ( x, y, z ) => Real.Count == 0 ? 1e9 : Real.Min( l => Math.Sqrt( (l.Sphere.Pos.X - x) * (l.Sphere.Pos.X - x) + (l.Sphere.Pos.Y - y) * (l.Sphere.Pos.Y - y) + (l.Sphere.Pos.Z - z) * (l.Sphere.Pos.Z - z) ) );
					Func<ApeLight, double> NearLamp = l => Joined.Count == 0 ? 1e9 : Joined.Min( p => Math.Sqrt( (l.Sphere.Pos.X - p.X) * (l.Sphere.Pos.X - p.X) + (l.Sphere.Pos.Y - p.Y) * (l.Sphere.Pos.Y - p.Y) + (l.Sphere.Pos.Z - p.Z) * (l.Sphere.Pos.Z - p.Z) ) );
					Console.WriteLine( "against the source's {0} baked lights: {1} lamps within 3 units of one, {2} within 6, {3} within 12 (of {4}); {5} real lights have a lamp within 6", Real.Count,
						Joined.Count( p => NearReal( p.X, p.Y, p.Z ) <= 3 ), Joined.Count( p => NearReal( p.X, p.Y, p.Z ) <= 6 ), Joined.Count( p => NearReal( p.X, p.Y, p.Z ) <= 12 ), Joined.Count, Real.Count( l => NearLamp( l ) <= 6 ) );
				}
			}
			return 0;
		}
	}
}
