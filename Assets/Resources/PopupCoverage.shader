Shader "Hidden/Mint/PopupCoverage"
{
    Properties { _MainTex("Character", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert_img
            #pragma fragment coverage
            #include "UnityCG.cginc"
            Texture2D<float4> _MainTex;
            float4 _CoverageGrid;

            // Cover the whole source footprint so a thin heel or strand between
            // sample centers also contributes to the Windows region.
            float4 coverage(v2f_img pixel) : SV_Target
            {
                uint2 grid = (uint2)_CoverageGrid.xy;
                uint2 cell = min((uint2)(saturate(pixel.uv)*grid), grid-1);
                uint2 size;
                _MainTex.GetDimensions(size.x,size.y);
                uint2 begin = cell*size/grid;
                uint2 end = ((cell+1)*size+grid-1)/grid;
                for (uint y=begin.y; y<end.y; ++y)
                    for (uint x=begin.x; x<end.x; ++x)
                        if (_MainTex.Load(int3(x,y,0)).a > 0) return 1;
                return 0;
            }
            ENDCG
        }
    }
}
