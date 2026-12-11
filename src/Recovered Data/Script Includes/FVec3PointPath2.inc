#if defined _fvec3pointpath2_included
	#endinput
#endif
#define _fvec3pointpath2_included

native FV3Points2_Acquire();
native FV3Points2_Release(hPointPath);

// These work on any FVec3Obj (FV3Points1, FV3Points2, FV3Linear, FV3Constant)
native FVec3Obj_Start(vecPath);
native FVec3Obj_Pause(vecPath);
native FVec3Obj_End(vecPath);
native FVec3Obj_Reset(vecPath);
native FVec3Obj_IsDone(vecPath);
native FVec3Obj_IsWorking(vecPath);
native FVec3Obj_SetTimePos(vecPath, fTimePos);
// Returns f32
native FVec3Obj_GetTimePos(vecPath);
