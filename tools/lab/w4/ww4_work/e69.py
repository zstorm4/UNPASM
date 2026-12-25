exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("else bSome = true; } if( !bAll0 ) continue;","else bSome = true; } if( !bAll0 || !bSome ) continue;"),
("					bool bGood = false;\n","					bool bGood = false;\n") if False else ("					if( !bGood ) Console.WriteLine( \"{0}: the volumes' keys: no order found","""					if( !bGood && bSay ) {
						Console.WriteLine( "    volumes by their keys: {0}", string.Join( " ", Tl.Far.OrderBy( q => q.Value ).Select( q => q.Key + ":" + q.Value ) ) ); var Z = Tl.Far.Where( q => q.Value == 0 ).Select( q => q.Key ).ToList(); int nSaid = 0;
						foreach( string k in Kinds ) { var H = Orders[k].Select( n => { Vec3[] q = At( n ); return Tl.Tch.Of( q[0], q[1], q[2] ); } ).ToList(); int nAllZ = H.Count( h => Z.All( v => h.Contains( v ) ) ), nOnly = H.Count( h => Z.All( v => h.Contains( v ) ) && h.All( v => !Tl.Far.ContainsKey( v ) || Tl.Far[v] == 0 ) ); if( nAllZ > 0 && nSaid++ < 30 ) Console.WriteLine( "      kind {0} {1} flags {2:x}: {3} triangles, {4} touch all of the last volumes, {5} of them no other", Kinds.IndexOf( k ), MatOf[k].Layers[0].Texnames[0], MatOf[k].Flags | MatOf[k].Commands.Flags, H.Count, nAllZ, nOnly ); }
					}
					if( !bGood ) Console.WriteLine( "{0}: the volumes' keys: no order found"""),
])
