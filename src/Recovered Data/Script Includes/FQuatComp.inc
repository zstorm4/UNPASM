#if defined _fquatcomp_included
	#endinput
#endif
#define _fquatcomp_included

// Combines two rotations
native FQuatComp_Acquire();
native FQuatComp_Release(qRot);
native FQuatComp_Init(qRot, qRotA, qRotB);
