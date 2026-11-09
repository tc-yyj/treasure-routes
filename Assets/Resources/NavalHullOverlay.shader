Shader "TreasureRoutes/HullOverlay" {
 Properties {
  _MainTex ("Texture", 2D) = "white" {}
  _RailColor ("Painted bulwark", Color) = (0,0,0,0)
  _HullCrop ("Source section crop", Vector) = (0,0,1,1)
  _HullJoin ("Top and bottom timber cross-sections", Vector) = (0,0,0,0)
 }
 SubShader { Tags { "Queue"="Overlay" "RenderType"="Transparent" }
  Pass {
   ZTest Always ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
   struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
   sampler2D _MainTex;
   fixed4 _RailColor;
   float4 _HullCrop;
   float4 _HullJoin;
   v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o; }
   fixed4 frag(v2f i):SV_Target {
    float2 local=(i.uv-_HullCrop.xy)/max(float2(.00001,.00001),_HullCrop.zw);
    float2 source=i.uv;
    // Only the joining fifth of each section is corrected. The shared mesh
    // follows the actual compartments; this affects texture alignment alone.
    float top=_HullJoin.y>0?smoothstep(.80,1,local.y):0;
    float bottom=_HullJoin.w>0?1-smoothstep(0,.20,local.y):0;
    source.x=lerp(source.x,_HullJoin.x+(local.x-.5)*_HullJoin.y,top);
    source.x=lerp(source.x,_HullJoin.z+(local.x-.5)*_HullJoin.w,bottom);
    fixed4 tex=tex2D(_MainTex,source);
    // Keep the original iron cannon barrels and pale rigging out of hull paint.
    fixed timber=smoothstep(.035,.14,tex.r-tex.b)*smoothstep(-.01,.09,tex.r-tex.g);
    fixed grain=dot(tex.rgb,fixed3(.299,.587,.114));
    tex.rgb=lerp(grain.xxx,tex.rgb,.66)*1.07;
    // Paint is clipped by the untouched source alpha and retains timber grain.
    // Destroyed sections supply zero paint alpha so holes never get filled in.
    float lateral=abs(((i.uv.x-_HullCrop.x)/max(.00001,_HullCrop.z))-.5)*2;
    fixed band=smoothstep(.54,.66,lateral)*(1-smoothstep(.94,1,lateral));
    fixed3 paint=_RailColor.rgb*(.64+grain*.66);
    fixed uncharred=smoothstep(.12,.32,grain);
    tex.rgb=lerp(tex.rgb,paint,band*_RailColor.a*uncharred*timber);
    return tex*i.color;
   }
   ENDCG
  }
 }
}
