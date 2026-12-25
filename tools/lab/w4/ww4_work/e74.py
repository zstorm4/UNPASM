exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("					Tl.NodeOf = ( u, n ) =>","""					// (what the lists alone say, where the volumes' whole orders leave the keys no way: how a material's two lists lie among each other is the charts' to say)
					var TosL = new Dictionary<string, Dictionary<long, HashSet<long>>>(); foreach( string k in Kinds ) TosL[k] = Orders[k].ToDictionary( n => n, n => new HashSet<long>() );
					{
						var InList = new HashSet<long>(); Action<string, List<long>> Chain = ( k, L ) => { for( int i = 1; i < L.Count; i++ ) if( L[i] != L[i - 1] ) TosL[k][L[i - 1]].Add( L[i] ); }; Func<long, long> Nd = i => { int p; return Key.TryGetValue( i, out p ) ? -1L - p : i; };
						foreach( LJ a in Ls ) foreach( var g in a.K.Select( q => a.T[q] ).Where( i => i >= 0 && !x.T[i].Back ).GroupBy( i => x.T[i].Seg * 1000L + x.T[i].Mtl ) ) { var L = g.Select( i => x.T[i].Seg * 1000000000L + x.T[i].Mtl * 1000000L + x.T[i].Index ).ToList(); foreach( long i in L ) InList.Add( i ); string k = KindOrder.FullKey( x.F.Segments[(int)(L[0] / 1000000000L)].Materials[(int)(L[0] / 1000000L % 1000)] ); Chain( k, L.Select( Nd ).ToList() ); }
						foreach( string k in Kinds ) foreach( var L in Ch[k] ) { var L2 = L.Where( i => !InList.Contains( i ) ).Select( Nd ).ToList(); Chain( k, L2 ); }
					}
					Tl.NodeOf = ( u, n ) =>"""),
("					for( int nSoft = 0; nSoft <= 6 && !bGood; nSoft += 2 ) {\n","					for( int nWay = 0; nWay < 2 && !bGood; nWay++ )\n					for( int nSoft = 0; nSoft <= 6 && !bGood; nSoft += 2 ) {\n						Tl.Tos = nWay == 0 ? Tos : TosL;\n"),
("in their order, over the last {2} kinds ({3} guesses at undrawn kinds' places given up)\", sWorld, Tl.Max + 1, Got.Count, nSoft );","in their order, over the last {2} kinds ({3} guesses at undrawn kinds' places given up{4})\", sWorld, Tl.Max + 1, Got.Count, nSoft, nWay == 0 ? \"\" : \"; by the lists alone, the charts to be asked\" );"),
])
