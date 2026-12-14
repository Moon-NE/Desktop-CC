Shader "MintPrototype/SoftToon"
{
 Properties {
  _MainTex("Texture",2D)="white"{}
  _FabricTint("Fabric tint",Color)=(1,1,1,1)
  _Cutoff("Alpha cutoff",Range(0,1))=0.35
  _Shade("Shade strength",Range(0,1))=0.16
  _Garment("Garment clearance",Float)=0
  _HemCutHeight("Original skirt hem",Float)=-2
 }
 SubShader {
  Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout"}
  Cull Off
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma shader_feature_local _ MINT_WARDROBE_HEM
   #pragma target 3.0
   #include "UnityCG.cginc"
   struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;fixed4 color:COLOR;float2 sleeve:TEXCOORD2;
   #ifdef MINT_WARDROBE_HEM
    float2 restHeight:TEXCOORD6;
   #endif
   };
   struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 normal:TEXCOORD1;
   #ifdef MINT_WARDROBE_HEM
    float restHeight:TEXCOORD2;
   #endif
   };
   float _HemCutHeight;
   sampler2D _MainTex;float4 _MainTex_ST;float _Cutoff,_Shade;fixed4 _FabricTint;
   #include "MintGarmentClearance.cginc"
   v2f vert(appdata v){
    v2f o;float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;float3 n=UnityObjectToWorldNormal(v.normal);
    p=FitMintGarment(p,n,v.color,v.sleeve);
    #ifdef MINT_WARDROBE_HEM
    o.restHeight=v.restHeight.x;
    #endif
    o.pos=mul(UNITY_MATRIX_VP,float4(p,1));o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.normal=n;return o;
   }
   fixed4 frag(v2f i):SV_Target {
    #ifdef MINT_WARDROBE_HEM
    clip(i.restHeight-_HemCutHeight);
    #endif
    fixed4 c=tex2D(_MainTex,i.uv);clip(c.a-_Cutoff);
    float ndl=dot(normalize(i.normal),normalize(float3(-.3,.8,-.6)));
    float light=lerp(1-_Shade,1,smoothstep(-.2,.45,ndl));
    return fixed4(c.rgb*_FabricTint.rgb*light,1);
   }
   ENDCG
  }
 }
}
