exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("		static void _KeyOrder( World x,","		static string _KeyOrder( World x,"),
("if( V.Count == 0 ) return; long nTop","if( V.Count == 0 ) return null; long nTop"),
("Console.WriteLine( \"{0}: the volumes' keys: {1} kinds put in their order, then one not\", sWorld, nDone ); return; }","if( bSay ) Console.WriteLine( \"{0}: the volumes' keys: {1} kinds put in their order, then one not\", sWorld, nDone ); return k; }"),
("			Console.WriteLine( \"{0}: the volumes' keys: the last {1} triangles in their order\", sWorld, nMax + 1 );\n","			Console.WriteLine( \"{0}: the volumes' keys: the last {1} triangles in their order\", sWorld, nMax + 1 ); return null;\n"),
("				var Lk = new List<ApeMaterial>(); foreach( string k in Kinds ) KindOrder.LinkIn( Lk, MatOf[k] ); var NameOf","				var Was = Kinds.ToList(); bool bGood = false; var OWas = Orders.ToDictionary( kv => kv.Key, kv => kv.Value );\n				for( int nTry = 0; nTry < 12 && !bGood; nTry++ ) {\n				var Lk = new List<ApeMaterial>(); foreach( string k in Kinds ) KindOrder.LinkIn( Lk, MatOf[k] ); var NameOf"),
("				_KeyOrder( x, Lk.Select( m => NameOf[m] ).ToList(), MatOf, Orders, Tos, At, sWorld, bSay );\n","""				string sBad = _KeyOrder( x, Lk.Select( m => NameOf[m] ).ToList(), MatOf, Orders, Tos, At, sWorld, bSay ); if( sBad == null ) { bGood = true; break; }
				// (an undrawn kind's place is only bounded by the drawn ones it stands with in a volume: it may lie earlier, before kinds it never meets)
				foreach( var kv in OWas ) Orders[kv.Key] = kv.Value; if( ((MatOf[sBad].Flags | MatOf[sBad].Commands.Flags) & 1u) == 0 ) break;
				var Kong = KindOrder.KongOrder( x.F ); int nLo = 0, nAt = Kinds.IndexOf( sBad );
				foreach( ApeSegment sg in x.F.Segments ) { if( sg.Name == "kinds" ) continue; var L = Kong[sg].Select( m => KindOrder.FullKey( m ) ).ToList(); int i = L.IndexOf( sBad ); if( i < 0 ) continue; for( int j = 0; j < i; j++ ) { bool bT = KindOrder.IsTranslucent( MatOf[L[j]] ) == KindOrder.IsTranslucent( MatOf[sBad] ) && MatOf[L[j]].Commands.OrderNum == MatOf[sBad].Commands.OrderNum; if( bT ) nLo = Math.Max( nLo, Kinds.IndexOf( L[j] ) + 1 ); } }
				if( nLo >= nAt ) break; Kinds.RemoveAt( nAt ); Kinds.Insert( nLo, sBad ); if( bSay ) Console.WriteLine( "    keys: the undrawn kind {0} from place {1} to {2}", MatOf[sBad].Layers[0].Texnames[0], nAt, nLo );
				}
				if( !bGood ) { Kinds = Was; Console.WriteLine( "{0}: the volumes' keys: no order found", sWorld ); }
"""),
])
ed('core/KindOrder.cs',[("		public static void LinkIn(","		public static bool IsTranslucent( ApeMaterial m ) { return s_Translucent.Contains( m.Commands.ShaderNum ); }\n		public static void LinkIn(")])
