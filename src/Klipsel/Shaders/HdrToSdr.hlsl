// Converts a scRGB frame of an HDR display to sRGB, so that SDR content gets back exactly its original colours.
// Rebuild after changes with Shaders\compile.ps1.
Texture2D<float4> Frame : register(t0);
cbuffer Params : register(b0) { float2 Offset; float WhiteScale; float Unused; };

float4 VS(uint id : SV_VertexID) : SV_Position
{
    return float4(id == 1 ? 3 : -1, id == 2 ? -3 : 1, 0, 1);
}

float4 PS(float4 pos : SV_Position) : SV_Target
{
    float3 c = max(0, Frame.Load(int3(pos.xy + Offset, 0)).rgb) / WhiteScale;
    // Real HDR highlights: scale down as a whole, clipping each channel would shift the hue.
    c /= max(1, max(c.r, max(c.g, c.b)));
    return float4(c <= 0.0031308 ? c * 12.92 : 1.055 * pow(abs(c), 1 / 2.4) - 0.055, 1);
}
