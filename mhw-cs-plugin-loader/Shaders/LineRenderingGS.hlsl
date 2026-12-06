struct GS_INPUT
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR;
};

typedef GS_INPUT GS_OUTPUT;

cbuffer ViewProj
{
    matrix View;
    matrix Proj;
};

cbuffer LineParams
{
    float LineWidth;
};

[maxvertexcount(36)]
void main(line GS_INPUT input[2], inout TriangleStream<GS_OUTPUT> stream)
{
    const float4 p0 = input[0].Position;
    const float4 p1 = input[1].Position;
    const float4 c0 = input[0].Color;
    const float4 c1 = input[1].Color;

    const float3 dir = p1.xyz - p0.xyz;
    const float3 right = cross(dir, float3(0, 1, 0));
    const float4 up = normalize(float4(cross(dir, right), 0)) * LineWidth;
    const float4 offset = float4(normalize(right), 0) * LineWidth;

    const GS_INPUT vertices[36] = {
        // Top
        { p0 + offset - up, c0 },
        { p0 - offset - up, c0 },
        { p1 - offset - up, c1 },
        { p0 + offset - up, c0 },
        { p1 + offset - up, c1 },
        { p1 - offset - up, c1 },
        // Right
        { p0 + offset - up, c0 },
        { p0 + offset + up, c0 },
        { p1 + offset - up, c1 },
        { p0 + offset + up, c0 },
        { p1 + offset + up, c1 },
        { p1 + offset - up, c1 },
        // Bottom
        { p0 + offset + up, c0 },
        { p0 - offset + up, c0 },
        { p1 - offset + up, c1 },
        { p0 + offset + up, c0 },
        { p1 + offset + up, c1 },
        { p1 - offset + up, c1 },
        // Left
        { p0 - offset - up, c0 },
        { p0 - offset + up, c0 },
        { p1 - offset - up, c1 },
        { p0 - offset + up, c0 },
        { p1 - offset + up, c1 },
        { p1 - offset - up, c1 },
        // Front
        { p1 - offset + up, c1 },
        { p1 + offset + up, c1 },
        { p1 - offset - up, c1 },
        { p1 + offset + up, c1 },
        { p1 + offset - up, c1 },
        { p1 - offset - up, c1 },
        // Back
        { p0 - offset + up, c0 },
        { p0 + offset + up, c0 },
        { p0 - offset - up, c0 },
        { p0 + offset + up, c0 },
        { p0 + offset - up, c0 },
        { p0 - offset - up, c0 }
    };

    GS_OUTPUT output;
    for (uint i = 0; i < 12; i++)
    {
        for (uint j = 0; j < 3; j++)
        {
            output = vertices[i * 3 + j];
            output.Position = mul(mul(output.Position, View), Proj);
            stream.Append(output);
        }
        stream.RestartStrip();
    }
}
