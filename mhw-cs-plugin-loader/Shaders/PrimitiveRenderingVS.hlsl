struct VSInput
{
    float4 Position : POSITION;
    matrix Transform : TRANSFORM;
    float4 Color : COLOR;
};

struct VSOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR;
};

cbuffer ViewProj
{
    matrix View;
    matrix Proj;
};

VSOutput main(VSInput input)
{
    VSOutput output;
    output.Position = mul(mul(mul(input.Position, input.Transform), View), Proj);
    output.Color = input.Color;

    return output;
}
