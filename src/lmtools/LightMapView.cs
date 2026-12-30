//////////////////////////////////////////////////////////////////////////////////////
// LightMapView.cs - a world's lightmapping seen from above, retail's beside a rebuild's:
//   lmmap.
//
// Author: Claude
//////////////////////////////////////////////////////////////////////////////////////
// The two master files pack their lightmaps differently (pasm's layout and lumel size
// change with the lights), so their pages can't be laid side by side. Instead every
// upward-facing lightmapped triangle of the retail world is drawn in a view from above
// (the highest wins: a roof hides the floor under it), and each pixel reads both lightmaps
// bilinearly where it falls, as the game shows them: retail's by the triangle's own UVs,
// the rebuild's by the triangle found there by its corners (LightRefine.Lit / Sample, as
// lmcompare and lmrefine do). (Until 11/13 21:30 the texels were drawn as points and grown
// a few pixels, which left a grid of blocks and gaps where texels are far apart: we06's
// 8.8 units were 12 pixels.) A third picture is the difference, rebuild minus retail in
// luminance: red where the rebuild is brighter, blue where it's darker, grey where they
// match (full colour at 40 levels). Both pictures share one display gain: -gain, else
// retail's 98th percentile brought to 235. The numbers in lmmap.txt are over the texels.
//
// lmmap <retail mst> <rebuilt mst> <out folder> <retail world>=<rebuilt world>...
//   [-px n] [-samples n] [-gain f] [-region x0 z0 x1 z1] [-below y] [-vertlit] [-edges h]
// Writes <world>_retail.jpg, <world>_rebuilt.jpg, <world>_diff.jpg and lmmap.txt (a line a
// world: samples, found, RMS and mean difference per channel over every texel, share off
// by more than 16, the picture's size and the world units a pixel).
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 11/13/26 Claude      Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Unpasm {

	static class LightMapView {
		static readonly CultureInfo IC = CultureInfo.InvariantCulture;
		const int EMPTY = unchecked( (int)0xff18181c );
		const int MISSING = unchecked( (int)0xffff00ff );

		public static int Run( string[] asArgs ) {
			Func<string, string> Opt = k => { int i = Array.IndexOf( asArgs, k ); return i > 0 && i + 1 < asArgs.Length ? asArgs[i + 1] : null; };
			int nPx = Opt( "-px" ) != null ? int.Parse( Opt( "-px" ) ) : 1000;
			int nSamples = Opt( "-samples" ) != null ? int.Parse( Opt( "-samples" ) ) : 2000000;
			double fGain = Opt( "-gain" ) != null ? double.Parse( Opt( "-gain" ), IC ) : 0;
			string sOut = asArgs[3];
			Directory.CreateDirectory( sOut );
			var Pairs = asArgs.Skip( 4 ).Where( s => s.Contains( "=" ) ).Select( s => s.Split( '=' ) ).ToList();
			List<string> Summary = new List<string>();
			using( Mst R = new Mst( asArgs[1] ) )
			using( Mst B = new Mst( asArgs[2] ) ) {
				foreach( string[] p in Pairs ) {
					MstEntry er = R.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, p[0], StringComparison.OrdinalIgnoreCase ) );
					MstEntry eb = B.Entries.FirstOrDefault( x => x.Ext == "wld" && string.Equals( x.Base, p[1], StringComparison.OrdinalIgnoreCase ) );
					if( er == null || eb == null ) { Console.WriteLine( "{0}={1}: not in both master files", p[0], p[1] ); continue; }
					XbWorld wr = XbWorld.Read( R, er ), wb = XbWorld.Read( B, eb );
					var Objects = wr.Shapes.Where( s => s.Type == XbWorld.SHAPE_MESH && !string.IsNullOrEmpty( s.MeshName ) && (s.MeshInstFlags & 0x8) != 0 ).Select( s => Tuple.Create( LmScene.CasterName( s ), s.Mtx ) ).ToList();
					LmScene S = LmScene.Build( R, wr, Objects, nSamples );
					var Lit = LightRefine.Lit( B, wb );
					// (each of retail's triangles paired with the rebuild's of the same key and the same place among them, the place
					// found by its own lightmap UVs among retail's: stacked triangles with the same corners each keep their own
					// lightmap, where the first alone stood for all of them before (retail against retail 1.6 off on Station 2)...)
					var LitR = LightRefine.LitAll( R, wr );
					var LitB = LightRefine.LitAll( B, wb );
					var TriPick = new Tuple<XbTex, double[]>[S.TriData.Count];
					for( int t = 0; t < S.TriData.Count; t++ ) {
						List<Tuple<XbTex, double[]>> Lr, Lb;
						if( !LitB.TryGetValue( S.TriKeys[t], out Lb ) ) continue;
						int nAt = 0;
						if( Lb.Count > 1 && LitR.TryGetValue( S.TriKeys[t], out Lr ) ) {
							int[] o = S.TriOrder[t];
							double[] uvT = S.TriUV[t], uvK = o.SelectMany( j => new[] { uvT[2 * j], uvT[2 * j + 1] } ).ToArray();
							for( int j = 0; j < Lr.Count; j++ ) {
								if( Lr[j].Item1.Width != S.TriTex[t].Width || Lr[j].Item1.Height != S.TriTex[t].Height ) continue;
								bool bSame = true;
								for( int c = 0; c < 6 && bSame; c++ ) if( Math.Abs( Lr[j].Item2[c] - uvK[c] ) > 1e-6 ) bSame = false;
								if( bSame ) { nAt = j; break; }
							}
						}
						TriPick[t] = Lb[Math.Min( nAt, Lb.Count - 1 )];
					}
					// (-vertlit: the rebuild's vertex-lit corners, position and colour 0-255, of materials without a lightmap)
					List<double[]> VertLit = new List<double[]>();
					if( asArgs.Contains( "-vertlit" ) ) {
						foreach( XbMesh Mesh in wb.Meshes ) foreach( XbMaterial Mtl in Mesh.Materials ) {
							if( Mtl.LightMaps.Count > 0 && Mtl.LightMaps[0].Tex != null ) continue;
							foreach( XbCluster Cl in Mtl.Clusters ) foreach( int[] tv in Mesh.Triangles( Cl ) ) foreach( int iv in tv ) {
								XbMesh.Vertex v = Mesh.GetVertex( Cl.VB, iv );
								if( v.Norm.Y < 0.7f ) continue;		// (upward-facing corners only: a wall's foot is not the ground)
								VertLit.Add( new double[] { v.Pos.X, v.Pos.Y, v.Pos.Z, (v.ARGB >> 16) & 0xff, (v.ARGB >> 8) & 0xff, v.ARGB & 0xff } );
							}
						}
					}
					int N = S.Samples.Count;
					// Both colours per sample (0-255), the rebuild's at the same point of the same triangle...
					int[][] Ret = new int[N][], Reb = new int[N][];
					int nFound = 0, nOff16 = 0;
					double[] Sq = new double[3], Sum = new double[3];
					for( int i = 0; i < N; i++ ) {
						LmSample s = S.Samples[i];
						Ret[i] = new[] { s.R, s.G, s.B };
						Tuple<XbTex, double[]> t = s.TriIdx >= 0 ? TriPick[s.TriIdx] : null;
						if( t == null && (s.TriIdx >= 0 || !Lit.TryGetValue( s.TriKey, out t )) ) continue;
						double[] uv = t.Item2, w = s.Bary;
						double[] c = LightRefine.Sample( t.Item1, w[0] * uv[0] + w[1] * uv[2] + w[2] * uv[4], w[0] * uv[1] + w[1] * uv[3] + w[2] * uv[5] );
						Reb[i] = new[] { (int)Math.Round( c[0] ), (int)Math.Round( c[1] ), (int)Math.Round( c[2] ) };
						nFound++;
						int nMax = 0;
						for( int ch = 0; ch < 3; ch++ ) { double d = Reb[i][ch] - Ret[i][ch]; Sq[ch] += d * d; Sum[ch] += d; nMax = Math.Max( nMax, (int)Math.Abs( d ) ); }
						if( nMax > 16 ) nOff16++;
					}
					// The view: upward-facing samples, bounds from their spread (outliers trimmed), north (+z) up...
					List<int> Up = Enumerable.Range( 0, N ).Where( i => S.Samples[i].NY >= 0.5 ).ToList();
					if( Up.Count == 0 ) { Console.WriteLine( "{0}: no upward-facing texels", p[0] ); continue; }
					double[] Xs = Up.Select( i => S.Samples[i].X ).OrderBy( v => v ).ToArray(), Zs = Up.Select( i => S.Samples[i].Z ).OrderBy( v => v ).ToArray();
					double x0 = Xs[(int)(Xs.Length * 0.002)], x1 = Xs[(int)(Xs.Length * 0.998)], z0 = Zs[(int)(Zs.Length * 0.002)], z1 = Zs[(int)(Zs.Length * 0.998)];
					double fMargin = 0.02 * Math.Max( x1 - x0, z1 - z0 );
					x0 -= fMargin; x1 += fMargin; z0 -= fMargin; z1 += fMargin;
					// (-region x0 z0 x1 z1: a close-up of that part of the world instead; -below y: only what's under y, to see
					// under roofs)...
					int nRegion = Array.IndexOf( asArgs, "-region" );
					if( nRegion > 0 ) {
						x0 = double.Parse( asArgs[nRegion + 1], IC ); z0 = double.Parse( asArgs[nRegion + 2], IC );
						x1 = double.Parse( asArgs[nRegion + 3], IC ); z1 = double.Parse( asArgs[nRegion + 4], IC );
					}
					double fBelow = Opt( "-below" ) != null ? double.Parse( Opt( "-below" ), IC ) : double.MaxValue;
					bool bSkipMissing = asArgs.Contains( "-skipmissing" );
					Console.WriteLine( string.Format( IC, "  {0}: x {1:0.#}..{2:0.#}, z {3:0.#}..{4:0.#} (the picture's top is z {4:0.#})", p[0], x0, x1, z0, z1 ) );
					double fScale = nPx / Math.Max( x1 - x0, z1 - z0 );
					int W = Math.Max( 1, (int)Math.Ceiling( (x1 - x0) * fScale ) ), H = Math.Max( 1, (int)Math.Ceiling( (z1 - z0) * fScale ) );
					// (each upward-facing lightmapped triangle drawn top-down, the highest winning, and each pixel its lightmaps
					// read bilinearly where it falls, as the game shows them: drawing the texels as points left a grid of
					// blocks and gaps where texels are far apart, we06's 8.8 units being 12 pixels)
					int[] PixTri = new int[W * H];
					double[] Top = new double[W * H];
					float[] PixW = new float[W * H * 3];
					for( int k = 0; k < PixTri.Length; k++ ) { PixTri[k] = -1; Top[k] = double.NegativeInfinity; }
					for( int t = 0; t < S.TriData.Count; t++ ) {
						double[] D = S.TriData[t];
						double mx = D[9] + D[12] + D[15], my = D[10] + D[13] + D[16], mz = D[11] + D[14] + D[17], ml = Math.Sqrt( mx * mx + my * my + mz * mz );
						if( ml == 0 || my / ml < 0.5 ) continue;
						if( bSkipMissing ) {
							// (-skipmissing: a retail triangle the rebuild's source leaves out on purpose is not drawn, so what
							// lies under it shows in both pictures: we03's two ground slivers...)
							string sK = S.TriKeys[t];
							string sO = sK.EndsWith( "|+" ) ? sK.Substring( 0, sK.Length - 1 ) + "-" : sK.EndsWith( "|-" ) ? sK.Substring( 0, sK.Length - 1 ) + "+" : sK;
							if( !Lit.ContainsKey( sK ) && !Lit.ContainsKey( sO ) ) continue;
						}
						double[] PX = { (D[0] - x0) * fScale, (D[3] - x0) * fScale, (D[6] - x0) * fScale };
						double[] PY = { (z1 - D[2]) * fScale, (z1 - D[5]) * fScale, (z1 - D[8]) * fScale };
						double fDen = (PY[1] - PY[2]) * (PX[0] - PX[2]) + (PX[2] - PX[1]) * (PY[0] - PY[2]);
						if( Math.Abs( fDen ) < 1e-12 ) continue;
						int xa = Math.Max( 0, (int)Math.Floor( PX.Min() ) ), xb = Math.Min( W - 1, (int)Math.Ceiling( PX.Max() ) );
						int ya = Math.Max( 0, (int)Math.Floor( PY.Min() ) ), yb = Math.Min( H - 1, (int)Math.Ceiling( PY.Max() ) );
						for( int y = ya; y <= yb; y++ ) for( int x = xa; x <= xb; x++ ) {
							double px = x + 0.5, py = y + 0.5;
							double w0 = ((PY[1] - PY[2]) * (px - PX[2]) + (PX[2] - PX[1]) * (py - PY[2])) / fDen;
							double w1 = ((PY[2] - PY[0]) * (px - PX[2]) + (PX[0] - PX[2]) * (py - PY[2])) / fDen;
							double w2 = 1 - w0 - w1;
							if( w0 < -1e-6 || w1 < -1e-6 || w2 < -1e-6 ) continue;
							double fY = w0 * D[1] + w1 * D[4] + w2 * D[7];
							int k = y * W + x;
							if( fY <= Top[k] || fY > fBelow ) continue;
							Top[k] = fY; PixTri[k] = t;
							PixW[k * 3] = (float)w0; PixW[k * 3 + 1] = (float)w1; PixW[k * 3 + 2] = (float)w2;
						}
					}
					// (one display gain for both pictures: the given one, else retail's 98th percentile brought to 235, 1-3x)
					double fShow = fGain;
					if( fShow <= 0 ) {
						double[] Lum = Up.Select( i => 0.30 * Ret[i][0] + 0.59 * Ret[i][1] + 0.11 * Ret[i][2] ).OrderBy( v => v ).ToArray();
						fShow = Math.Max( 1, Math.Min( 3, 235 / Math.Max( 1, Lum[(int)(Lum.Length * 0.98)] ) ) );
					}
					Func<int[], int> Shown = c => {
						int r = Math.Min( 255, (int)(c[0] * fShow) ), g = Math.Min( 255, (int)(c[1] * fShow) ), b = Math.Min( 255, (int)(c[2] * fShow) );
						return unchecked( (int)0xff000000 ) | (r << 16) | (g << 8) | b;
					};
					int[] ImgR = new int[W * H], ImgB = new int[W * H], ImgD = new int[W * H];
					for( int k = 0; k < PixTri.Length; k++ ) {
						int t = PixTri[k];
						if( t < 0 ) { ImgR[k] = ImgB[k] = ImgD[k] = EMPTY; continue; }
						double[] w = { PixW[k * 3], PixW[k * 3 + 1], PixW[k * 3 + 2] }, uvR = S.TriUV[t];
						double[] cR = LightRefine.Sample( S.TriTex[t], w[0] * uvR[0] + w[1] * uvR[2] + w[2] * uvR[4], w[0] * uvR[1] + w[1] * uvR[3] + w[2] * uvR[5] );
						int[] PR = { (int)Math.Round( cR[0] ), (int)Math.Round( cR[1] ), (int)Math.Round( cR[2] ) };
						ImgR[k] = Shown( PR );
						// (the rebuild's lightmap at the same point, by the key's corner order)
						Tuple<XbTex, double[]> lt = TriPick[t];
						if( lt == null ) {
							// (the picture only: a face the rebuild has wound the other way is still the surface drawn there;
							// we03's two ground slivers, which retail's stripper turned over after the bake...)
							string sKey = S.TriKeys[t];
							string sOther = sKey.EndsWith( "|+" ) ? sKey.Substring( 0, sKey.Length - 1 ) + "-" : sKey.EndsWith( "|-" ) ? sKey.Substring( 0, sKey.Length - 1 ) + "+" : null;
							if( sOther == null || !Lit.TryGetValue( sOther, out lt ) ) lt = null;
						}
						int[] PB;
						if( lt == null ) {
							// (-vertlit: where the rebuild has no lightmap for the surface, the baked vertex colours of its
							// vertex-lit triangles nearest the point (the two nearest corners within 12 units, by distance):
							// we03's ground slivers, lit by vertex radiosity since 11/16...)
							double[] Dt = S.TriData[t];
							double qx = w[0] * Dt[0] + w[1] * Dt[3] + w[2] * Dt[6], qy = w[0] * Dt[1] + w[1] * Dt[4] + w[2] * Dt[7], qz = w[0] * Dt[2] + w[1] * Dt[5] + w[2] * Dt[8];
							double d1 = double.MaxValue, d2 = double.MaxValue; int n1 = -1, n2 = -1;
							for( int i = 0; i < VertLit.Count; i++ ) {
								double[] V = VertLit[i];
								if( Math.Abs( V[1] - qy ) > 0.1 ) continue;		// (corners at the surface's own height only)
								double d = (V[0] - qx) * (V[0] - qx) + (V[1] - qy) * (V[1] - qy) + (V[2] - qz) * (V[2] - qz);
								if( d < d1 ) { d2 = d1; n2 = n1; d1 = d; n1 = i; } else if( d < d2 ) { d2 = d; n2 = i; }
							}
							if( n1 < 0 || d1 > 144 ) { ImgB[k] = ImgD[k] = MISSING; continue; }
							d1 = Math.Sqrt( d1 ); d2 = n2 < 0 ? 1e9 : Math.Sqrt( d2 );
							double f1 = d2 / Math.Max( 1e-9, d1 + d2 ), f2 = 1 - f1;
							double[] V1 = VertLit[n1], V2 = n2 < 0 ? V1 : VertLit[n2];
							PB = new[] { (int)Math.Round( f1 * V1[3] + f2 * V2[3] ), (int)Math.Round( f1 * V1[4] + f2 * V2[4] ), (int)Math.Round( f1 * V1[5] + f2 * V2[5] ) };
						} else {
							int[] o = S.TriOrder[t];
							double b0 = w[o[0]], b1 = w[o[1]], b2 = w[o[2]];
							double[] uv = lt.Item2;
							double[] cB = LightRefine.Sample( lt.Item1, b0 * uv[0] + b1 * uv[2] + b2 * uv[4], b0 * uv[1] + b1 * uv[3] + b2 * uv[5] );
							PB = new[] { (int)Math.Round( cB[0] ), (int)Math.Round( cB[1] ), (int)Math.Round( cB[2] ) };
						}
						ImgB[k] = Shown( PB );
						double fL = 0.30 * (PB[0] - PR[0]) + 0.59 * (PB[1] - PR[1]) + 0.11 * (PB[2] - PR[2]);
						double fT = Math.Min( 1, Math.Abs( fL ) / 40 );
						int[] Base = { 60, 60, 60 }, To = fL > 0 ? new[] { 255, 64, 32 } : new[] { 32, 128, 255 };
						int cr = (int)(Base[0] + fT * (To[0] - Base[0])), cg = (int)(Base[1] + fT * (To[1] - Base[1])), cb = (int)(Base[2] + fT * (To[2] - Base[2]));
						ImgD[k] = unchecked( (int)0xff000000 ) | (cr << 16) | (cg << 8) | cb;
					}
					// (-edges h: an outline wherever the surface seen from above steps by more than h units, on the lower side, in all
					// three pictures alike: where the lightmap's texels are many pixels wide (we06: 12) the light is only soft blobs,
					// and kerbs, platforms and roofs give the eye something to place them by.  Light on dark, dark on light...)
					if( Opt( "-edges" ) != null ) {
						double fEdge = double.Parse( Opt( "-edges" ), IC );
						bool[] Edge = new bool[W * H];
						for( int y = 0; y < H; y++ ) for( int x = 0; x < W; x++ ) {
							int k = y * W + x;
							if( PixTri[k] < 0 ) continue;
							foreach( int nb in new[] { x + 1 < W ? k + 1 : -1, y + 1 < H ? k + W : -1 } ) {
								if( nb < 0 || PixTri[nb] < 0 ) continue;
								if( Math.Abs( Top[k] - Top[nb] ) > fEdge ) Edge[Top[k] < Top[nb] ? k : nb] = true;
							}
						}
						foreach( int[] Img in new[] { ImgR, ImgB, ImgD } ) {
							for( int k = 0; k < Img.Length; k++ ) {
								if( !Edge[k] || Img[k] == EMPTY || Img[k] == MISSING ) continue;
								int r = (Img[k] >> 16) & 255, g = (Img[k] >> 8) & 255, bl = Img[k] & 255;
								if( 0.30 * r + 0.59 * g + 0.11 * bl < 110 ) { r = (r * 55 + 190 * 45) / 100; g = (g * 55 + 190 * 45) / 100; bl = (bl * 55 + 200 * 45) / 100; }
								else { r = r * 45 / 100; g = g * 45 / 100; bl = bl * 45 / 100; }
								Img[k] = unchecked( (int)0xff000000 ) | (r << 16) | (g << 8) | bl;
							}
						}
					}
					_Save( ImgR, W, H, Path.Combine( sOut, p[0] + "_retail.jpg" ) );
					_Save( ImgB, W, H, Path.Combine( sOut, p[0] + "_rebuilt.jpg" ) );
					_Save( ImgD, W, H, Path.Combine( sOut, p[0] + "_diff.jpg" ) );
					double n = Math.Max( 1, nFound );
					string sLine = string.Format( IC, "{0}={1} samples {2} found {3} rms {4:0.0}/{5:0.0}/{6:0.0} mean {7:+0.0;-0.0;0.0}/{8:+0.0;-0.0;0.0}/{9:+0.0;-0.0;0.0} off16 {10:0.0}% image {11}x{12} units/px {13:0.##} gain {14:0.##}",
						p[0], p[1], N, nFound, Math.Sqrt( Sq[0] / n ), Math.Sqrt( Sq[1] / n ), Math.Sqrt( Sq[2] / n ), Sum[0] / n, Sum[1] / n, Sum[2] / n, 100.0 * nOff16 / n, W, H, 1 / fScale, fShow );
					Console.WriteLine( sLine );
					Summary.Add( sLine );
				}
			}
			File.WriteAllLines( Path.Combine( sOut, "lmmap.txt" ), Summary );
			return 0;
		}

		static void _Save( int[] Img, int W, int H, string sFile ) {
			using( Bitmap Bmp = new Bitmap( W, H, PixelFormat.Format32bppArgb ) ) {
				BitmapData D = Bmp.LockBits( new Rectangle( 0, 0, W, H ), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb );
				for( int y = 0; y < H; y++ ) Marshal.Copy( Img, y * W, D.Scan0 + y * D.Stride, W );
				Bmp.UnlockBits( D );
				ImageCodecInfo Jpeg = ImageCodecInfo.GetImageEncoders().First( c => c.FormatID == ImageFormat.Jpeg.Guid );
				EncoderParameters P = new EncoderParameters( 1 );
				P.Param[0] = new EncoderParameter( System.Drawing.Imaging.Encoder.Quality, 90L );
				Bmp.Save( sFile, Jpeg, P );
			}
		}
	}
}
