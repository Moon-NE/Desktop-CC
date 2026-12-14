Shader "Mint/PremultipliedComposite" {
 Properties { _MainTex("Character",2D)="white"{} _Opacity("Opacity",Range(0,1))=1 }
 SubShader {
  Tags {"Queue"="Transparent"}
  Cull Off ZWrite Off ZTest Always
  // MSAA resolves against transparent black. Preserve premultiplied edge color
  // instead of multiplying its coverage twice and creating a dark outline.
  Blend One OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float _Opacity;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
   struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
   fixed4 frag(v2f i):SV_Target{return tex2D(_MainTex,i.uv)*_Opacity;}
   ENDCG
  }
 }
}
