#if defined _fquatlookat1_included
	#endinput
#endif
#define _fquatlookat1_included

// Sits on vecFrom and faces vecLookAt (both FVec3Obj paths)
native FQuatLook1_Acquire();
native FQuatLook1_Release(qRot);
native FQuatLook1_Init(qRot, vecFrom, vecLookAt);

// FQuatLookAt1_Acquire / _Release / _Init are not registered by the engine, use FQuatLook1_*
