// Языки чёрной стены (2026-12-29): та же формула, что WallRules.Along и Phase; меняется там - менять и здесь. По ней
// идут вид тучи, пепел на земле, урон и рёв.
#define TONGUE 0.3
#define CALM 9000.0
#define GROW 30000.0

float4 _IgniWallPhase;

// Расстояние по счёту стены, м. azimuth - от севера на восток, радианы.
float WallAlong(float away, float azimuth)
{
    float4 wave = sin(azimuth * float4(3, 5, 9, 14) + _IgniWallPhase);
    float lobe = dot(wave, float4(1, 0.8, 0.55, 0.35)) / 2.7;
    return away / (1 + TONGUE * lobe * smoothstep(0, 1, (away - CALM) / GROW));
}
