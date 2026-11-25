// Curved-world bend, render only. Gameplay stays on a flat road.
// _CurvedWorldParams = (originZ, flatDistance, kDown, kLeft), set globally by ChaseCamera.
// All zeros means no bend, so the Scene view stays flat for authoring.
// Declared outside UnityPerMaterial on purpose: it is a global, so SRP Batcher stays compatible.
#ifndef ZOOESCAPE_CURVED_WORLD_INCLUDED
#define ZOOESCAPE_CURVED_WORLD_INCLUDED

float4 _CurvedWorldParams;

// Returns the bend as an object-space offset, to be added to positionOS.
// Needs Core.hlsl (TransformObjectToWorld, GetWorldToObjectMatrix) to be included first.
float3 CurvedWorldOffsetOS(float3 positionOS)
{
    float3 positionWS = TransformObjectToWorld(positionOS);
    float d = max(0.0, positionWS.z - _CurvedWorldParams.x - _CurvedWorldParams.y);
    float dSquared = d * d;
    float3 offsetWS = float3(-_CurvedWorldParams.w * dSquared, -_CurvedWorldParams.z * dSquared, 0.0);
    return mul((float3x3)GetWorldToObjectMatrix(), offsetWS);
}

// Entry point for the Custom Function node (File mode, Name "CurvedWorldOffsetOS") in SoftSurfaceGraph.
void CurvedWorldOffsetOS_float(float3 positionOS, out float3 offsetOS)
{
    offsetOS = CurvedWorldOffsetOS(positionOS);
}

#endif
