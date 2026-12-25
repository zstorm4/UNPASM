exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("					Func<string, long> Grp = k => KindOrder.IsTranslucent( MatOf[k] ) ? 1L << 40 : 0;","""					// (but where the number is all that keeps two kinds apart it is the art's, and stays, with what it says of their order)
					bool bNums; { var Kept = MatOf.Values.Select( m => Tuple.Create( m, m.Commands.OrderNum, m.Layers.Select( l => l.Commands.OrderNum ).ToArray() ) ).ToList(); foreach( var q in Kept ) { q.Item1.Commands.OrderNum = 0; foreach( var l in q.Item1.Layers ) l.Commands.OrderNum = 0; } bNums = MatOf.Values.Select( m => KindOrder.FullKey( m ) ).Distinct().Count() < MatOf.Count; foreach( var q in Kept ) { q.Item1.Commands.OrderNum = q.Item2; for( int l = 0; l < q.Item3.Length; l++ ) q.Item1.Layers[l].Commands.OrderNum = q.Item3[l]; } if( bNums ) Console.WriteLine( "{0}: two kinds are apart by their order numbers alone: the numbers stay", sWorld ); }
					Func<string, long> Grp = k => (KindOrder.IsTranslucent( MatOf[k] ) ? 1L << 40 : 0) - (bNums ? MatOf[k].Commands.OrderNum : 0);"""),
("if( MatOf.Values.Any( m => m.Commands.OrderNum != 0 ) ) {","if( !bNums && MatOf.Values.Any( m => m.Commands.OrderNum != 0 ) ) {"),
])
